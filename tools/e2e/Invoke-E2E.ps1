<#
.SYNOPSIS
    Runs the end-to-end tests on a Hyper-V virtual machine, from start to finish, with
    one command on the host.

.DESCRIPTION
    1. Reads .e2e\settings.json (git ignores .e2e) and asks for the virtual machine's name
       if it is not there. The first time, asks for the test machine's sign-in with the
       standard Windows prompt and keeps it in .e2e, encrypted for your Windows account.
       Neither is ever printed, logged or committed.
    2. Builds the app, the runner and a copy of git (Build-E2E.ps1).
    3. Takes a standard checkpoint with a unique name. Existing checkpoints are left alone.
    4. Copies the build in through PowerShell Direct, prepares the machine
       (Initialize-E2EGuest.ps1) and restarts it, so it signs in by itself and the runner
       starts in the desktop session, where the window is visible.
    5. Follows the run, restarting or signing out the machine when a step asks for it.
    6. Copies the results to .e2e\runs\<time>, removes the automatic sign-in, then returns
       the machine to the checkpoint and deletes it, even when the run fails. If returning
       fails, the checkpoint is kept and everything stops.

    Hyper-V commands need administrator rights or membership of Hyper-V Administrators.
    Without either, the script asks once to run elevated and writes everything to
    .e2e\host.log.

.EXAMPLE
    ./tools/e2e/Invoke-E2E.ps1 -VMName <name>
