param([Parameter(Mandatory = $true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $outputRoot) { throw 'Use a new output directory; previous generations are preserved.' }
$bank = Get-Content -LiteralPath (Join-Path $repository 'src\DictationBank.cs') -Raw -Encoding UTF8
$cards = @([regex]::Matches($bank, 'new DictationCard\((\d+), "([а-яё]+)"\)'))
if ($cards.Count -ne 20) { throw 'Expected exactly twenty dictations in DictationBank.cs.' }
$texts = New-Object 'System.Collections.Generic.HashSet[string]'
$segments = @()
for ($i = 0; $i -lt $cards.Count; $i++) {
    $word = $cards[$i].Groups[2].Value
    if ([int]$cards[$i].Groups[1].Value -ne ($i + 1) -or
        $word -cnotmatch '^[а-яё]{4}$' -or [regex]::Matches($word, '[аеёиоуыэюя]').Count -ne 2 -or
        -not $texts.Add($word)) { throw ('Invalid dictation ID or word: ' + $word) }
    $segments += [pscustomobject]@{file=('word-{0:D2}.wav' -f ($i + 1));text=$word}
}
$introSource = Join-Path $repository 'resources\dictation-intro.wav'
$introHash = (Get-FileHash -LiteralPath $introSource -Algorithm SHA256).Hash.ToLowerInvariant()
if ($introHash -ne 'fead5d659e35d24c69cddb89aed239074693b0e396c8f0ea33621a2138e0b34c') {
    throw 'The approved introduction changed.'
}
$voice = New-Object -ComObject SAPI.SpVoice
try {
    $voices = $voice.GetVoices()
    $selected = $null
    for ($i = 0; $i -lt $voices.Count; $i++) {
        $candidate = $voices.Item($i)
        if ($candidate.GetDescription() -eq 'Microsoft Irina Desktop - Russian') { $selected = $candidate; break }
    }
    if ($null -eq $selected) { throw 'Microsoft Irina Desktop - Russian is not installed.' }
    $voice.Voice = $selected
    $voice.Rate = -1
    $voice.Volume = 85
    $rawDir = Join-Path $outputRoot 'fragments'
    $backupDir = Join-Path $outputRoot 'previous-resources'
    New-Item -ItemType Directory -Path $rawDir, $backupDir | Out-Null
    $backupManifest = @()
    foreach ($filename in (@(1..20 | ForEach-Object { 'dictation-{0:D2}.wav' -f $_ }) + 'dictation-intro.wav')) {
        $source = Join-Path $repository ('resources\' + $filename)
        $backup = Join-Path $backupDir $filename
        Copy-Item -LiteralPath $source -Destination $backup
        $hash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
        if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw 'Backup verification failed.' }
        $backupManifest += [pscustomobject]@{file=$filename;sha256=$hash}
    }
    $backupManifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backupDir 'manifest.json') -Encoding UTF8
    foreach ($segment in $segments) {
        $stream = New-Object -ComObject SAPI.SpFileStream
        try {
            $stream.Format.Type = 22 # PCM, mono, 22050 Hz, 16 bits.
            $stream.Open((Join-Path $rawDir $segment.file), 3, $false)
            $voice.AudioOutputStream = $stream
            # Speak the whole word directly into a file; never send audio to speakers.
            [void]$voice.Speak($segment.text, 0)
            $stream.Close()
        } finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($stream) }
    }
} finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($voice) }
$segments | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $rawDir 'segments.json') -Encoding UTF8
& python -X utf8 (Join-Path $PSScriptRoot 'assemble-dictations.py') $outputRoot $repository
if ($LASTEXITCODE -ne 0) { throw 'Audio assembly failed.' }
# Generation is staged only. Install cycles and manifest after checking this output.
