param([Parameter(Mandatory)][string]$Package, [string]$Baseline, [switch]$NoPanelSettings)
$ErrorActionPreference = 'Stop'
$testRoot = Join-Path $PSScriptRoot ('test-output\' + [DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff'))
$originalPackage=$Package
$Package=Join-Path $testRoot 'package'
New-Item -ItemType Directory -Path $Package -Force | Out-Null
foreach($item in Get-ChildItem -LiteralPath $originalPackage -Force | Where-Object { $_.Name -ne 'source' }) { Copy-Item -LiteralPath $item.FullName -Destination $Package -Recurse }
$fixture = Join-Path $testRoot 'game\csgo'
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
if ($Baseline) { foreach ($item in Get-ChildItem -LiteralPath $Baseline -Force) { Copy-Item -LiteralPath $item.FullName -Destination $fixture -Recurse } }
function Get-Process { param($ErrorAction) return @() } # Test fixture only.
function Assert($Condition, [string]$Message) { if (!$Condition) { throw $Message } }
function Expect-Rejection([string]$Message) {
    $rejected = $false
    try { & (Join-Path $Package 'Install.ps1') -Csgo $fixture } catch { $rejected = $_.Exception.Message -like ('*' + $Message + '*') }
    Assert $rejected ('Expected rejection: ' + $Message)
}
function Snapshot {
    $hashes = @{}
    foreach ($file in Get-ChildItem -LiteralPath $fixture -Recurse -File) {
        $relative = $file.FullName.Substring($fixture.Length + 1)
        if ($relative -notlike '_botimprover_backups\*') { $hashes[$relative] = (Get-FileHash -LiteralPath $file.FullName).Hash }
    }
    return $hashes
}
function Assert-Snapshot($Expected) {
    $actual = Snapshot
    Assert ($actual.Count -eq $Expected.Count) 'Snapshot file count changed.'
    foreach ($path in $Expected.Keys) { Assert ($actual[$path] -eq $Expected[$path]) ('Snapshot mismatch: ' + $path) }
}
$manifest = Get-Content -LiteralPath (Join-Path $Package 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
# Synthetic bytes in this disposable fixture exercise exact game hash guards.
$nativeSettingsPath=Join-Path $Package 'payload\NativeCompatibilitySettings.json'
$nativeSettings=Get-Content -LiteralPath $nativeSettingsPath -Raw | ConvertFrom-Json
foreach($pair in @(@('bin\win64\server.dll','ServerSHA256'),@('..\bin\win64\engine2.dll','EngineSHA256'),@('..\bin\win64\networksystem.dll','NetworkSHA256'),@('..\bin\win64\tier0.dll','Tier0SHA256'),@('..\bin\win64\schemasystem.dll','SchemaSystemSHA256'))) {
    $binary=Join-Path $fixture $pair[0]
    New-Item -ItemType Directory -Path (Split-Path $binary -Parent) -Force | Out-Null
    [IO.File]::WriteAllText($binary,'synthetic audited '+$pair[0])
    $nativeSettings.($pair[1])=(Get-FileHash -LiteralPath $binary).Hash
}
$nativeSettings | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $nativeSettingsPath -Encoding UTF8
($manifest.Files | Where-Object { $_.Path -eq 'NativeCompatibilitySettings.json' }).SHA256=(Get-FileHash -LiteralPath $nativeSettingsPath).Hash
$manifest | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $Package 'manifest.json') -Encoding UTF8
$stock = "GameInfo`r`n{`r`n FutureSetting preserve`r`n FileSystem`r`n {`r`n SearchPaths`r`n {`r`n Game csgo`r`n Game core`r`n }`r`n }`r`n}`r`n"
[IO.File]::WriteAllText((Join-Path $fixture 'gameinfo.gi'), $stock)
Set-Content -LiteralPath (Join-Path $fixture 'steam.inf') -Value 'ClientVersion=9999999' -Encoding ASCII
$serverFixture=Join-Path $fixture 'bin\win64\server.dll'
$serverBytes=[IO.File]::ReadAllBytes($serverFixture)
try { [IO.File]::WriteAllBytes($serverFixture,[byte[]](1,2,3)); Expect-Rejection 'Audited game binary changed' } finally { [IO.File]::WriteAllBytes($serverFixture,$serverBytes) }
if ($manifest.Dependencies.Count) {
    $dependency = Join-Path $fixture $manifest.Dependencies[0].Path
    $bytes = [IO.File]::ReadAllBytes($dependency)
    try { [IO.File]::WriteAllBytes($dependency, [byte[]](1,2,3)); Expect-Rejection 'Dependency missing or different' }
    finally { [IO.File]::WriteAllBytes($dependency, $bytes) }
    Assert (!(Test-Path -LiteralPath (Join-Path $fixture '_botimprover_backups'))) 'Dependency guard wrote a backup.'
}
$foreign = Join-Path $fixture 'addons\counterstrikesharp\plugins\InventorySimulator'
New-Item -ItemType Directory -Path $foreign -Force | Out-Null
$foreignFile = Join-Path $foreign 'InventorySimulator.dll'
[IO.File]::WriteAllText($foreignFile, 'third-party plugin fixture')
$foreignHash = (Get-FileHash -LiteralPath $foreignFile).Hash
if ($manifest.MergeCoreSettings) {
    $corePath = Join-Path $fixture 'addons\counterstrikesharp\configs\core.json'
    $core = Get-Content -LiteralPath $corePath -Raw | ConvertFrom-Json
    $core | Add-Member -NotePropertyName FutureOption -NotePropertyValue 'preserve'
    $core | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $corePath -Encoding UTF8
}
if ($manifest.GenerateReactionProfiles) {
    $activePath = Join-Path $fixture 'overrides\botprofile.vpk'
    Copy-Item -LiteralPath (Join-Path $fixture 'overrides\Medium\botprofile.vpk') -Destination $activePath
    $settings = Get-Content -LiteralPath (Join-Path $Package 'payload\ReactionSettings.json') -Raw | ConvertFrom-Json
    $lowBefore = (Get-FileHash -LiteralPath (Join-Path $fixture 'overrides\Low\botprofile.vpk')).Hash
    $vdf = Join-Path $fixture 'ServerConfig.vdf'
    if (!$NoPanelSettings) { [IO.File]::WriteAllText($vdf, '"ServerConfig" { "bot_quota" "10" "future_setting" "preserve" }') }
    $originalProfile = [IO.File]::ReadAllBytes($activePath)
    try { [IO.File]::WriteAllBytes($activePath,[byte[]](1,2,3)); Expect-Rejection 'Unknown active profile' }
    finally { [IO.File]::WriteAllBytes($activePath,$originalProfile) }
}
$before = Snapshot
& (Join-Path $Package 'Install.ps1') -VerifyOnly
$payloadPath = Join-Path $Package ('payload\' + $manifest.Files[0].Path)
$bytes = [IO.File]::ReadAllBytes($payloadPath)
try { [IO.File]::WriteAllBytes($payloadPath, [byte[]](1,2,3)); Expect-Rejection 'Package damaged' }
finally { [IO.File]::WriteAllBytes($payloadPath, $bytes) }
Assert-Snapshot $before
function Copy-Item {
    param([string]$LiteralPath, [string]$Destination)
    if ($LiteralPath -like '*\payload\*' -and $Destination -like '*\NadeSystem.dll') { throw 'Injected copy failure' }
    Microsoft.PowerShell.Management\Copy-Item -LiteralPath $LiteralPath -Destination $Destination
}
try { Expect-Rejection 'Injected copy failure' } finally { Remove-Item Function:\Copy-Item }
Assert-Snapshot $before
$installOutput = & (Join-Path $Package 'Install.ps1') -Csgo $fixture 3>&1
$installOutput | Write-Output
$foreignWarning = @($installOutput | Where-Object { $_ -is [System.Management.Automation.WarningRecord] -and $_.Message -like '*Additional plugin found: InventorySimulator*' })
Assert ($foreignWarning.Count -eq 1) 'Expected exactly one warning for the additional plugin.'
Assert ((Get-FileHash -LiteralPath $foreignFile).Hash -eq $foreignHash) 'Additional plugin was modified during install.'
if ($manifest.GenerateReactionProfiles) {
    foreach ($level in @('Medium','High')) { Assert ((Get-FileHash -LiteralPath (Join-Path $fixture ('overrides\' + $level + '\botprofile.vpk'))).Hash -eq $settings.$level.OutputSHA256) ('Reaction profile mismatch: ' + $level) }
    Assert ((Get-FileHash -LiteralPath $activePath).Hash -eq $settings.Medium.OutputSHA256) 'Selected Medium profile not retained.'
    Assert ((Get-FileHash -LiteralPath (Join-Path $fixture 'overrides\Low\botprofile.vpk')).Hash -eq $lowBefore) 'Low changed.'
    $text = [IO.File]::ReadAllText($vdf)
    Assert ($text -match '"bot_quota"\s+"16"') 'Panel quota mismatch.'
    if (!$NoPanelSettings) { Assert ($text -match '"future_setting" "preserve"') 'Panel preferences lost.' }
}
foreach ($name in @('normal','ffa','rush')) {
    $text = Get-Content -LiteralPath (Join-Path $fixture ('cfg\my_bot_' + $name + '_config.cfg')) -Raw
    Assert ($text -match '(?m)^bot_quota_mode fill' -and $text -match '(?m)^bot_quota 16') 'Population config mismatch.'
}
$successfulBackup = Get-ChildItem -LiteralPath (Join-Path $fixture '_botimprover_backups') -Directory | Sort-Object Name | Select-Object -Last 1
foreach ($entry in $manifest.Files) { Assert ((Get-FileHash -LiteralPath (Join-Path $fixture $entry.Path)).Hash -eq $entry.SHA256) ('Installed mismatch: ' + $entry.Path) }
Assert ([IO.File]::ReadAllText((Join-Path $fixture 'backup\Online\gameinfo.gi')) -ceq $stock) 'Online template did not preserve target gameinfo.'
Assert ([IO.File]::ReadAllText((Join-Path $fixture 'gameinfo.gi')).Contains('csgo/overrides/botprofile.vpk')) 'Profile mount missing.'
foreach ($relative in $manifest.ParkPaths) { Assert (!(Test-Path -LiteralPath (Join-Path $fixture $relative))) ('Old path still active: ' + $relative) }
if ($manifest.MergeCoreSettings) {
    $core = Get-Content -LiteralPath $corePath -Raw | ConvertFrom-Json
    Assert ($core.FutureOption -eq 'preserve' -and !$core.AutoUpdateEnabled -and !$core.FollowCS2ServerGuidelines) 'Core merge incorrect.'
}
if($manifest.ApplyNativeCompatibility) {
    foreach($native in $nativeSettings.Files){Assert ((Get-FileHash -LiteralPath (Join-Path $fixture $native.Path)).Hash -eq $native.OutputSHA256) ('Native adapter output mismatch: '+$native.Path)}
    foreach($data in @($nativeSettings.DataFiles | Where-Object {$_})){
        $dataHash=(Get-FileHash -LiteralPath (Join-Path $fixture $data.Path)).Hash
        Assert ($dataHash -eq $data.OutputSHA256 -or $dataHash -in @($data.AcceptedOutputSHA256)) ('Data adapter output mismatch: '+$data.Path)
    }
    Assert (@($nativeSettings.Files).Count -eq 0) 'Retired native adapters reappeared.'
    foreach($path in @('addons\counterstrikesharp\bin\win64\counterstrikesharp.dll','addons\BotHider\bin\win64\BotHider.dll','addons\BotController\bin\win64\BotController.dll')) {
        $pin=($manifest.Dependencies | Where-Object Path -eq $path).SHA256
        Assert ($pin -and (Get-FileHash -LiteralPath (Join-Path $fixture $path)).Hash -eq $pin) ('Original native dependency was changed: '+$path)
    }
}
if($manifest.ApplyBotStateCompatibility) {
    $botStateSettings=Get-Content -LiteralPath (Join-Path $Package 'payload\BotStateCompatibilitySettings.json') -Raw | ConvertFrom-Json
    Assert ((Get-FileHash -LiteralPath (Join-Path $fixture $botStateSettings.Path)).Hash -eq $botStateSettings.SHA256) 'BotState adapter output mismatch.'
}
$installedVersion = Get-Content -LiteralPath (Join-Path $fixture 'fairplay-installed.json') -Raw | ConvertFrom-Json
Assert ($installedVersion.Version -eq $manifest.Version) 'Installed Fairplay version marker differs.'
$installed = Snapshot
& (Join-Path $Package 'Install.ps1') -Csgo $fixture
$reinstallBackup = Get-ChildItem -LiteralPath (Join-Path $fixture '_botimprover_backups') -Directory | Sort-Object Name | Select-Object -Last 1
& (Join-Path $Package 'Restore.ps1') -Backup $reinstallBackup.FullName
Assert-Snapshot $installed
$backupFile = $before.Keys | Where-Object { Test-Path -LiteralPath (Join-Path $successfulBackup.FullName ('files\' + $_)) } | Select-Object -First 1
$saved = Join-Path $successfulBackup.FullName ('files\' + $backupFile)
$bytes = [IO.File]::ReadAllBytes($saved)
$rejected = $false
try {
    [IO.File]::WriteAllBytes($saved, [byte[]](1,2,3))
    try { & (Join-Path $Package 'Restore.ps1') -Backup $successfulBackup.FullName } catch { $rejected = $_.Exception.Message -like '*Missing backup file*' }
    Assert $rejected 'Corrupted backup was not rejected.'
    Assert-Snapshot $installed
} finally { [IO.File]::WriteAllBytes($saved, $bytes) }
& (Join-Path $Package 'Restore.ps1') -Backup $successfulBackup.FullName
Assert-Snapshot $before
Write-Output 'PASS: binary/dependency and integrity guards, third-party plugin preservation, failed-copy rollback, install hashes, gameinfo, core preservation, reinstall, corrupt-backup guard and full restore.'
Write-Output ('Disposable fixture: ' + $fixture)
