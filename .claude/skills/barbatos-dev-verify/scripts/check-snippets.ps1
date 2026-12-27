# This Source Code Form is subject to the terms of the MIT License.
# If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
# Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
# All Rights Reserved.

<#
.SYNOPSIS
    Compiles every C# block in the consumer skills and in the repository README against src/.

.DESCRIPTION
    A snippet that no longer compiles is followed as confidently as one that does, so a rename in
    src/ has to fail here rather than in somebody's application.

    A block whose first line begins with "// Program.cs" is a program and becomes a project of its
    own. Any other block is a fragment: it goes into a method of one shared project, where the names
    the skills use without declaring them - equipment, host, connection, services and so on - are
    fields. A fragment that only declares types goes into a namespace of its own. The fields are in
    $context below; a skill that needs another name adds it there.

    Nothing is run. The projects are written to a temporary directory, or to -WorkDirectory.

.EXAMPLE
    pwsh .claude/skills/barbatos-dev-verify/scripts/check-snippets.ps1
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Debug',
    [string] $WorkDirectory
)

$ErrorActionPreference = 'Stop'

$repository = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$work = if ($WorkDirectory) { $WorkDirectory } else { Join-Path ([IO.Path]::GetTempPath()) "secsgem-snippets-$PID" }
New-Item -ItemType Directory -Path $work -Force | Out-Null

$files = @(Get-Item (Join-Path $repository 'README.md'))
$files += Get-ChildItem (Join-Path $repository '.claude/skills') -Directory -Filter 'barbatos-secsgem-*' |
    ForEach-Object { Get-Item (Join-Path $_.FullName 'SKILL.md') }

$usings = @'
#pragma warning disable
using System.Threading.Channels;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Mapping;
using Barbatos.SecsGem.MaterialFlow;
using Barbatos.SecsGem.ProcessJobs;
using Barbatos.SecsGem.Serialization;
using Barbatos.SecsGem.Serialization.Sml;
using Barbatos.SecsGem.Substrates;

'@

# What the fragments use and do not declare.
$context = @'
#pragma warning disable
using Barbatos.SecsGem;
using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.MaterialFlow;
using Barbatos.SecsGem.ProcessJobs;

public abstract class SnippetContext
{
    protected static GemEquipment equipment = null!;
    protected static GemHost host = null!;
    protected static HsmsConnection connection = null!;
    protected static HostApplicationBuilder builder = null!;
    protected static IServiceCollection services = null!;
    protected static IConfiguration configuration = null!;
    protected static IServiceProvider provider = null!;
    protected static ILogger logger = null!;
    protected static CarrierManager carriers = null!;
    protected static ProcessJobManager processJobs = null!;
    protected static ControlJobProcessBridge lotJobs = null!;
    protected static IReadOnlyList<CarrierSlotState> slotMap = [];
    protected static SecsMessage message = null!;
    protected static CancellationToken cancellationToken;
    protected static string lotId = "LOT-1";
}
'@

$references = Get-ChildItem (Join-Path $repository 'src') -Directory |
    ForEach-Object { Join-Path $_.FullName "$($_.Name).csproj" } |
    Where-Object { (Test-Path $_) -and $_ -notlike '*SourceGenerators*' } |
    ForEach-Object { "    <ProjectReference Include=`"$_`" />" }

function New-Project([string] $name, [string] $outputType) {
    $directory = Join-Path $work $name
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    Get-ChildItem $directory -Filter '*.cs' | Remove-Item
    @"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>$outputType</OutputType>
    <RootNamespace>Snippets</RootNamespace>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <LangVersion>14.0</LangVersion>
  </PropertyGroup>
  <ItemGroup>
$($references -join "`n")
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $directory "$name.csproj")
    return $directory
}

$projects = @('Fragments')
$fragments = New-Project 'Fragments' 'Library'
$context | Set-Content (Join-Path $fragments 'SnippetContext.cs')
$count = 0

foreach ($file in $files) {
    $text = (Get-Content $file.FullName -Raw) -replace "`r", ''
    $source = if ($file.Name -eq 'README.md') { 'Readme' } else { $file.Directory.Name -replace 'barbatos-secsgem-', '' }

    foreach ($block in [regex]::Matches($text, '(?ms)^```csharp\n(.*?)^```')) {
        $count++
        $line = ($text.Substring(0, $block.Index) -split "`n").Count
        $name = "$($source)_line$line"
        $code = $block.Groups[1].Value
        $relative = [IO.Path]::GetRelativePath($repository, $file.FullName) -replace '\\', '/'
        $marker = "#line $($line + 1) `"$relative`"`n"

        if ($code.StartsWith('// Program.cs')) {
            $projects += "Program_$name"
            $directory = New-Project "Program_$name" 'Exe'
            $marker + $code | Set-Content (Join-Path $directory 'Program.cs')
        }
        elseif ($code -match '(?m)^(public|internal) (sealed |static |abstract )*(record|class|enum|interface)') {
            # Types: visible to the fragments after them, as they are to a reader.
            $usings + $marker + $code | Set-Content (Join-Path $fragments "$name.cs")
        }
        else {
            "$usings`npublic sealed class $name : SnippetContext`n{`n    private static async Task Run()`n    {`n$marker$code`n#line default`n    }`n}" |
                Set-Content (Join-Path $fragments "$name.cs")
        }
    }
}

if ($count -eq 0) { throw 'No C# block was found, which means that this script looked in the wrong place.' }

# One solution, so that src/ is built once.
$solution = "<Solution>`n" + (($projects | ForEach-Object { "  <Project Path=`"$_/$_.csproj`" />" }) -join "`n") + "`n</Solution>"
Set-Content (Join-Path $work 'Snippets.slnx') $solution

& dotnet build (Join-Path $work 'Snippets.slnx') -c $Configuration -v q -nologo
if ($LASTEXITCODE -ne 0) { throw "A snippet does not compile. The errors above name the document and the line." }

Write-Host "$count snippet(s) in $($files.Count) document(s) compile"
if (-not $WorkDirectory) { Remove-Item $work -Recurse -Force }
