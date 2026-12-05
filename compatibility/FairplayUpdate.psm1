$script:Repository = 'monsterpdk/CS2-Bot-Improver'
$script:VersionPattern = '^[vV]?(?<base>[0-9]+\.[0-9]+\.[0-9]+)-fairplay\.(?<revision>[0-9]+)$'

function ConvertTo-FairplayVersion([string]$Tag) {
    if ($Tag -notmatch $script:VersionPattern) { return }
    [version]$parsed = $null
    if ([version]::TryParse(($Matches.base + '.' + $Matches.revision), [ref]$parsed)) { $parsed }
}

function Read-FairplayInstallation([string]$Csgo) {
    $path = Join-Path $Csgo 'fairplay-installed.json'
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { return }
    try {
        $state = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
        if (ConvertTo-FairplayVersion $state.Version) { return $state }
    } catch { return }
}

function Get-FairplayInstalledVersion([string]$Csgo) {
    $installation = Read-FairplayInstallation $Csgo
    if ($installation) { return [string]$installation.Version }
}

function Get-FairplayInstalledLabel([string]$Csgo) {
    $installation = Read-FairplayInstallation $Csgo
    if ($installation) {
        if ($installation.Label) { return [string]$installation.Label }
        return [string]$installation.Version
    }
}

function Find-FairplayUpdate([string]$InstalledVersion, $Release) {
    $installed = ConvertTo-FairplayVersion $InstalledVersion
    $latest = ConvertTo-FairplayVersion $Release.tag_name
    if (!$installed -or !$latest -or $Release.draft -or $Release.prerelease -or $latest -le $installed) { return }
    $tag = [string]$Release.tag_name
    $pattern = '^CS2-Bot-Improver-Fairplay-Update-' + [regex]::Escape($tag) + '-[0-9]{4}-[0-9]{2}-[0-9]{2}\.zip$'
    $assets = @($Release.assets | Where-Object { $_.name -cmatch $pattern -and $_.state -eq 'uploaded' })
    if ($assets.Count -ne 1 -or $assets[0].digest -notmatch '^sha256:([a-fA-F0-9]{64})$') {
        throw 'The release has no unique Update ZIP with a SHA-256 digest.'
    }
    $hash = $Matches[1]
    $asset = $assets[0]
    if ($asset.size -lt 1 -or $asset.size -gt 32MB) { throw 'Unexpected Update ZIP size.' }
    [PSCustomObject]@{
        Tag = $tag
        Name = $asset.name
        Size = [long]$asset.size
        SHA256 = $hash
        Url = "https://github.com/$script:Repository/releases/download/$tag/$($asset.name)"
    }
}

function Get-FairplayUpdate([string]$Csgo) {
    $installed = Get-FairplayInstalledVersion $Csgo
    if (!$installed) { return }
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$script:Repository/releases/latest" -UserAgent 'CS2-Fairplay-Updater' -TimeoutSec 15 -ErrorAction Stop
    Find-FairplayUpdate $installed $release
}

function Expand-FairplayUpdate([string]$Archive, [string]$Destination, $Update) {
    if ((Get-Item -LiteralPath $Archive).Length -ne $Update.Size -or
        (Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $Update.SHA256) {
        throw 'The downloaded ZIP does not match the GitHub release digest.'
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
    try {
        $total = 0L
        $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        if ($zip.Entries.Count -gt 2000) { throw 'Too many ZIP entries.' }
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\','/').TrimEnd('/')
            if (!$name -or $name -match '[^a-zA-Z0-9_./ -]|(^|/)(\.{1,2}|[^/]*[. ])(/|$)|^/|//' -or !$seen.Add($name)) {
                throw 'Invalid or duplicate path in Update ZIP.'
            }
            $total += $entry.Length
            if ($total -gt 100MB) { throw 'Update ZIP expands beyond the size limit.' }
        }
    } finally { $zip.Dispose() }

    [IO.Compression.ZipFile]::ExtractToDirectory($Archive, $Destination)
    $manifestPath = Join-Path $Destination 'manifest.json'
    $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ((ConvertTo-FairplayVersion $manifest.Version) -ne (ConvertTo-FairplayVersion $Update.Tag) -or
        $manifest.Prerelease -ne $false -or !(Test-Path -LiteralPath (Join-Path $Destination 'Install.ps1') -PathType Leaf)) {
        throw 'The installer manifest does not match the selected release.'
    }
}

function Assert-FairplayProgramsClosed {
    if (Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq 'cs2' -or $_.ProcessName -eq 'Panel' -or $_.ProcessName -like 'Panel v*' }) {
        throw 'Close CS2 and the original panel, then click Update again.'
    }
}

function Invoke-FairplayInstaller([string]$Csgo, $Update) {
    Assert-FairplayProgramsClosed
    $current = Get-FairplayInstalledVersion $Csgo
    if (!$current -or (ConvertTo-FairplayVersion $Update.Tag) -le (ConvertTo-FairplayVersion $current)) {
        throw 'The installed version changed. Check for updates again.'
    }
    $tempRoot = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
    $temp = Join-Path $tempRoot ('cs2-fairplay-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $temp -ErrorAction Stop | Out-Null
    try {
        $archive = Join-Path $temp 'Update.zip'
        $expanded = Join-Path $temp 'update'
        $ProgressPreference = 'SilentlyContinue'
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri $Update.Url -OutFile $archive -TimeoutSec 90 -ErrorAction Stop
        Expand-FairplayUpdate $archive $expanded $Update
        Assert-FairplayProgramsClosed
        $installer = Join-Path $expanded 'Install.ps1'
        $result = & $installer -Csgo $Csgo
        if ((ConvertTo-FairplayVersion (Get-FairplayInstalledVersion $Csgo)) -ne (ConvertTo-FairplayVersion $Update.Tag)) {
            throw 'The installer did not record the selected version.'
        }
        $result
    } finally {
        $resolved = (Resolve-Path -LiteralPath $temp).Path
        if ($resolved -eq $temp) { Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

function Install-FairplayUpdate([string]$Csgo, $Update) {
    $mutex = [Threading.Mutex]::new($false, 'Local\CS2FairplayUpdate')
    $owned = $false
    try {
        try { $owned = $mutex.WaitOne(0) }
        catch [Threading.AbandonedMutexException] { $owned = $true }
        if (!$owned) { throw 'Another Fairplay update is in progress.' }
        Invoke-FairplayInstaller $Csgo $Update
    } finally {
        if ($owned) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

Export-ModuleMember -Function Get-FairplayInstalledVersion,Get-FairplayInstalledLabel,Get-FairplayUpdate,Find-FairplayUpdate,Expand-FairplayUpdate,Install-FairplayUpdate,Assert-FairplayProgramsClosed
