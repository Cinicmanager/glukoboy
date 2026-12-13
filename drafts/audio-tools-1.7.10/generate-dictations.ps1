param([Parameter(Mandatory = $true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $outputRoot) { throw 'Use a new output directory; previous generations are preserved.' }
$assembler = Join-Path $PSScriptRoot 'assemble-dictations.py'
$planJson = & python -X utf8 $assembler --plan $repository
if ($LASTEXITCODE -ne 0) { throw 'Invalid dictation source or approved recordings.' }
$plan = $planJson | ConvertFrom-Json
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
    $sourceDir = Join-Path $outputRoot 'sources'
    New-Item -ItemType Directory -Path $rawDir, $backupDir, $sourceDir | Out-Null
    $backupManifest = @()
    foreach ($source in (Get-ChildItem -LiteralPath (Join-Path $repository 'resources') -Filter 'dictation-*.wav' -File | Sort-Object Name)) {
        $backup = Join-Path $backupDir $source.Name
        Copy-Item -LiteralPath $source.FullName -Destination $backup
        $hash = (Get-FileHash -LiteralPath $source.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw 'Backup verification failed.' }
        $backupManifest += [pscustomobject]@{file=$source.Name;sha256=$hash}
    }
    $backupManifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backupDir 'manifest.json') -Encoding UTF8
    foreach ($source in @((Join-Path $repository 'src\DictationBank.cs'), $PSCommandPath, $assembler, (Join-Path $PSScriptRoot 'dictation-manifest.json'))) {
        Copy-Item -LiteralPath $source -Destination (Join-Path $sourceDir (Split-Path $source -Leaf))
    }
    foreach ($segment in $plan.segments) {
        $stream = New-Object -ComObject SAPI.SpFileStream
        try {
            $stream.Format.Type = 22 # PCM, mono, 22050 Hz, 16 bits.
            $stream.Open((Join-Path $rawDir $segment.file), 3, $false)
            $voice.AudioOutputStream = $stream
            # Only active IDs 21-40 are generated, one explicit syllable per file.
            # The output stream never targets speakers.
            if ($segment.PSObject.Properties.Name -contains 'phoneme_ipa') {
                $text = [Security.SecurityElement]::Escape($segment.text)
                $phonemes = [Security.SecurityElement]::Escape($segment.phoneme_ipa)
                $ssml = '<speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" xml:lang="ru-RU"><phoneme alphabet="ipa" ph="' + $phonemes + '">' + $text + '</phoneme></speak>'
                [void]$voice.Speak($ssml, 256) # SPF_PARSE_SSML: do not infer pronunciation from spelling.
            } else {
                [void]$voice.Speak($segment.text, 0)
            }
            $stream.Close()
        } finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($stream) }
    }
} finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($voice) }
@($plan.segments) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $rawDir 'segments.json') -Encoding UTF8
& python -X utf8 $assembler $outputRoot $repository
if ($LASTEXITCODE -ne 0) { throw 'Audio assembly failed.' }
# Generation is staged only. Install new cycles and manifest after checking this output.
