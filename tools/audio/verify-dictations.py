"""Verify the shipped Irina recordings against the game and timing manifest."""
from pathlib import Path
import argparse
import hashlib
import json
import re
import wave

parser = argparse.ArgumentParser()
parser.add_argument('--current', type=Path, default=Path(__file__).resolve().parents[2])
root = parser.parse_args().current
data = json.loads((root / 'tools/audio/dictation-manifest.json').read_text('utf-8'))
bank = (root / 'src/DictationBank.cs').read_text('utf-8-sig')
cards = re.findall(r'new DictationCard\((\d+), "([а-яё]+)", "(.{2})", "(.{2})", "(.{2})"\)', bank)
assert [int(c[0]) for c in cards] == list(range(21, 61))
assert len(data['items']) == 40 and len(data['intros']) == 5
records = data['items'] + data['intros']
assert len(set(t['sha256'] for t in records)) == 45
assert {f.name for f in (root / 'resources').glob('dictation-*.wav')} == {t['resource'] for t in records}
for i, item in enumerate(records):
    p = root / 'resources' / item['resource']
    assert hashlib.sha256(p.read_bytes()).hexdigest() == item['sha256'], p
    with wave.open(str(p)) as wav:
        assert wav.getparams()[:3] == (1, 2, 22050)
        pcm = wav.readframes(wav.getnframes())
    assert any(pcm)
    if i >= 40:
        assert p.name == f'dictation-intro-{i-39:02}.wav'
        continue
    assert tuple([item['id'], item['text']] + item['syllables']) == cards[i]
    assert p.name == 'dictation-' + item['id'] + '.wav'
    assert len(item['frames']) == 3
    for count, gap in zip(item['frames'], [6615, 6615, 110250]):
        assert count > 1800 and any(pcm[:2*count])
        assert pcm[2*count:2*(count+gap)] == bytes(2*gap), p
        pcm = pcm[2*(count+gap):]
    assert not pcm
print('PASS: 40 words, 5 introductions, hashes, PCM format and pauses')
