"""One-time, hash-checked archival of the retired two-syllable bank."""
from pathlib import Path
import hashlib
import json
import re
import shutil

repo = Path(__file__).resolve().parents[2]
archive = repo / 'drafts/two-syllable-dictations-2026-12-09'
assert not archive.exists(), 'Archive already exists; never overwrite it.'
sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
manifest_path = repo / 'tools/audio/dictation-manifest.json'
manifest = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
assert [item['id'] for item in manifest['items']] == [f'{i:02d}' for i in range(1, 41)]
before = {item['resource']: sha(repo / 'resources' / item['resource']) for item in manifest['items']}
assert all(before[item['resource']] == item['sha256'] for item in manifest['items'])
intro = sha(repo / 'resources/dictation-intro.wav')
bank = repo / 'src/DictationBank.cs'
original_bank = bank.read_bytes()
(archive / 'resources').mkdir(parents=True)
for item in manifest['items'][:20]:
    source = repo / 'resources' / item['resource']
    destination = archive / 'resources' / item['resource']
    shutil.copy2(source, destination)
    assert sha(destination) == item['sha256'], f'Backup verification failed: {source.name}'
(archive / 'DictationBank.before-archive.cs').write_bytes(original_bank)
archived = {key: manifest[key] for key in ['voice', 'rate', 'volume', 'sample_rate', 'channels', 'bits_per_sample', 'repeat_pause_seconds', 'source_bank_sha256']}
archived.update(format_version=1, active=False, archived_at='2026-12-09', speech_mode='whole_words',
                source_snapshot='DictationBank.before-archive.cs', items=manifest['items'][:20])
(archive / 'manifest.json').write_text(json.dumps(archived, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
readme = '''# Архив двусложных диктантов

9 декабря 2026 года по просьбе автора из игры убраны 20 двусложных слов
с номерами 01–20. Оригинальные WAV сохранены побайтно в resources/.
Файлы из drafts/ не встраиваются в EXE и не участвуют в выборе заданий.

Слова: лапа, жаба, шуба, вата, репа, пена, сито, сено, море, поле,
бусы, ноты, лужа, лыжи, коса, кора, гора, нора, пила, дуга.

manifest.json содержит исходные идентификаторы, тексты, голос, длительности,
паузы и SHA-256 каждой записи. DictationBank.before-archive.cs — снимок
банка до архивации (содержит также оставшиеся трёхсложные слова для контекста).
SHA256SUMS.txt позволяет проверить целостность архива.

Активными остаются записи 21–40, без перенумерации или переозвучивания.
Приветствие dictation-intro.wav осталось в resources/ игры без изменений.
Восстановление этого архива в игру требует отдельного явного изменения банка.
'''
(archive / 'README.md').write_text(readme, encoding='utf-8')
checksums = ''.join(sha(path) + '  ' + path.relative_to(archive).as_posix() + '\n'
                    for path in sorted(archive.rglob('*')) if path.is_file())
(archive / 'SHA256SUMS.txt').write_text(checksums, encoding='utf-8')
# Only after every archive file exists and matches may active copies be removed.
for item in archived['items']:
    source = (repo / 'resources' / item['resource']).resolve()
    assert source.parent == (repo / 'resources').resolve()
    assert sha(source) == sha(archive / 'resources' / item['resource']) == item['sha256']
for item in archived['items']:
    (repo / 'resources' / item['resource']).unlink()
text = original_bank.decode('utf-8-sig')
text = re.sub(r'^\s*new DictationCard\((?:[1-9]|1\d|20),[^\r\n]+\r?\n', '', text, flags=re.MULTILINE)
text = text.replace('// Keep the original twenty whole-word recordings; new six-letter words\r\n        // are spoken as three separate open syllables with 300 ms between them.',
                    '// Only twenty six-letter words remain active. Retired IDs 01-20\r\n        // are archived in drafts; active IDs 21-40 keep their original audio.')
bank.write_bytes((b'\xef\xbb\xbf' if original_bank.startswith(b'\xef\xbb\xbf') else b'') + text.encode('utf-8'))
manifest['items'] = manifest['items'][20:]
manifest.update(format_version=4, speech_mode='syllables', original_whole_word_count=0,
                archived_whole_word_count=20, archived_bank='drafts/two-syllable-dictations-2026-12-09/manifest.json',
                source_bank_sha256=sha(bank))
manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
for item in manifest['items']:
    assert sha(repo / 'resources' / item['resource']) == before[item['resource']] == item['sha256']
assert sha(repo / 'resources/dictation-intro.wav') == intro
print(json.dumps({'archived': 20, 'remaining_unchanged': 20, 'intro_unchanged': True, 'archive': str(archive)}, ensure_ascii=False))