#>
[CmdletBinding()]
param(
    [string]$VMName,
    [string]$GuestUser,
    [switch]$VerifySignIn,
    [switch]$Fast,
    [string[]]$Only,
    [switch]$SkipBuild,
    [switch]$Elevated
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$local = Join-Path $repository '.e2e'
$logPath = Join-Path $local 'host.log'
$settingsPath = Join-Path $local 'settings.json'
$credentialPath = Join-Path $local 'guest-credential.xml'
New-Item -ItemType Directory -Force $local | Out-Null

function Write-Log([string]$message) {
    $line = '{0}  {1}' -f (Get-Date -Format 'HH:mm:ss'), $message
    Add-Content -Path $logPath -Value $line -Encoding UTF8
    Write-Host $line
}

function Stop-Run([string]$message, [int]$code) {
    Write-Log "STOPPED: $message"
    exit $code
}

# --- Settings -------------------------------------------------------------------------
$settings = [ordered]@{ vmName = ''; guestUser = ''; guestRoot = 'C:\BastionE2E'; watch = $true; areas = @() }
if (Test-Path $settingsPath) {
    $saved = Get-Content $settingsPath -Raw | ConvertFrom-Json
    foreach ($name in @($settings.Keys)) { if ($null -ne $saved.$name) { $settings[$name] = $saved.$name } }
}
if ($VMName) { $settings.vmName = $VMName }
if ($GuestUser) { $settings.guestUser = $GuestUser }
if (-not $settings.vmName) {
    if ($Elevated) { Stop-Run 'No virtual machine name.' 2 }
    $settings.vmName = Read-Host 'Name of the Hyper-V virtual machine to test on'
}
if (-not $Elevated) { $settings | ConvertTo-Json | Set-Content -Encoding UTF8 $settingsPath }
$name = $settings.vmName
$root = $settings.guestRoot
if ($Only) { $settings.areas = $Only }

if (-not $Elevated) { Set-Content -Path $logPath -Value '' -Encoding UTF8 }

# --- Credential: asked once, kept encrypted for this Windows account -------------------
if (Test-Path $credentialPath) {
    $credential = Import-Clixml $credentialPath
}
else {
    Write-Log 'Asking for the test machine''s sign-in (standard Windows prompt).'
    $promptArguments = @{}
    if ($settings.guestUser) { $promptArguments.UserName = $settings.guestUser }
    $credential = Get-Credential @promptArguments -Message "Sign-in for the test virtual machine. A local account: its name. A Microsoft account: MicrosoftAccount\you@example.com. The account needs a password; a PIN alone is not enough. It is kept in .e2e, encrypted for your Windows account."
    if (-not $credential) { Stop-Run 'No sign-in was given.' 2 }
    # Saved only once the test machine has accepted it (below), or for the elevated copy.
    $unsavedCredential = $true
}

# --- Rights: run elevated only when Hyper-V refuses this account -----------------------
if (-not $Elevated) {
    $canManage = $true
    try {
        $probe = Get-VM -Name $name -ErrorAction Stop
        # PowerShell Direct can be refused even where Get-VM works.
        if ($probe.State -eq 'Running') { Invoke-Command -VMName $name -Credential $credential -ScriptBlock { 'ready' } -ErrorAction Stop | Out-Null }
    }
    catch [Microsoft.HyperV.PowerShell.VirtualizationException] { $canManage = $false }
    catch {
        if ("$_" -match 'credential|password|user name|logon failure') {
            Write-Log "The test machine answered: $($_.Exception.Message)"
            if ($unsavedCredential) { Stop-Run 'The test machine refused that sign-in; it was not saved. Run again to enter it anew. Nothing was changed.' 2 }
            Stop-Run 'The test machine refused the saved sign-in. Delete .e2e\guest-credential.xml and run again to enter it anew. Nothing was changed.' 2
        }
        if ("$_" -match 'permission|access|authoriz|elevat|administrator') { $canManage = $false } else { throw }
    }

    if ($unsavedCredential) { $credential | Export-Clixml $credentialPath; $unsavedCredential = $false }

    if ($VerifySignIn) {
        if ($probe.State -ne 'Running') { Stop-Run "The virtual machine is $($probe.State); start it to check the sign-in. Nothing was changed." 2 }
        Write-Log 'The test machine accepted the sign-in; it is saved in .e2e, encrypted for your Windows account. Nothing else was done.'
        exit 0
    }

    if (-not $canManage) {
        Write-Log 'Hyper-V needs administrator rights here: Windows will ask once to run this script elevated.'
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-VMName', "`"$name`"", '-Elevated')
        if ($Fast) { $arguments += '-Fast' }
        if ($SkipBuild) { $arguments += '-SkipBuild' }
        if ($Only) { $arguments += '-Only'; $arguments += "`"$($Only -join ',')`"" }
        try {
            $process = Start-Process powershell.exe -Verb RunAs -ArgumentList $arguments -PassThru -WindowStyle Minimized
        }
        catch {
            Stop-Run 'The administrator prompt was declined or timed out. Nothing was changed.' 5
        }
        $process.WaitForExit()
        exit $process.ExitCode
    }
}

# --- The virtual machine as it is now ----------------------------------------------------
$vm = Get-VM -Name $name
if ($vm.CheckpointType -ne 'Standard') { Stop-Run "The virtual machine makes '$($vm.CheckpointType)' checkpoints; the run needs standard checkpoints. Nothing was changed." 2 }
$wasRunning = $vm.State -eq 'Running'
if (-not $wasRunning -and $vm.State -ne 'Off') { Stop-Run "The virtual machine is '$($vm.State)'; start it or turn it off first. Nothing was changed." 2 }
Write-Log ("Virtual machine found ({0}), {1} existing checkpoints left alone." -f $vm.State, @(Get-VMSnapshot -VMName $name).Count)

# --- Build ---------------------------------------------------------------------------------
$package = Join-Path $local 'package.zip'
if (-not $SkipBuild -or -not (Test-Path $package)) {
    Write-Log 'Building the app, the runner and the git copy.'
    & (Join-Path $PSScriptRoot 'Build-E2E.ps1') -Output (Join-Path $local 'build') *>> $logPath
    if (-not (Test-Path $package)) { Stop-Run 'The build failed; see the lines above.' 4 }
}
if (-not (Test-Path (Join-Path $local 'build\runner\Bastion.EndToEnd.exe'))) {
    Stop-Run 'The end-to-end runner is missing from .e2e\build: an antivirus probably removed it. No exclusion was added and no security setting was changed.' 4
}

# --- Helpers for the guest -----------------------------------------------------------------
function Wait-Guest([int]$minutes) {
    $deadline = (Get-Date).AddMinutes($minutes)
    while ((Get-Date) -lt $deadline) {
        try {
            $ready = Invoke-Command -VMName $name -Credential $credential -ScriptBlock { 'ready' } -ErrorAction Stop
            if ($ready -eq 'ready') { return }
        }
        catch {
            if ("$_" -match 'credential|password|user name|logon failure') { throw 'The test machine refused the saved sign-in. Delete .e2e\guest-credential.xml and run again to enter it anew.' }
            if ("$_" -match 'permission|access is denied|elevat') { throw "PowerShell Direct was refused: $_" }
        }
        Start-Sleep -Seconds 5
    }
    throw "The test machine did not answer within $minutes minutes."
}

function Read-Status {
    try {
        return Invoke-Command -VMName $name -Credential $credential -ErrorAction Stop -ArgumentList $root -ScriptBlock {
            param($guestRoot)
            $path = Join-Path $guestRoot 'results\status.json'
            $task = Get-ScheduledTask -TaskPath '\BastionE2E\' -TaskName 'Runner' -ErrorAction SilentlyContinue
            $info = if ($task) { Get-ScheduledTaskInfo -InputObject $task } else { $null }
            [pscustomobject]@{
                Status = if (Test-Path $path) { Get-Content $path -Raw | ConvertFrom-Json } else { $null }
                TaskState = if ($task) { "$($task.State)" } else { 'missing' }
                LastResult = if ($info) { $info.LastTaskResult } else { $null }
                SignedIn = [bool](Get-Process explorer -ErrorAction SilentlyContinue)
            }
        }
    }
    catch { return $null }
}

function Restart-Guest {
    Write-Log 'Restarting the test machine.'
    try { Invoke-Command -VMName $name -Credential $credential -ScriptBlock { Restart-Computer -Force } -ErrorAction Stop } catch { }
    Start-Sleep -Seconds 20
    Wait-Guest 15
}

function Exit-GuestSession {
    Write-Log 'Signing the test user out; Windows signs it back in automatically.'
    Invoke-Command -VMName $name -Credential $credential -ScriptBlock {
        $session = (Get-CimInstance Win32_Process -Filter "Name='explorer.exe'" | Select-Object -First 1).SessionId
        if ($null -ne $session) { & logoff.exe $session }
    }
}

# --- Run -------------------------------------------------------------------------------------
$runId = Get-Date -Format 'yyyyMMdd-HHmmss'
$checkpoint = 'bastion-e2e-{0}-{1}' -f $runId, ([Guid]::NewGuid().ToString('N').Substring(0, 6))
$runFolder = Join-Path $local "runs\$runId"
$exitCode = 1

if (-not $wasRunning) {
    Write-Log 'Starting the virtual machine.'
    Start-VM -Name $name
}
Wait-Guest 15
Write-Log "Taking checkpoint $checkpoint."
Checkpoint-VM -Name $name -SnapshotName $checkpoint
$restoreNeeded = $true

try {
    Write-Log 'Copying the build into the test machine.'
    $session = New-PSSession -VMName $name -Credential $credential
    Invoke-Command -Session $session -ArgumentList $root -ScriptBlock {
        param($guestRoot)
        if (Test-Path $guestRoot) { Remove-Item $guestRoot -Recurse -Force }
        New-Item -ItemType Directory -Force $guestRoot | Out-Null
    }
    Copy-Item -ToSession $session -Path $package -Destination "$root\package.zip"
    Invoke-Command -Session $session -ArgumentList $root -ScriptBlock {
        param($guestRoot)
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $guestRoot 'package.zip'), $guestRoot)
        Remove-Item (Join-Path $guestRoot 'package.zip')
    }

    $runnerArguments = @()
    if ($Fast -or -not $settings.watch) { $runnerArguments += '--fast' }
    if ($settings.areas -and @($settings.areas).Count -gt 0) { $runnerArguments += '--only'; $runnerArguments += "`"$(@($settings.areas) -join ',')`"" }
    Write-Log 'Preparing the test machine: marker, automatic sign-in, runner task.'
    Invoke-Command -Session $session -FilePath (Join-Path $PSScriptRoot 'Initialize-E2EGuest.ps1') -ArgumentList $root, $credential.UserName, $credential.Password, ($runnerArguments -join ' ') | ForEach-Object { Write-Log "guest: $_" }
    Remove-PSSession $session

    # A fresh sign-in starts the runner in the desktop session.
    Restart-Guest
    $lastLine = ''
    $quietSince = Get-Date
    $deadline = (Get-Date).AddHours(6)

    while ($true) {
        Start-Sleep -Seconds 10
        $state = Read-Status
        if (-not $state) { continue }
        $status = $state.Status

        if ($status) {
            $line = '{0}/{1} {2}  (passed {3}, failed {4}, findings {5})' -f $status.index, $status.total, $status.step, $status.passed, $status.failed, $status.findings
            if ($line -ne $lastLine) { Write-Log $line; $lastLine = $line; $quietSince = Get-Date }

            if ($status.state -eq 'done') { Write-Log 'The run finished.'; break }

            if ($status.state -eq 'waiting') {
                # Marked first, so a status read before the runner resumes is not acted on twice.
                Invoke-Command -VMName $name -Credential $credential -ArgumentList $root -ScriptBlock {
                    param($guestRoot)
                    $path = Join-Path $guestRoot 'results\status.json'
                    $current = Get-Content $path -Raw | ConvertFrom-Json
                    $current.state = 'resuming'
                    $current | ConvertTo-Json | Set-Content -Path $path -Encoding UTF8
                }
                if ($status.request -eq 'restart') { Restart-Guest }
                elseif ($status.request -eq 'signout') { Exit-GuestSession; Start-Sleep -Seconds 30; Wait-Guest 10 }
                $lastLine = ''
                $quietSince = Get-Date
                continue
            }
        }

        if ($state.TaskState -ne 'Running' -and (Get-Date) -gt $quietSince.AddMinutes(3)) {
            if ($state.LastResult -eq 3) { throw 'The runner refused to run in the test machine (it did not find the marker or a virtual machine).' }
            throw "The runner stopped before finishing (task $($state.TaskState), result $($state.LastResult))."
        }
        if ((Get-Date) -gt $quietSince.AddMinutes(30)) { throw 'Nothing happened for 30 minutes; the run is stuck.' }
        if ((Get-Date) -gt $deadline) { throw 'The run took more than six hours.' }
    }
    $exitCode = 0
}
catch {
    Write-Log "The run failed: $($_.Exception.Message)"
    $exitCode = 1
}
finally {
    try {
        Write-Log "Copying the results to $runFolder."
        New-Item -ItemType Directory -Force $runFolder | Out-Null
        $copy = New-PSSession -VMName $name -Credential $credential
        Copy-Item -FromSession $copy -Path "$root\results\*" -Destination $runFolder -Recurse -ErrorAction SilentlyContinue
        Write-Log 'Removing automatic sign-in and the runner task from the test machine.'
        Invoke-Command -Session $copy -FilePath (Join-Path $PSScriptRoot 'Clear-E2EGuest.ps1') | ForEach-Object { Write-Log "guest: $_" }
        Remove-PSSession $copy
    }
    catch {
        Write-Log "Collecting results or clearing the test machine failed: $($_.Exception.Message). The checkpoint restore removes everything anyway."
    }

    if ($restoreNeeded) {
        Write-Log "Returning the test machine to checkpoint $checkpoint."
        try {
            # Everything since the checkpoint is thrown away, so the machine is turned off
            # rather than shut down.
            if ((Get-VM -Name $name).State -ne 'Off') { Stop-VM -Name $name -TurnOff -Force -ErrorAction Stop }
            Restore-VMSnapshot -VMName $name -Name $checkpoint -Confirm:$false -ErrorAction Stop
        }
        catch {
            $now = Get-VM -Name $name
            Write-Log "STOPPED: returning to checkpoint $checkpoint failed: $($_.Exception.Message)"
            Write-Log "The checkpoint is kept. The virtual machine is $($now.State), with every test change still in it. Nothing else was done."
            exit 6
        }
        Remove-VMSnapshot -VMName $name -Name $checkpoint -Confirm:$false
        Write-Log 'Checkpoint restored and deleted.'
        if ($wasRunning) { Start-VM -Name $name; Write-Log 'The virtual machine is running again, as it was before the run.' }
        else { Write-Log 'The virtual machine is off, as it was before the run.' }
    }
}

$summary = Join-Path $runFolder 'summary.txt'
if (Test-Path $summary) { Get-Content $summary | ForEach-Object { Write-Log $_ } }
Write-Log "Results: $runFolder"
exit $exitCode
