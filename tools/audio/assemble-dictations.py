"""Trim only digital silence and append an exact five-second loop pause."""
from pathlib import Path
import array
import hashlib
import json
import re
import sys
import wave

RATE = 22050
PAUSE_FRAMES = 5 * RATE
INTRO_HASH = 'fead5d659e35d24c69cddb89aed239074693b0e396c8f0ea33621a2138e0b34c'
root, repo = (Path(arg).resolve() for arg in sys.argv[1:])
raw, cycles = root / 'fragments', root / 'cycles'
bank = (repo / 'src/DictationBank.cs').read_text(encoding='utf-8-sig')
cards = re.findall(r'new DictationCard\((\d+), "([а-яё]+)"\)', bank)
words = [word for _, word in cards]
assert [int(i) for i, _ in cards] == list(range(1, 21))
assert len(words) == len(set(words)) == 20
assert all(len(w) == 4 and sum(c in 'аеёиоуыэюя' for c in w) == 2 for w in words)
segments = json.loads((raw / 'segments.json').read_text(encoding='utf-8-sig'))
assert [s['text'] for s in segments] == words, 'Generated text must match the runtime bank.'
assert hashlib.sha256((root / 'previous-resources/dictation-intro.wav').read_bytes()).hexdigest() == INTRO_HASH
assert hashlib.sha256((repo / 'resources/dictation-intro.wav').read_bytes()).hexdigest() == INTRO_HASH
assert not cycles.exists(), 'Do not overwrite a previous generation.'
cycles.mkdir()
manifest = {
    'voice': 'Microsoft Irina Desktop - Russian',
    'rate': -1, 'volume': 85, 'sample_rate': RATE,
    'channels': 1, 'bits_per_sample': 16,
    'whole_word_speech': True, 'repeat_pause_seconds': 5,
    'intro_unchanged_sha256': INTRO_HASH, 'items': [],
}
for index, segment in enumerate(segments, 1):
    raw_path = raw / segment['file']
    with wave.open(str(raw_path), 'rb') as wav:
        assert (wav.getnchannels(), wav.getsampwidth(), wav.getframerate(), wav.getcomptype()) == (1, 2, RATE, 'NONE')
        samples = array.array('h', wav.readframes(wav.getnframes()))
    if sys.byteorder != 'little':
        samples.byteswap()
    start, end = 0, len(samples)
    while start < end and samples[start] == 0:
        start += 1
    while end > start and samples[end - 1] == 0:
        end -= 1
    assert end > start, f'Empty speech: {segment["file"]}'
    speech = samples[start:end]
    assert max(abs(v) for v in speech) < 32767, f'Clipped speech: {segment["file"]}'
    run = 0
    for value in speech:
        run = run + 1 if value == 0 else 0
        assert run < RATE, f'Unexpected pause inside word: {segment["file"]}'
    cycle = speech + array.array('h', [0]) * PAUSE_FRAMES
    if sys.byteorder != 'little':
        cycle.byteswap()
    filename = f'dictation-{index:02d}.wav'
    path = cycles / filename
    with wave.open(str(path), 'wb') as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(cycle.tobytes())
    manifest['items'].append({
        'id': f'{index:02d}', 'text': segment['text'], 'resource': filename,
        'speech_frames': len(speech), 'cycle_frames': len(cycle),
        'speech_seconds': round(len(speech) / RATE, 6),
        'cycle_seconds': round(len(cycle) / RATE, 6),
        'trailing_silence_frames': PAUSE_FRAMES,
        'raw_sha256': hashlib.sha256(raw_path.read_bytes()).hexdigest(),
        'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
    })
(root / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'dictations': len(words), 'voice': manifest['voice'],
    'min_cycle_seconds': min(i['cycle_seconds'] for i in manifest['items']),
    'max_cycle_seconds': max(i['cycle_seconds'] for i in manifest['items']),
    'manifest': str(root / 'manifest.json')}, ensure_ascii=False))
