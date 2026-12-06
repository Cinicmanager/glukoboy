"""Assemble whole words and explicit syllables, trimming only digital silence."""
from pathlib import Path
import array
import hashlib
import json
import re
import sys
import wave

RATE = 22050
PAUSE_FRAMES = 5 * RATE
SYLLABLE_PAUSE_FRAMES = 6615  # Exactly 300 ms.
INTRO_HASH = 'fead5d659e35d24c69cddb89aed239074693b0e396c8f0ea33621a2138e0b34c'
ORIGINAL_COUNT = 20


def syllable_ipa(text):
    # Every vowel is explicitly stressed: this is spelling practice, not normal
    # word pronunciation. Soft consonants remain soft before е and и.
    consonants = dict(zip('бвгдклмнпрст', ['b', 'v', 'ɡ', 'd', 'k', 'l', 'm', 'n', 'p', 'r', 's', 't']))
    vowels = {'а': 'a', 'о': 'o', 'у': 'u', 'ы': 'ɨ', 'е': 'e', 'и': 'i'}
    assert len(text) == 2 and text[0] in consonants and text[1] in vowels
    return 'ˈ' + consonants[text[0]] + ('ʲ' if text[1] in 'еи' else '') + vowels[text[1]]


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_cards(source):
    source = source.read_text(encoding='utf-8-sig')
    rows = re.findall(r'new DictationCard\((\d+),\s*((?:"[а-яё]+"(?:,\s*)?)+)\)', source)
    cards = []
    for number, quoted in rows:
        text, *syllables = re.findall(r'"([а-яё]+)"', quoted)
        card = {'id': f'{int(number):02d}', 'text': text, 'syllables': syllables}
        if int(number) <= ORIGINAL_COUNT:
            assert not syllables and len(text) == 4
            assert sum(c in 'аеёиоуыэюя' for c in text) == 2
        else:
            assert len(syllables) == 3 and ''.join(syllables) == text
            assert all(re.fullmatch(r'[бвгджзйклмнпрстфхцчшщ][аеёиоуыэюя]', s) for s in syllables)
        cards.append(card)
    assert len(cards) >= ORIGINAL_COUNT
    assert [int(c['id']) for c in cards] == list(range(1, len(cards) + 1))
    assert len({c['text'] for c in cards}) == len(cards)
    return cards


def segments_for(cards):
    segments = []
    for card in cards:
        texts = card['syllables'] or [card['text']]
        for position, text in enumerate(texts, 1):
            filename = (f"syllable-{card['id']}-{position}.wav" if card['syllables']
                        else f"word-{card['id']}.wav")
            segment = {'id': card['id'], 'position': position, 'file': filename, 'text': text}
            if card['syllables']:
                segment['phoneme_ipa'] = syllable_ipa(text)
            segments.append(segment)
    return segments


def validate_originals(repo, cards):
    previous = json.loads((repo / 'tools/audio/dictation-manifest.json').read_text(encoding='utf-8-sig'))
    assert sha256(repo / 'resources/dictation-intro.wav') == INTRO_HASH
    for card, item in zip(cards[:ORIGINAL_COUNT], previous['items'][:ORIGINAL_COUNT]):
        assert card['id'] == item['id'] and card['text'] == item['text']
        assert sha256(repo / 'resources' / item['resource']) == item['sha256']
    assert len(previous['items']) >= ORIGINAL_COUNT
    return previous['items'][:ORIGINAL_COUNT]


def read_samples(path):
    with wave.open(str(path), 'rb') as wav:
        assert (wav.getnchannels(), wav.getsampwidth(), wav.getframerate(), wav.getcomptype()) == (1, 2, RATE, 'NONE')
        samples = array.array('h', wav.readframes(wav.getnframes()))
    if sys.byteorder != 'little':
        samples.byteswap()
    return samples


def trim_fragment(path):
    samples = read_samples(path)
    start, end = 0, len(samples)
    while start < end and samples[start] == 0:
        start += 1
    while end > start and samples[end - 1] == 0:
        end -= 1
    assert end > start, f'Empty speech: {path.name}'
    speech = samples[start:end]
    assert max(abs(v) for v in speech) < 32767, f'Clipped speech: {path.name}'
    run = 0
    for value in speech:
        run = run + 1 if value == 0 else 0
        assert run < SYLLABLE_PAUSE_FRAMES, f'Unexpected pause inside fragment: {path.name}'
    return speech, start, end


