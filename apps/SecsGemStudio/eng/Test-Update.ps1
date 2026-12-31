# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

<#
.SYNOPSIS
    Installs Studio, publishes a newer one for it, and sees that it finds that one, installs it and opens again.

.DESCRIPTION
    For a build server or a virtual machine, as Test-Installer.ps1: it changes the computer that it runs on, and it
    stops where Studio is installed already. The newer one is the same installer with a higher number, and GitHub is
    a program on this computer. Everything between them is what somebody has: the button, the file that is fetched
    and compared, the installer, and Windows, which closes Studio and opens it again.

    It needs an installer, and somebody at the screen who touches nothing for a minute.

.PARAMETER From
    The folder with the installer. artifacts/setup by default.

.PARAMETER Pictures
    Where to put what it looks like. artifacts/setup-check by default.
#>
[CmdletBinding()]
param([string] $From, [string] $Pictures)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
if (-not $From) { $From = Join-Path $repository 'artifacts/setup' }
if (-not $Pictures) { $Pictures = Join-Path $repository 'artifacts/setup-check' }

$Pictures = (New-Item -ItemType Directory -Force $Pictures).FullName
. (Join-Path $PSScriptRoot 'Checks.ps1')

$setup = Get-Item (Join-Path $From 'secsgemstudio-v*-setup.exe') -ErrorAction Ignore
if (-not $setup) { Write-Warning "There is no installer in $From, so there is nothing to update with."; return }
if (Test-Path $program) { throw "There is a Studio in $program already." }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

function Find-Control([System.Diagnostics.Process] $Of, [string] $Id) {
    $Of.Refresh()
    if ($Of.HasExited -or $Of.MainWindowHandle -eq 0) { return }
    $named = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    [System.Windows.Automation.AutomationElement]::FromHandle($Of.MainWindowHandle).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $named)
}

function Push-Button([System.Windows.Automation.AutomationElement] $Button) {
    $Button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

# ---- what is published

$old = [Version] ($setup.Name -replace '^secsgemstudio-v|-setup\.exe$')
$new = "$($old.Major).$($old.Minor + 1).0"
$place = Join-Path ([System.IO.Path]::GetTempPath()) 'SecsGemStudio-releases'
if (Test-Path $place) { Remove-Item $place -Recurse -Force }
$null = New-Item -ItemType Directory $place
$file = "secsgemstudio-v$new-setup.exe"
Copy-Item $setup (Join-Path $place $file)
$server = 'http://127.0.0.1:8123'
ConvertTo-Json -Depth 5 -InputObject @(
    @{
        tag_name = "app-v$new"; name = $null; body = "What is **new** in $new."; draft = $false; prerelease = $false
        html_url = "$server/"; published_at = '2027-01-15T08:00:00Z'
        assets = @(@{
            name = $file; state = 'uploaded'; size = $setup.Length; browser_download_url = "$server/$file"
            digest = "sha256:$((Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant())"
        })
    }
) | Set-Content (Join-Path $place 'releases.json')

$listener = [System.Net.HttpListener]::new()
$listener.Prefixes.Add("$server/")
$listener.Start()
$answers = Start-ThreadJob {
    $listener = $using:listener
    while ($listener.IsListening) {
        try { $asked = $listener.GetContext() } catch { return }

        # Before it is answered: nothing of a question is left afterwards.
        "$($asked.Request.HttpMethod) $($asked.Request.Url.AbsolutePath) $($asked.Request.UserAgent)"
        $path = Join-Path $using:place $asked.Request.Url.AbsolutePath.TrimStart('/')
        if (Test-Path $path -PathType Leaf) {
            $bytes = [System.IO.File]::ReadAllBytes($path)
            $asked.Response.ContentLength64 = $bytes.Length
            $asked.Response.OutputStream.Write($bytes, 0, $bytes.Length)
        }
        else { $asked.Response.StatusCode = 404 }
        $asked.Response.Close()
    }
}

# The name has what names have that people give.
$project = Join-Path ([System.IO.Path]::GetTempPath()) 'Máy khắc số 1.sgs'
if (Test-Path $project) { Remove-Item $project -Recurse -Force }
Copy-Item (Join-Path $PSScriptRoot '../tests/Persistence.UnitTests/Fixtures/schema-2.sgs') $project -Recurse

try {
    Invoke-Program 'It installs' 180 $setup.FullName ($silent + '/LANG=vietnamese')

    # Whatever the installer puts there again was put there by it.
    $notices = Join-Path $program 'THIRD-PARTY-NOTICES.txt'
    Remove-Item $notices

    # Only what is started from here asks here.
    $env:SECSGEMSTUDIO_RELEASES = "$server/releases.json"
    $first = Start-Process $studio -ArgumentList "`"$project`"" -PassThru
    $null = Wait-Until 'Studio opens the project' 60 { $first.Refresh(); $first.MainWindowTitle -like '*12*SecsGemStudio' }
    $env:SECSGEMSTUDIO_RELEASES = $null

    $version = Wait-Until 'It says by itself that there is a newer one' 60 { Find-Control $first 'Version' | Where-Object { $_.Current.HelpText -like "*$new*" } }
    Push-Button $version
    $update = Wait-Until 'It shows it' 30 { Find-Control $first 'Update' }
    Start-Sleep -Seconds 1
    Save-Screen 'update-1-versions'
    Push-Button $update

    $null = Wait-Until 'The installer closes it' 180 { $first.HasExited }
    Write-Host "  after $([int] ($first.ExitTime - $first.StartTime).TotalSeconds) s"
    $second = Wait-Until 'It opens again, with the project' 120 { Get-Process SecsGemStudio -ErrorAction Ignore | Where-Object { $_.Id -ne $first.Id -and $_.MainWindowTitle -like '*12*SecsGemStudio' } }
    Start-Sleep -Seconds 2
    Save-Screen 'update-2-again'
    if (-not (Test-Path $notices)) { throw 'Studio is open again, and nothing was installed.' }

    $null = $second.CloseMainWindow()
    if (-not $second.WaitForExit(20000)) { $second.Kill(); throw 'It does not close.' }
    Invoke-Program 'It goes' 120 (Join-Path $program 'unins000.exe') $silent
    $null = Wait-Until 'Nothing of the program is left' 30 { -not (Test-Path $program) }
    if (Test-Path (Join-Path $env:LOCALAPPDATA 'SecsGemStudio')) { throw 'What it has fetched is still there.' }
}
catch {
    Save-Screen 'update-failed'
    Get-ChildItem (Join-Path $env:LOCALAPPDATA 'SecsGemStudio') -Recurse -ErrorAction Ignore | ForEach-Object { Write-Host $_.FullName }
    Get-Content (Join-Path $env:LOCALAPPDATA 'SecsGemStudio/logs/*') -ErrorAction Ignore | Select-Object -Last 40 | Write-Host
    throw
}
finally {
    $listener.Stop()
    $answers | Wait-Job | Receive-Job | ForEach-Object { Write-Host "  $_" }
    Remove-Job $answers
}

Remove-Item $project, $place -Recurse -Force
Write-Host 'All of it is so.'
