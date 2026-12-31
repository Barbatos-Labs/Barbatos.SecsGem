# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

<#
.SYNOPSIS
    Makes what is given to somebody who wants SecsGemStudio: an installer, and the same as a .zip.

.DESCRIPTION
    Both have .NET in them, so the computer needs nothing beforehand. What they are made of is in
    Barbatos.SecsGemStudio.json, beside this file, and they go to artifacts/setup. What an earlier run
    left there is replaced.

    The installer is made by barbatos-pack, the packaging engine of Barbatos Labs. That comes from a
    private feed, with a token in BARBATOS_PACKAGES_TOKEN, and the compiler that it calls is a program for
    Windows. Without the one or the other there is the .zip, and a line that says so.

    Nothing is published. A GitHub Release of this repository starts the workflow that pushes the NuGet
    packages, so do not make one for Studio alone.

.PARAMETER Engine
    A barbatos-pack in place of the one from the feed, for whoever changes the engine.

.EXAMPLE
    pwsh apps/SecsGemStudio/packaging/build.ps1
#>
[CmdletBinding()]
param([string] $Engine)

$ErrorActionPreference = 'Stop'
$studio = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$recipe = Join-Path $PSScriptRoot 'Barbatos.SecsGemStudio.json'
$said = Get-Content $recipe -Raw | ConvertFrom-Json -AsHashtable
$build = $said.Build
$version = $said.Identity.Version

# The engine leaves what it makes where the file says, and so does this where it works without it.
$program = [System.IO.Path]::GetFullPath((Join-Path $studio $build.OutputDirectory.Replace('{Version}', $version)))
$output = Split-Path $program
if (Test-Path $output) { Remove-Item $output -Recurse -Force }

# ---- the engine, and the compiler that it calls

$missing = @()
if (-not $Engine -and -not $env:BARBATOS_PACKAGES_TOKEN) { $missing += 'BARBATOS_PACKAGES_TOKEN is not set, which barbatos-pack is fetched with' }

if (-not (Get-Command ISCC.exe -ErrorAction Ignore)) {
    if ($IsWindows) {
        $tools = Join-Path $PSScriptRoot 'Setup.csproj'
        dotnet restore $tools --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { throw 'The compiler of the installer was not found.' }

        $env:PATH = (Split-Path (dotnet msbuild $tools -getProperty:InnoSetupCompiler)) + [System.IO.Path]::PathSeparator + $env:PATH
    }
    else { $missing += 'the compiler that makes one runs on Windows only' }
}

# ---- the program, and the installer with it

Write-Host "SecsGemStudio $version"

if (-not $missing) {
    if ($Engine) { & $Engine release --profile $recipe }
    else {
        # The version of the tool is in .config here, and a tool is looked for from the current folder up.
        Push-Location $PSScriptRoot
        try {
            dotnet tool restore --configfile engine.nuget.config
            if ($LASTEXITCODE -ne 0) { throw 'barbatos-pack was not found in the feed, or the token may not read it.' }
            dotnet tool run barbatos-pack release --profile $recipe
        }
        finally { Pop-Location }
    }

    if ($LASTEXITCODE -ne 0) { throw 'The installer was not made.' }
}
else {
    $properties = $build.Properties.GetEnumerator() | ForEach-Object { "-p:$($_.Key)=$($_.Value)" }
    dotnet publish (Join-Path $studio $build.Project) -c $build.Configuration -f $build.ExpectedTargetFramework `
        -r $build.RuntimeIdentifier --self-contained -o $program @properties --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Studio was not published.' }

    Write-Warning "No installer: $($missing -join '; ')."
}

# ---- whose work is in it

$libraries = foreach ($file in 'SecsGemStudio.deps.json', 'SecsGemStudio.Bridge.deps.json') {
    $deps = Get-Content (Join-Path $program $file) -Raw | ConvertFrom-Json
    foreach ($library in $deps.libraries.PSObject.Properties) {
        if ($library.Value.type -in 'package', 'runtimepack') { ($library.Name -replace '^runtimepack\.' -split '/')[0] }
    }
}

$named = Get-Content (Join-Path $program 'THIRD-PARTY-NOTICES.txt') | ForEach-Object { ($_ -split '\s{2,}')[0] }
$unnamed = $libraries | Sort-Object -Unique | Where-Object { $_ -notin $named }

if ($unnamed) {
    # Nobody should be given what was made without them.
    Remove-Item $output -Recurse -Force
    throw "THIRD-PARTY-NOTICES.txt does not name $($unnamed -join ', '). Say there whose it is, and under which license."
}

# ---- the .zip

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $output "secsgemstudio-v$version-portable.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($program, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)

Remove-Item $program -Recurse -Force
Remove-Item (Join-Path $output '*.iss*')

# Neither is signed, so this is how somebody can tell that a copy is the one that was made here.
$made = Get-ChildItem $output | Sort-Object Name
$made | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" } | Set-Content (Join-Path $output 'SHA256SUMS.txt')
$made | ForEach-Object { Write-Host ('{0,8:N1} MB  {1}' -f ($_.Length / 1MB), $_.FullName) }
