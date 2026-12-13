"""Assemble the forty Irina dictations and five spoken introductions."""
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
ACTIVE_IDS = list(range(21, 61))
def syllable_ipa(text):
    # Every vowel is explicitly stressed: this is spelling practice, not normal
    # word pronunciation. Soft consonants remain soft before е and и.
    consonants = dict(zip('бвгдклмнпрст', ['b', 'v', 'ɡ', 'd', 'k', 'l', 'm', 'n', 'p', 'r', 's', 't']))
    consonants.update({'ш':'ʂ', 'ж':'ʐ', 'х':'x', 'ц':'ts', 'з':'z'})
    if text == 'ши':
        return 'ˈʂɨ'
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
        assert len(text) == 6 and len(syllables) == 3 and ''.join(syllables) == text
        assert all(re.fullmatch(r'[бвгджзйклмнпрстфхцчшщ][аеёиоуыэюя]', s) for s in syllables)
        cards.append(card)
    assert [int(c['id']) for c in cards] == ACTIVE_IDS
    assert len({c['text'] for c in cards}) == len(cards)
    return cards


def segments_for(cards):
    segments = []
    for card in cards:
        texts = card['syllables']
        for position, text in enumerate(texts, 1):
            filename = f"syllable-{card['id']}-{position}.wav"
            segment = {'id': card['id'], 'position': position, 'file': filename, 'text': text}
            segment['phoneme_ipa'] = syllable_ipa(text)
            segments.append(segment)
    return segments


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




def assemble(root, repo, cards, intros, segments):
    raw = root / 'fragments'
    assert json.loads((raw / 'segments.json').read_text('utf-8-sig')) == segments
    assert sha256(root / 'sources/DictationBank.cs') == sha256(repo / 'src/DictationBank.cs')
    cycles = root / 'cycles'
    cycles.mkdir()
    manifest = dict(engine='Windows SAPI', voice='Microsoft Irina Desktop - Russian',
                    rate_hz=RATE, rate=-1, volume=85, gap_ms=300, repeat_seconds=5,
                    intros=[], items=[])

    def save(name, pcm):
        path = cycles / name
        if sys.byteorder != 'little':
            pcm.byteswap()
        with wave.open(str(path), 'wb') as wav:
            wav.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
            wav.writeframes(pcm.tobytes())
        return dict(resource=name, sha256=sha256(path))

    for intro in intros:
        speech = read_samples(raw / intro['file'])
        while speech and speech[-1] == 0:
            speech.pop()
        assert len(speech) > RATE // 2 and any(speech)
        speech.extend(array.array('h', [0]) * round(RATE * .45))
        manifest['intros'].append(dict(text=intro['text'], **save(intro['file'], speech)))
    for card in cards:
        parts = [s for s in segments if s.get('id') == card['id']]
        pcm, frames = array.array('h'), []
        for i, part in enumerate(parts):
            sound, _, _ = trim_fragment(raw / part['file'])
            frames.append(len(sound))
            pcm.extend(sound)
            pcm.extend(array.array('h', [0]) * (SYLLABLE_PAUSE_FRAMES if i < 2 else PAUSE_FRAMES))
        assert len(frames) == 3
        manifest['items'].append(dict(**card, frames=frames, ipa=[p['phoneme_ipa'] for p in parts],
            **save('dictation-' + card['id'] + '.wav', pcm)))
    (root / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2)+'\n', 'utf8')
    print('Rendered 40 dictations and 5 introductions')


if __name__ == '__main__':
    repo = Path(sys.argv[2]).resolve()
    cards = load_cards(repo / 'src/DictationBank.cs')
    source = json.loads((repo / 'tools/audio/dictation-manifest.json').read_text('utf-8-sig'))
    intros = [dict(file=f'dictation-intro-{i:02}.wav', text=t['text']) for i,t in enumerate(source['intros'],1)]
    assert len(intros) == 5
    segments = segments_for(cards) + intros
    if sys.argv[1] == '--plan':
        print(json.dumps(dict(segments=segments), ensure_ascii=True))
    else:
        assemble(Path(sys.argv[1]).resolve(), repo, cards, intros, segments)
