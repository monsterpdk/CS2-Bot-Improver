param([Parameter(Mandatory)][string]$Csgo)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()

$module = Join-Path $PSScriptRoot 'FairplayUpdate.psm1'
Import-Module $module -Force
$state = @{ Job = $null; Action = ''; Update = $null }
$form = [Windows.Forms.Form]::new()
$form.Text = 'CS2 Bot Improver - Fairplay'
$form.ClientSize = [Drawing.Size]::new(495, 165)
$form.FormBorderStyle = 'FixedDialog'
$form.MaximizeBox = $false
$form.StartPosition = 'Manual'
$workArea = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$form.Location = [Drawing.Point]::new(
    [Math]::Max($workArea.Left, $workArea.Right - $form.Width - 24),
    $workArea.Top + [Math]::Max(0, [int](($workArea.Height - $form.Height) / 2))
)

$version = [Windows.Forms.Label]::new()
$version.SetBounds(18, 19, 458, 24)
$version.Font = [Drawing.Font]::new('Segoe UI', 11, [Drawing.FontStyle]::Bold)
$status = [Windows.Forms.Label]::new()
$status.SetBounds(18, 52, 458, 60)
$status.Font = [Drawing.Font]::new('Segoe UI', 9)
$check = [Windows.Forms.Button]::new()
$check.SetBounds(18, 122, 145, 28)
$check.Text = 'Check for updates'
$install = [Windows.Forms.Button]::new()
$install.SetBounds(174, 122, 180, 28)
$install.Visible = $false
$form.Controls.AddRange(@($version, $status, $check, $install))

function Show-InstalledVersion {
    $installed = Get-FairplayInstalledVersion $Csgo
    $label = Get-FairplayInstalledLabel $Csgo
    $version.Text = if ($installed) { "Installed Fairplay: $label" } else { 'Installed Fairplay: version unknown' }
    $check.Enabled = [bool]$installed
    if (!$installed) { $status.Text = 'Run a Fairplay installer with version tracking once to enable updates.' }
}

function Start-UpdateJob([string]$Action) {
    if ($state.Job) { return }
    $check.Enabled = $false
    $install.Enabled = $false
    $state.Action = $Action
    $status.Text = if ($Action -eq 'check') { 'Checking GitHub...' } else { 'Downloading, verifying and installing the update...' }
    try {
        $state.Job = Start-Job -ArgumentList $module,$Csgo,$Action,$state.Update -ScriptBlock {
            param($ModulePath,$GamePath,$Action,$Update)
            $ErrorActionPreference = 'Stop'
            Import-Module $ModulePath -Force
            if ($Action -eq 'check') { Get-FairplayUpdate $GamePath }
            else { Install-FairplayUpdate $GamePath $Update }
        }
    } catch {
        $status.Text = $_.Exception.Message
        $check.Enabled = $true
        $install.Enabled = $true
    }
}
$check.Add_Click({ Start-UpdateJob 'check' })
$install.Add_Click({
    try { Assert-FairplayProgramsClosed } catch { $status.Text = $_.Exception.Message; return }
    Start-UpdateJob 'install'
})

$timer = [Windows.Forms.Timer]::new()
$timer.Interval = 250
$timer.Add_Tick({
    if (!$state.Job -or $state.Job.State -in @('Running','NotStarted')) { return }
    try {
        $result = Receive-Job -Job $state.Job -ErrorAction Stop
        if ($state.Job.State -ne 'Completed') { throw 'The update task did not complete.' }
        if ($state.Action -eq 'install') {
            $state.Update = $null
            $status.Text = 'Update installed. Open the original panel again with Start-CompatiblePanel.cmd.'
        } else {
            $state.Update = $result
            $status.Text = if ($state.Update) {
                'Close CS2 and the original panel before installing.'
            } else { 'You have the latest supported Fairplay release.' }
        }
    } catch {
        $status.Text = $_.Exception.Message
        if ($state.Action -eq 'check') { $state.Update = $null }
    } finally {
        Remove-Job -Job $state.Job -Force
        $state.Job = $null
        Show-InstalledVersion
        $install.Visible = [bool]$state.Update
        $install.Enabled = [bool]$state.Update
        if ($state.Update) { $install.Text = "Update to $($state.Update.Tag)" }
    }
})
$form.Add_FormClosing({
    param($sender,$eventArgs)
    if ($state.Job -and $state.Action -eq 'install') { $eventArgs.Cancel = $true }
})
$form.Add_Shown({
    Show-InstalledVersion
    if ($check.Enabled) { Start-UpdateJob 'check' }
})
$timer.Start()
try { [void]$form.ShowDialog() }
finally {
    $timer.Dispose()
    if ($state.Job) { Remove-Job -Job $state.Job -Force }
    $form.Dispose()
}
