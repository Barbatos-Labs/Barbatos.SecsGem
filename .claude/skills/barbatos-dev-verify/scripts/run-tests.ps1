# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

<#
.SYNOPSIS
    Builds and runs the test projects, a few at a time, and fails when one of them said nothing.

.DESCRIPTION
    A test host that dies prints no summary, and "dotnet test" on many projects lets that go by. This
    counts the summary lines: each project has to have one that says "Passed!".

.PARAMETER Filter
    Which projects, as a wildcard on the name without "Barbatos.SecsGem.". Several are separated by commas.

.PARAMETER Frameworks
    Which target frameworks. Everything on net10.0 and the touched projects on all three is the usual pair.

.PARAMETER Parallel
    How many projects run at one time.

.EXAMPLE
    pwsh .claude/skills/barbatos-dev-verify/scripts/run-tests.ps1

.EXAMPLE
    pwsh .claude/skills/barbatos-dev-verify/scripts/run-tests.ps1 -Filter "Gem.*,Hsms.*" -Frameworks net8.0,net9.0,net10.0
#>
[CmdletBinding()]
param(
    [string[]] $Filter = @('*'),
    [string[]] $Frameworks = @('net10.0'),
    [string] $Configuration = 'Debug',
    [ValidateRange(1, 32)] [int] $Parallel = 2
)

$ErrorActionPreference = 'Stop'

# A shell other than PowerShell hands over "a,b" as one text.
$Filter = $Filter -split ',' | ForEach-Object Trim
$Frameworks = $Frameworks -split ',' | ForEach-Object Trim

$repository = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$projects = @(Get-ChildItem (Join-Path $repository 'tests') -Directory -Filter 'Barbatos.SecsGem.*' |
    Where-Object { $name = $_.Name -replace '^Barbatos\.SecsGem\.', ''; $Filter | Where-Object { $name -like $_ } })

if ($projects.Count -eq 0) { throw "No test project matches '$($Filter -join "', '")'." }

# One build of one solution: a build for each project would go through src/ again each time, and two
# builds at one time write the same file in src/*/obj.
$solution = Join-Path ([IO.Path]::GetTempPath()) "secsgem-tests-$PID.slnx"
$entries = $projects | ForEach-Object { "  <Project Path=`"$($_.FullName)/$($_.Name).csproj`" />" }
Set-Content $solution "<Solution>`n$($entries -join "`n")`n</Solution>"
try {
    & dotnet build $solution -c $Configuration -v q -nologo
    if ($LASTEXITCODE -ne 0) { throw 'The tests do not build.' }
}
finally { Remove-Item $solution }

$runs = foreach ($project in $projects) {
    foreach ($framework in $Frameworks) { [pscustomobject]@{ Path = $project.FullName; Name = $project.Name; Framework = $framework } }
}

$results = $runs | ForEach-Object -ThrottleLimit $Parallel -Parallel {
    $output = & dotnet test $_.Path -c $using:Configuration -f $_.Framework --no-build -nologo 2>&1 | Out-String
    $summary = [regex]::Match($output, '(?m)^(Passed!|Failed!).*$').Value.Trim()
    $passed = [regex]::Match($summary, 'Passed:\s+(\d+)').Groups[1].Value
    [pscustomobject]@{
        Name = $_.Name; Framework = $_.Framework; Output = $output
        Summary = $summary ? $summary : 'NO SUMMARY LINE: the test host ended before it could say anything'
        IsGood = $summary.StartsWith('Passed!') -and $LASTEXITCODE -eq 0
        Tests = $passed ? [int] $passed : 0
    }
}

$bad = @($results | Where-Object { -not $_.IsGood })
$results | Sort-Object Name, Framework | ForEach-Object { Write-Host "$($_.Framework)  $($_.Name -replace '^Barbatos\.SecsGem\.', '')  $($_.Summary)" }
foreach ($run in $bad) { Write-Host "`n--- $($run.Name) $($run.Framework)`n$($run.Output)" }

Write-Host "`n$(@($results).Count - $bad.Count) of $(@($results).Count) runs passed, $(($results | Measure-Object Tests -Sum).Sum) tests"
if ($bad.Count -gt 0 -or @($results).Count -ne @($runs).Count) { exit 1 }
