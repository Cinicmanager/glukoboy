"""Verify two staged generations without playing audio or changing the repository."""
from pathlib import Path
import hashlib
import json
import re
import runpy
import struct
import sys
import wave

RATE = 22050
GAP = 6615
REPEAT = 110250
checks = 0


def check(condition, message):
    global checks
    checks += 1
    if not condition:
        raise AssertionError(message)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def pcm(path):
    with wave.open(str(path), 'rb') as wav:
        check((wav.getnchannels(), wav.getsampwidth(), wav.getframerate(), wav.getcomptype()) ==
              (1, 2, RATE, 'NONE'), f'PCM format: {path}')
        data = wav.readframes(wav.getnframes())
        check(len(data) == wav.getnframes() * 2, f'Complete PCM samples: {path}')
        return struct.unpack('<' + str(len(data) // 2) + 'h', data)


def verify(first, second, repo):
    manifest = json.loads((first / 'manifest.json').read_text(encoding='utf-8-sig'))
    check((first / 'manifest.json').read_bytes() == (second / 'manifest.json').read_bytes(), 'Reproducible manifest')
    check(len(manifest['items']) == 20, 'Only twenty three-syllable dictations remain active')
    check(manifest['new_syllable_pronunciation'] == 'explicit_stressed_ipa_no_vowel_reduction',
          'Orthographic pronunciation is explicitly requested')
    check(manifest['voice'] == 'Microsoft Irina Desktop - Russian' and manifest['rate'] == -1 and
          manifest['volume'] == 85, 'Specified voice parameters')
    source = (repo / 'src/DictationBank.cs').read_text(encoding='utf-8-sig')
    rows = re.findall(r'new DictationCard\((\d+),\s*([^\r\n]+)\)', source)
    check(len(rows) == 20, 'Runtime source has twenty cards')
    verify_current(repo)
    for generation in (first, second):
        check(digest(generation / 'sources/DictationBank.cs') == digest(repo / 'src/DictationBank.cs'), 'Preserved source bank')
        check(digest(generation / 'previous-resources/dictation-intro.wav') ==
              manifest['intro_unchanged_sha256'] == digest(repo / 'resources/dictation-intro.wav'), 'Introduction unchanged')
    for index, item in enumerate(manifest['items']):
        number, raw_text = rows[index]
        words = re.findall(r'"([а-яё]+)"', raw_text)
        check(item['id'] == f'{index + 21:02d}' == f'{int(number):02d}' and words[0] == item['text'], 'Stable IDs 21-40 and text mapping')
        check(words[1:] == item['syllables'], 'Syllable source mapping')
        check([f['text'] for f in item['fragments']] == (words[1:] or words[:1]), 'Spoken fragment text')
        path = first / 'cycles' / item['resource']
        check(digest(path) == digest(second / 'cycles' / item['resource']) == item['sha256'], 'Reproducible cycle hash')
        samples = pcm(path)
        check(len(samples) == item['cycle_frames'] and len(samples) == item['speech_frames'] + REPEAT, 'Cycle duration')
        check(samples[0] != 0 and samples[-REPEAT - 1] != 0 and not any(samples[-REPEAT:]), 'Exactly five trailing seconds')
        check(max(map(abs, samples)) < 32767, 'No clipped samples')
        pauses, start = [], None
        for offset, sample in enumerate((*samples, 1)):
            if sample == 0 and start is None:
                start = offset
            elif sample != 0 and start is not None:
                if offset - start >= GAP:
                    pauses.append((start, offset - start))
                start = None
        expected = [(p, GAP) for p in item['syllable_pause_offsets']] + [(len(samples) - REPEAT, REPEAT)]
        check(pauses == expected and len(pauses) == 3, 'Exact internal and repeat pauses')
        for fragment in item['fragments']:
            phoneme = fragment['phoneme_ipa']
            vowel = fragment['text'][-1]
            check(phoneme.startswith('ˈ') and phoneme[-1] ==
                  {'а': 'a', 'о': 'o', 'у': 'u', 'ы': 'ɨ', 'е': 'e', 'и': 'i'}[vowel],
                  'Every syllable forces its written vowel and stress')
            check(('ʲ' in phoneme) == (vowel in 'еи'), 'Preserve soft consonants before е/и')
            raw_path = first / 'fragments' / fragment['file']
            check(digest(raw_path) == digest(second / 'fragments' / fragment['file']) == fragment['raw_sha256'], 'Reproducible raw fragment')
            raw = pcm(raw_path)
            begin, end = fragment['source_start_frame'], fragment['source_end_frame']
            check(not any(raw[:begin]) and not any(raw[end:]) and raw[begin] != 0 and raw[end - 1] != 0,
                  'Only leading/trailing digital zeros trimmed')
            position, length = fragment['cycle_start_frame'], fragment['speech_frames']
            check(end - begin == length and samples[position:position + length] == raw[begin:end], 'Unmodified speech samples in cycle')
    durations = [item['cycle_seconds'] for item in manifest['items']]
    print(json.dumps({'assertions': checks, 'dictations': 20, 'reproducible_fragments': 60,
        'archived_recordings': 20, 'intro_unchanged': True, 'new_cycle_seconds_min': min(durations),
        'new_cycle_seconds_max': max(durations), 'syllable_pause_frames': GAP,
        'repeat_pause_frames': REPEAT, 'preview': str(first / 'cycles/dictation-21.wav')}, ensure_ascii=False))


def verify_current(repo):
    helpers = runpy.run_path(str(Path(__file__).with_name('assemble-dictations.py')))
    cards = helpers['load_cards'](repo / 'src/DictationBank.cs')
    items = helpers['validate_recordings'](repo, cards)
    expected_names = {item['resource'] for item in items} | {'dictation-intro.wav'}
    check({p.name for p in (repo / 'resources').glob('dictation-*.wav')} == expected_names,
          'Only active recordings and the introduction are build resources')
    for item in items:
        samples = pcm(repo / 'resources' / item['resource'])
        check(len(samples) == item['cycle_frames'] == item['speech_frames'] + REPEAT, 'Current cycle duration')
        check(not any(samples[-REPEAT:]) and samples[-REPEAT - 1] != 0, 'Current repeat pause')
        check(len(item['fragments']) == len(item['syllables']) == 3, 'Exactly three active syllables')
        for offset in item['syllable_pause_offsets']:
            check(not any(samples[offset:offset + GAP]) and samples[offset - 1] != 0 and samples[offset + GAP] != 0,
                  'Current internal pause is exactly 300 ms')
    return {'assertions': checks, 'active_recordings': 20, 'archived_recordings': 20, 'intro_unchanged': True}


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] == '--current':
        print(json.dumps(verify_current(Path(sys.argv[2]).resolve()), ensure_ascii=False))
    else:
        assert len(sys.argv) == 4, 'Usage: verify-dictations.py FIRST SECOND REPO, or --current REPO'
        verify(*(Path(arg).resolve() for arg in sys.argv[1:]))
