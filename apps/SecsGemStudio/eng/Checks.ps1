# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

# What Test-Installer.ps1 and Test-Update.ps1 have in common. They say where the pictures go.

$program = Join-Path $env:LOCALAPPDATA 'Programs\Barbatos Labs\SecsGemStudio'
$settings = Join-Path $env:LOCALAPPDATA 'Barbatos Labs\{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}'
$studio = Join-Path $program 'SecsGemStudio.exe'
$silent = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'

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
