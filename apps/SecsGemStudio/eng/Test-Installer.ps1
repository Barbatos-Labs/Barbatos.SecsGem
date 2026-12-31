# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

<#
.SYNOPSIS
    Installs what Build-Installer.ps1 made, uses it as somebody would, and removes it again. Then the .zip.

.DESCRIPTION
    For a build server or a virtual machine: it changes the computer that it runs on. It stops where
    Studio is installed already, because it would remove that one. Where no installer could be made it
    looks at the .zip alone, and says so.

.PARAMETER From
    The folder with the installer and the .zip. artifacts/setup by default.

.PARAMETER Pictures
    Where to put what the installer and the installed Studio look like. artifacts/setup-check by default.
#>
[CmdletBinding()]
param([string] $From, [string] $Pictures)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
if (-not $From) { $From = Join-Path $repository 'artifacts/setup' }
if (-not $Pictures) { $Pictures = Join-Path $repository 'artifacts/setup-check' }

$Pictures = (New-Item -ItemType Directory -Force $Pictures).FullName
$setup = Get-Item (Join-Path $From 'secsgemstudio-v*-setup.exe') | ForEach-Object FullName
$program = Join-Path $env:LOCALAPPDATA 'Programs\Barbatos Labs\SecsGemStudio'
$settings = Join-Path $env:LOCALAPPDATA 'Barbatos Labs\{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}'
$studio = Join-Path $program 'SecsGemStudio.exe'
$bridge = Join-Path $program 'SecsGemStudio.Bridge.exe'
$silent = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'
$types = 'HKCU:\Software\Classes\.sgspkg', 'HKCU:\Software\Classes\SecsGemStudio.Package'

function Invoke-Program([string] $What, [int] $Seconds, [string] $Path, [string[]] $Arguments) {
    Write-Host "- $What"
    $run = Start-Process $Path -ArgumentList $Arguments -PassThru
    if (-not $run.WaitForExit($Seconds * 1000)) { $run.Kill($true); throw "Not over after $Seconds s: $What" }
    if ($run.ExitCode -ne 0) { throw "It ended with $($run.ExitCode): $What" }
}

function Wait-Until([string] $What, [int] $Seconds, [scriptblock] $Is) {
    Write-Host "- $What"
    for ($i = 0; $i -lt $Seconds * 4; $i++) {
        if ($found = & $Is) { return $found }
        Start-Sleep -Milliseconds 250
    }

    throw "Not so after $Seconds s: $What"
}

function Save-Screen([string] $Name) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($screen.Width, $screen.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($picture)
    $graphics.CopyFromScreen($screen.Location, [System.Drawing.Point]::Empty, $screen.Size)
    $picture.Save((Join-Path $Pictures "$Name.png"))
    $graphics.Dispose()
    $picture.Dispose()
}

# The name has what names have that people give.
$package = Join-Path ([System.IO.Path]::GetTempPath()) 'Máy khắc số 1.sgspkg'
if (Test-Path $package) { Remove-Item $package }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $PSScriptRoot '../tests/Persistence.UnitTests/Fixtures/schema-1.sgs'), $package)

if ($setup) {
    if (Test-Path $program) { throw "There is a Studio in $program already." }

    # ---- what somebody sees first. Only for looking at: nothing here can fail.

    $run = Start-Process $setup -ArgumentList '/LANG=vietnamese' -PassThru
    Start-Sleep -Seconds 6
    Save-Screen 'setup-1-folder'
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    Start-Sleep -Seconds 2
    Save-Screen 'setup-2-tasks'
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    Start-Sleep -Seconds 2
    Save-Screen 'setup-3-ready'
    $run.Kill($true)
    $run.WaitForExit()

    # ---- as somebody who speaks Vietnamese

    Invoke-Program 'It installs' 180 $setup ($silent + '/LANG=vietnamese')
    foreach ($file in $studio, $bridge, (Join-Path $program 'LICENSE.txt'), (Join-Path $program 'THIRD-PARTY-NOTICES.txt'), (Join-Path $program 'skills/secsgem-studio/SKILL.md')) {
        if (-not (Test-Path $file)) { throw "$file was not installed." }
    }

    Invoke-Program 'It checks itself' 120 $studio ('--self-check', "`"$Pictures`"")
    if (-not (Select-String -Path (Join-Path $Pictures 'wire.txt') -Pattern 'đã kết nối' -Encoding utf8 -Quiet)) { throw 'It does not speak the language that it was installed in.' }

    Write-Host '- It runs a package without a window'
    & $bridge run $package --speed 20
    if ($LASTEXITCODE -ne 0) { throw "The bridge ended with $LASTEXITCODE." }

    Start-Process $package
    $open = Wait-Until 'A double click on a package opens it' 60 { Get-Process SecsGemStudio -ErrorAction Ignore | Where-Object MainWindowTitle -like '*12*SecsGemStudio' }
    Save-Screen 'package'

    # ---- a newer one over it, while it is open

    Invoke-Program 'It installs over a Studio that is open' 180 $setup ($silent + '/LANG=english')
    if (-not $open.WaitForExit(10000)) { throw 'The Studio that was open still is.' }

    # ---- and gone

    Invoke-Program 'It goes' 120 (Join-Path $program 'unins000.exe') $silent
    $null = Wait-Until 'Nothing of the program is left' 30 { -not (Test-Path $program) }
    foreach ($key in $types) { if (Test-Path $key) { throw "$key is still there." } }
    if (Test-Path (Join-Path $env:LOCALAPPDATA 'SecsGemStudio')) { throw 'Its logs are still there.' }
    if (-not (Test-Path $settings)) { throw 'What somebody has set went with it.' }
}
else { Write-Warning "There is no installer in $From, so only the .zip is looked at." }

# ---- without installing

$portable = Join-Path ([System.IO.Path]::GetTempPath()) 'SecsGemStudio-check'
if (Test-Path $portable) { Remove-Item $portable -Recurse -Force }
Expand-Archive (Get-Item (Join-Path $From 'secsgemstudio-v*-portable.zip')).FullName $portable
Write-Host '- The .zip runs as well'
& (Get-Item (Join-Path $portable '*/SecsGemStudio.Bridge.exe')).FullName run $package --speed 20
if ($LASTEXITCODE -ne 0) { throw "The bridge of the .zip ended with $LASTEXITCODE." }

Remove-Item $portable -Recurse -Force
Remove-Item $package
Write-Host 'All of it is so.'
