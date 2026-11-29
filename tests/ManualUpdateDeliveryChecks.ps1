param(
    [Parameter(Mandatory = $true)][string]$OldExe,
    [Parameter(Mandatory = $true)][string]$NewExe
)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path -Parent $PSScriptRoot
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('glukoboy-update-delivery-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($testRoot)
$script:replacementExe = [IO.Path]::GetFullPath($NewExe)
$script:replacementHash = (Get-FileHash -LiteralPath $script:replacementExe -Algorithm SHA256).Hash
$script:launched = New-Object 'System.Collections.Generic.List[string]'
$script:requested = New-Object 'System.Collections.Generic.List[string]'
$releaseTag = 'v' + ([version](Get-Item -LiteralPath $script:replacementExe).VersionInfo.FileVersion).ToString(3)
$script:downloadPrefix = 'https://github.com/Cinicmanager/glukoboy/releases/download/' + $releaseTag + '/'
$installedExe = Join-Path $testRoot 'Glukoboy.exe'
$global:GlukoboyDeliveryFixture = @{
    Source = $script:replacementExe; Hash = $script:replacementHash
    Launched = $script:launched; Requested = $script:requested
    Prefix = $script:downloadPrefix; Installed = $installedExe; Root = $testRoot
    Tag = $releaseTag
}
Copy-Item -LiteralPath $OldExe -Destination $installedExe
Copy-Item -LiteralPath (Join-Path $repoPath 'src\update.ps1') -Destination (Join-Path $testRoot 'update.ps1')
$settingsPath = Join-Path $testRoot 'settings.ini'
[IO.File]::WriteAllText($settingsPath, 'Parent settings must survive this update.')

# Exercise the unchanged manual updater with local downloads and a launch spy.
# No network, running-game lookup, keyboard prompt or real EXE launch is used.
function Invoke-RestMethod {
    [CmdletBinding()] param([string]$Uri, [string]$Method, [string]$UserAgent, $Headers, [int]$TimeoutSec)
    if ($Uri -ne 'https://api.github.com/repos/Cinicmanager/glukoboy/releases/latest') { throw 'Unexpected API address' }
    [void]$global:GlukoboyDeliveryFixture.Requested.Add($Uri)
    return [pscustomobject]@{
        tag_name = $global:GlukoboyDeliveryFixture.Tag
        assets = @(
            [pscustomobject]@{ name = 'Glukoboy.exe'; browser_download_url = $global:GlukoboyDeliveryFixture.Prefix + 'Glukoboy.exe' },
            [pscustomobject]@{ name = 'Glukoboy.exe.sha256'; browser_download_url = $global:GlukoboyDeliveryFixture.Prefix + 'Glukoboy.exe.sha256' }
        )
    }
}
function Invoke-WebRequest {
    [CmdletBinding()] param([string]$Uri, [switch]$UseBasicParsing, [string]$UserAgent, [int]$TimeoutSec, [string]$OutFile)
    [void]$global:GlukoboyDeliveryFixture.Requested.Add($Uri)
    if ($Uri -eq ($global:GlukoboyDeliveryFixture.Prefix + 'Glukoboy.exe')) {
        if ([IO.Path]::GetFullPath($OutFile) -ne ($global:GlukoboyDeliveryFixture.Installed + '.new')) { throw 'Unexpected download destination' }
        Copy-Item -LiteralPath $global:GlukoboyDeliveryFixture.Source -Destination $OutFile
        return
    }
    if ($Uri -eq ($global:GlukoboyDeliveryFixture.Prefix + 'Glukoboy.exe.sha256')) {
        return [pscustomobject]@{ Content = $global:GlukoboyDeliveryFixture.Hash + '  Glukoboy.exe' }
    }
    throw 'Unexpected download address'
}
function Get-Process { [CmdletBinding()] param([string]$Name) return @() }
function Read-Host { param([string]$Prompt) return '' }
function Start-Process {
    [CmdletBinding()] param([string]$FilePath, [string]$WorkingDirectory)
    if ($FilePath -ne $global:GlukoboyDeliveryFixture.Installed -or $WorkingDirectory -ne $global:GlukoboyDeliveryFixture.Root) { throw 'Unexpected launch destination' }
    [void]$global:GlukoboyDeliveryFixture.Launched.Add($FilePath)
}
try { & (Join-Path $testRoot 'update.ps1') }
finally { Remove-Variable -Name GlukoboyDeliveryFixture -Scope Global }
if ((Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash -ne $script:replacementHash) { throw 'Update did not install the exact new EXE' }
if ($script:launched.Count -ne 1) { throw 'Updater must request exactly one game launch' }
if ($script:requested.Count -ne 3) { throw 'Updater should download only release metadata, EXE and checksum' }
if ([IO.File]::ReadAllText($settingsPath) -ne 'Parent settings must survive this update.') { throw 'Parent settings changed' }
if (Test-Path -LiteralPath ($installedExe + '.new')) { throw 'Unfinished download remains' }
if (Test-Path -LiteralPath (Join-Path $testRoot 'Glukoboy.Diagnostics.exe')) { throw 'Updater unexpectedly requires a separate helper file' }
$assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom($installedExe)
if (@($assembly.GetManifestResourceNames() | Where-Object { $_.EndsWith('.exe', [StringComparison]::OrdinalIgnoreCase) }).Count -ne 0) { throw 'Monitoring executable still embedded in the update' }
if ($null -ne $assembly.GetType('Bubliklyuk.DiagnosticLauncher', $false)) { throw 'Monitoring launcher still compiled in the update' }
Write-Output ('PASS: EXE-only manual update removes monitoring, preserves settings and requests launch; ' + $testRoot)
