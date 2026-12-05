$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$module = Import-Module (Join-Path $root 'compatibility/FairplayUpdate.psm1') -Force -PassThru
$temp = Join-Path (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path ('fairplay-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $csgo = Join-Path $temp 'csgo'
    $source = Join-Path $temp 'source'
    New-Item -ItemType Directory -Path $csgo,$source | Out-Null
    if (Get-FairplayInstalledVersion $csgo) { throw 'Unknown installs must not report a version.' }
    Set-Content -LiteralPath (Join-Path $csgo 'fairplay-installed.json') -Value '{"Version":"1.4.10-fairplay.2"}'
    Set-Content -LiteralPath (Join-Path $source 'manifest.json') -Value '{"Version":"1.4.10-fairplay.10","Prerelease":false}'
    Set-Content -LiteralPath (Join-Path $source 'Install.ps1') -Value @"
param([string]`$Csgo)
Set-Content -LiteralPath (Join-Path `$Csgo 'fairplay-installed.json') -Value '{"Version":"1.4.10-fairplay.10"}'
"@
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = Join-Path $temp 'update.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($source,$archive)
    $asset = @{
        name = 'CS2-Bot-Improver-Fairplay-Update-v1.4.10-fairplay.10-2026-12-04.zip'
        state = 'uploaded'
        size = (Get-Item -LiteralPath $archive).Length
        digest = 'sha256:' + (Get-FileHash -LiteralPath $archive).Hash
    }
    $release = @{tag_name = 'v1.4.10-fairplay.10'; draft = $false; prerelease = $false; assets = @($asset)}
    $update = Find-FairplayUpdate (Get-FairplayInstalledVersion $csgo) $release
    if ($update.Tag -ne $release.tag_name) { throw 'Numeric version comparison failed.' }
    if (Find-FairplayUpdate '1.4.10-fairplay.11' $release) { throw 'Downgrade offered.' }
    $release.prerelease = $true
    if (Find-FairplayUpdate '1.4.10-fairplay.2' $release) { throw 'Prerelease offered.' }

    $bad = $update.PSObject.Copy()
    $bad.SHA256 = '0' * 64
    $failed = $false
    try { Expand-FairplayUpdate $archive (Join-Path $temp 'bad') $bad } catch { $failed = $_.Exception.Message -like '*digest*' }
    if (!$failed) { throw 'Wrong digest accepted.' }

    & $module {
        param($ArchivePath,$GamePath,$SelectedUpdate)
        function Invoke-WebRequest {
            param($Uri,$OutFile,$TimeoutSec,$ErrorAction,[switch]$UseBasicParsing)
            Copy-Item -LiteralPath $ArchivePath -Destination $OutFile
        }
        function Assert-FairplayProgramsClosed {}
        Install-FairplayUpdate $GamePath $SelectedUpdate
    } $archive $csgo $update
    if ((Get-FairplayInstalledVersion $csgo) -ne '1.4.10-fairplay.10') { throw 'Update did not record version.' }
    Write-Output 'PASS numeric releases, prerelease and downgrade filtering, ZIP integrity and update handoff.'
} finally {
    $resolved = (Resolve-Path -LiteralPath $temp).Path
    if ($resolved -eq $temp) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
