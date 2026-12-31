# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

<#
.SYNOPSIS
    Makes what is given to somebody who wants SecsGemStudio: an installer, and the same as a .zip.

.DESCRIPTION
    Both have .NET in them, so the computer needs nothing beforehand. The version is the one in
    Directory.Build.props beside the solution, and in no other place.

    The installer is made on Windows only, because its compiler is a program for Windows. Elsewhere
    there is the .zip and a line that says so.

    Nothing is published. A GitHub Release of this repository starts the workflow that pushes the NuGet
    packages, so do not make one for Studio alone.

.PARAMETER Output
    Where they go. artifacts/setup by default. What an earlier run left there is replaced.

.EXAMPLE
    pwsh apps/SecsGemStudio/setup/build.ps1
#>
[CmdletBinding()]
param([string] $Output)

$ErrorActionPreference = 'Stop'
$studio = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$repository = (Resolve-Path (Join-Path $studio '../..')).Path
$app = Join-Path $studio 'src/App/Barbatos.SecsGemStudio.App.csproj'

if (-not $Output) { $Output = Join-Path $repository 'artifacts/setup' }

$Output = (New-Item -ItemType Directory -Force $Output).FullName
$version = dotnet msbuild $app -getProperty:Version
$name = "SecsGemStudio-$version"

# A folder with the name that somebody sees who opens the .zip.
$work = Join-Path $Output 'work'
$program = Join-Path $work $name
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
Remove-Item (Join-Path $Output 'SecsGemStudio-*'), (Join-Path $Output 'SHA256SUMS.txt') -Force -ErrorAction Ignore

Write-Host "SecsGemStudio $version"
dotnet publish $app -c Release -r win-x64 --self-contained -o $program `
    -p:DebugType=none -p:PublishDocumentationFiles=false -p:PublishReferencesDocumentationFiles=false `
    --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Studio was not published.' }

# ---- whose work is in it

$libraries = foreach ($file in 'SecsGemStudio.deps.json', 'SecsGemStudio.Bridge.deps.json') {
    $deps = Get-Content (Join-Path $program $file) -Raw | ConvertFrom-Json
    foreach ($library in $deps.libraries.PSObject.Properties) {
        if ($library.Value.type -in 'package', 'runtimepack') { $library.Name -replace '^runtimepack\.' }
    }
}

$notices = Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.txt'
$named = Get-Content $notices | ForEach-Object { ($_ -split '\s{2,}')[0] }
$missing = $libraries | ForEach-Object { ($_ -split '/')[0] } | Sort-Object -Unique | Where-Object { $_ -notin $named }
if ($missing) { throw "THIRD-PARTY-NOTICES.txt does not name $($missing -join ', '). Say there whose it is, and under which license." }

$runtime = ($libraries | Where-Object { $_ -like 'Microsoft.NETCore.App.Runtime.*' } | Select-Object -First 1).ToLowerInvariant()
$packages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*'
Copy-Item (Join-Path $packages "$runtime/THIRD-PARTY-NOTICES.TXT") (Join-Path $program 'dotnet-THIRD-PARTY-NOTICES.txt')
Copy-Item $notices $program
Copy-Item (Join-Path $repository 'LICENSE.md') (Join-Path $program 'LICENSE.txt')

# ---- the .zip

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $Output "$name-portable.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($program, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)

# ---- the installer

if ($IsWindows -or $env:OS -eq 'Windows_NT') {
    $tools = Join-Path $PSScriptRoot 'Setup.csproj'
    dotnet restore $tools --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'The compiler of the installer was not found.' }

    & (dotnet msbuild $tools -getProperty:InnoSetupCompiler) /Q "/DVersion=$version" "/DSource=$program" "/DOutput=$Output" (Join-Path $PSScriptRoot 'SecsGemStudio.iss')
    if ($LASTEXITCODE -ne 0) { throw 'The installer was not made.' }
}
else {
    Write-Warning 'No installer: its compiler runs on Windows only.'
}

Remove-Item $work -Recurse -Force

# Neither is signed, so this is how somebody can tell that a copy is the one that was made here.
$made = Get-ChildItem $Output -Filter 'SecsGemStudio-*' | Sort-Object Name
$made | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" } | Set-Content (Join-Path $Output 'SHA256SUMS.txt')
$made | ForEach-Object { Write-Host ('{0,8:N1} MB  {1}' -f ($_.Length / 1MB), $_.FullName) }