def assemble(root, repo):
    raw, cycles = root / 'fragments', root / 'cycles'
    source = root / 'sources/DictationBank.cs'
    assert sha256(source) == sha256(repo / 'src/DictationBank.cs'), 'Source changed during generation.'
    cards = load_cards(source)
    originals = validate_originals(repo, cards)
    segments = json.loads((raw / 'segments.json').read_text(encoding='utf-8-sig'))
    assert segments == segments_for(cards), 'Generated fragment text must match the runtime bank.'
    assert sha256(root / 'previous-resources/dictation-intro.wav') == INTRO_HASH
    assert not cycles.exists(), 'Do not overwrite a previous generation.'
    cycles.mkdir()
    manifest = {
        'format_version': 3, 'voice': 'Microsoft Irina Desktop - Russian',
        'new_syllable_pronunciation': 'explicit_stressed_ipa_no_vowel_reduction',
        'rate': -1, 'volume': 85, 'sample_rate': RATE, 'channels': 1, 'bits_per_sample': 16,
        'speech_mode': 'mixed_whole_words_and_syllables', 'original_whole_word_count': ORIGINAL_COUNT,
        'syllable_pause_seconds': 0.3, 'syllable_pause_frames': SYLLABLE_PAUSE_FRAMES,
        'repeat_pause_seconds': 5, 'intro_unchanged_sha256': INTRO_HASH,
        'source_bank_sha256': sha256(source), 'items': [],
    }
    for index, card in enumerate(cards):
        speech = array.array('h')
        fragment_details, pause_offsets = [], []
        for segment in (s for s in segments if s['id'] == card['id']):
            if fragment_details:
                pause_offsets.append(len(speech))
                speech.extend(array.array('h', [0]) * SYLLABLE_PAUSE_FRAMES)
            raw_path = raw / segment['file']
            fragment, start, end = trim_fragment(raw_path)
            fragment_details.append({**segment, 'raw_sha256': sha256(raw_path),
                'source_start_frame': start, 'source_end_frame': end,
                'cycle_start_frame': len(speech), 'speech_frames': len(fragment)})
            speech.extend(fragment)
        cycle = speech + array.array('h', [0]) * PAUSE_FRAMES
        if sys.byteorder != 'little':
            cycle.byteswap()
        filename = f"dictation-{card['id']}.wav"
        path = cycles / filename
        with wave.open(str(path), 'wb') as wav:
            wav.setnchannels(1)
            wav.setsampwidth(2)
            wav.setframerate(RATE)
            wav.writeframes(cycle.tobytes())
        digest = sha256(path)
        if index < ORIGINAL_COUNT:
            assert digest == originals[index]['sha256'], f'Original recording changed: {filename}'
            assert digest == sha256(root / 'previous-resources' / filename)
        manifest['items'].append({
            **card, 'resource': filename, 'speech_mode': 'syllables' if card['syllables'] else 'whole_word',
            'speech_frames': len(speech), 'cycle_frames': len(cycle),
            'speech_seconds': round(len(speech) / RATE, 6),
            'cycle_seconds': round(len(cycle) / RATE, 6),
            'syllable_pause_offsets': pause_offsets, 'trailing_silence_frames': PAUSE_FRAMES,
            'fragments': fragment_details, 'sha256': digest,
        })
    (root / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({'dictations': len(cards), 'voice': manifest['voice'],
        'min_cycle_seconds': min(i['cycle_seconds'] for i in manifest['items']),
        'max_cycle_seconds': max(i['cycle_seconds'] for i in manifest['items']),
        'manifest': str(root / 'manifest.json')}, ensure_ascii=False))


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] == '--plan':
        repo = Path(sys.argv[2]).resolve()
        cards = load_cards(repo / 'src/DictationBank.cs')
        validate_originals(repo, cards)
        print(json.dumps({'cards': cards, 'segments': segments_for(cards)}, ensure_ascii=False))
    else:
        assert len(sys.argv) == 3, 'Usage: assemble-dictations.py OUTPUT REPO, or --plan REPO'
        assemble(*(Path(arg).resolve() for arg in sys.argv[1:]))
