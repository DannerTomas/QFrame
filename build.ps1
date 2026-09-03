param(
    [switch]$Tests,
    [switch]$Run,
    [string]$Screenshot = ""
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$srcDir = Join-Path $root "src\QFrame"
$testDir = Join-Path $root "tests\QFrame.Tests"
$binDir = Join-Path $root "bin"
if (-not (Test-Path $binDir)) { New-Item -ItemType Directory -Path $binDir | Out-Null }

$fwDir = [System.Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()
$fwDir = $fwDir.TrimEnd('\')
$wpfDir = Join-Path $fwDir "WPF"
$csc = Join-Path $fwDir "csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

# Third-party libraries restored via NuGet (see packages/ folder).
$pkgDir = Join-Path $root "packages"
$rankTfm = @{ 'net472' = 6; 'net462' = 5; 'netstandard2.0' = 4; 'netstandard2.1' = 3;
              'net461' = 2; 'net6.0' = 1; 'net7.0' = 0 }
function PkgAll($pkgVer)
{
    $dir = Get-ChildItem -LiteralPath $pkgDir -Directory | Where-Object { $_.Name -ieq $pkgVer } | Select-Object -First 1
    if ($dir -eq $null) { throw "missing package: $pkgVer" }
    $base = $dir.FullName
    $lib = Join-Path $base "lib"
    if (-not (Test-Path $lib)) { return @() }
    $cands = Get-ChildItem $lib -Recurse -Filter "*.dll" -ErrorAction SilentlyContinue
    $byName = @{}
    foreach ($c in $cands)
    {
        $d = $c.DirectoryName.ToLower()
        $r = -1
        foreach ($k in $rankTfm.Keys) { if ($d.Contains($k)) { $r = [Math]::Max($r, $rankTfm[$k]) } }
        $nm = $c.Name
        if (-not $byName.ContainsKey($nm) -or $r -gt $byName[$nm].Rank)
        {
            $byName[$nm] = @{ Path = $c.FullName; Rank = $r }
        }
    }
    return ($byName.Values | ForEach-Object { $_.Path })
}

$pkgList = @(
    "AvalonEdit.6.3.1.120",
    "Microsoft.CodeAnalysis.CSharp.4.8.0",
    "Microsoft.CodeAnalysis.Common.4.8.0",
    "Microsoft.CodeAnalysis.Workspaces.Common.4.8.0",
    "Microsoft.CodeAnalysis.CSharp.Workspaces.4.8.0",
    "Humanizer.Core.2.14.1",
    "System.Collections.Immutable.7.0.0",
    "System.Reflection.Metadata.7.0.0",
    "System.Memory.4.5.5",
    "System.Buffers.4.5.1",
    "System.Numerics.Vectors.4.5.0",
    "System.Runtime.CompilerServices.Unsafe.6.0.0",
    "System.Composition.7.0.0",
    "System.Composition.AttributedModel.7.0.0",
    "System.Composition.Hosting.7.0.0",
    "System.Composition.Runtime.7.0.0",
    "System.Composition.TypedParts.7.0.0",
    "System.Threading.Channels.7.0.0",
    "System.Threading.Tasks.Extensions.4.5.4",
    "Microsoft.Bcl.AsyncInterfaces.7.0.0"
)

$pkgMap = @{}
foreach ($entry in $pkgList) {
    if ($entry -match '^(.+?)(\d+\..*)$') {
        $pkgMap[$entry] = @{ Id = $Matches[1].TrimEnd('.'); Ver = $Matches[2] }
    } else {
        $dot = $entry.IndexOf('.')
        $pkgMap[$entry] = @{ Id = $entry.Substring(0, $dot); Ver = $entry.Substring($dot + 1) }
    }
}

$needRestore = @()
foreach ($entry in $pkgList) {
    $dir = Get-ChildItem -LiteralPath $pkgDir -Directory -ErrorAction SilentlyContinue |
           Where-Object { $_.Name -ieq $entry } | Select-Object -First 1
    if ($null -eq $dir) { $needRestore += $entry }
}
if ($needRestore.Count -gt 0) {
    Write-Host "Restoring $($needRestore.Count) missing NuGet package(s)..."
    $nuget = Join-Path $root "tools\nuget.exe"
    if (-not (Test-Path $nuget)) { throw "nuget.exe not found at $nuget" }
    $savedEAP = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $ProgressPreference = "SilentlyContinue"
    $cfgPath = Join-Path $root "packages.config"
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('<?xml version="1.0" encoding="utf-8"?>')
    [void]$sb.AppendLine('<packages>')
    foreach ($entry in $pkgList) {
        [void]$sb.AppendLine("  <package id=`"$($pkgMap[$entry].Id)`" version=`"$($pkgMap[$entry].Ver)`" targetFramework=`"net472`" />")
    }
    [void]$sb.AppendLine('</packages>')
    [System.IO.File]::WriteAllText($cfgPath, $sb.ToString(), (New-Object System.Text.UTF8Encoding $false))
    Write-Host "  packages.config created: $(Test-Path $cfgPath)"
    $nugetOut = & $nuget restore $cfgPath -PackagesDirectory $pkgDir 2>&1
    if ($LASTEXITCODE -ne 0) {
        $ErrorActionPreference = $savedEAP
        throw "NuGet restore failed (exit $($LASTEXITCODE))`n$($nugetOut -join "`n")"
    }
    Remove-Item $cfgPath -Force -ErrorAction SilentlyContinue
    $ErrorActionPreference = $savedEAP
    Write-Host "Packages restored."
}
$thirdParty = $pkgList | ForEach-Object { PkgAll $_ } | Sort-Object -Unique

$frameworkRefs = @(
    "mscorlib.dll", "System.dll", "System.Core.dll", "System.Drawing.dll",
    "System.Windows.Forms.dll", "System.Xml.dll", "System.Xaml.dll", "netstandard.dll"
) | ForEach-Object { "/reference:" + (Join-Path $fwDir $_) }

$wpfRefs = @(
    "PresentationCore.dll", "PresentationFramework.dll", "WindowsBase.dll", "WindowsFormsIntegration.dll"
) | ForEach-Object { "/reference:" + (Join-Path $wpfDir $_) }

$tpRefs = $thirdParty | ForEach-Object { "/reference:" + $_ }

$refs = $frameworkRefs + $wpfRefs + $tpRefs

function CopyDeps
{
    foreach ($dll in $thirdParty)
    {
        Copy-Item -LiteralPath $dll -Destination $binDir -Force
    }
}

# Copy Roslyn's Chinese satellite assemblies into bin\zh-Hans so that compiler
# diagnostics are localized (Visual Studio does the same: error text is produced
# already-localized by the compiler/analyzer, the error list just shows it).
function CopySatellites
{
    $satDir = Join-Path $binDir "zh-Hans"
    if (-not (Test-Path $satDir)) { New-Item -ItemType Directory -Path $satDir | Out-Null }
    foreach ($pkgVer in $pkgList)
    {
        if ($pkgVer -notlike "Microsoft.CodeAnalysis*") { continue }
        $dir = Get-ChildItem -LiteralPath $pkgDir -Directory | Where-Object { $_.Name -ieq $pkgVer } | Select-Object -First 1
        if ($dir -eq $null) { continue }
        $lib = Join-Path $dir.FullName "lib"
        if (-not (Test-Path $lib)) { continue }
        # Pick the same TFM CopyDeps selected for the main assembly.
        $best = $null; $bestRank = -1
        foreach ($tfmDir in (Get-ChildItem $lib -Directory -ErrorAction SilentlyContinue))
        {
            $r = -1
            foreach ($k in $rankTfm.Keys) { if ($tfmDir.Name -ieq $k) { $r = $rankTfm[$k] } }
            if ($r -gt $bestRank) { $bestRank = $r; $best = $tfmDir }
        }
        if ($best -eq $null) { continue }
        $zh = Join-Path $best.FullName "zh-Hans"
        if (-not (Test-Path $zh)) { continue }
        foreach ($res in (Get-ChildItem $zh -Filter "*.resources.dll" -ErrorAction SilentlyContinue))
        {
            Copy-Item -LiteralPath $res.FullName -Destination $satDir -Force
        }
    }
}

function MakeConfig($exeName)
{
    # Generate binding redirects for every shipped third-party assembly so the
    # .NET Framework loader accepts the exact versions Roslyn was built against.
    $sb = New-Object System.Text.StringBuilder
    $sb.AppendLine('<configuration>') | Out-Null
    $sb.AppendLine('  <runtime>') | Out-Null
    $sb.AppendLine('    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">') | Out-Null
    foreach ($dll in $thirdParty)
    {
        $asm = [System.Reflection.AssemblyName]::GetAssemblyName($dll)
        $name = $asm.Name
        $ver = $asm.Version.ToString()
        $token = ($asm.GetPublicKeyToken() | ForEach-Object { $_.ToString("x2") }) -join ""
        if ($token -eq "") { $token = "null" }
        $sb.AppendLine("      <dependentAssembly>") | Out-Null
        $sb.AppendLine("        <assemblyIdentity name=`"$name`" publicKeyToken=`"$token`" culture=`"neutral`" />") | Out-Null
        $sb.AppendLine("        <bindingRedirect oldVersion=`"0.0.0.0-$ver`" newVersion=`"$ver`" />") | Out-Null
        $sb.AppendLine("      </dependentAssembly>") | Out-Null
    }
    $sb.AppendLine('    </assemblyBinding>') | Out-Null
    $sb.AppendLine('  </runtime>') | Out-Null
    $sb.AppendLine('</configuration>') | Out-Null
    $cfg = Join-Path $binDir ($exeName + ".config")
    [System.IO.File]::WriteAllText($cfg, $sb.ToString(), [System.Text.Encoding]::UTF8)
}

$srcFiles = Get-ChildItem -Path $srcDir -Recurse -Filter "*.cs" | Sort-Object FullName

if (-not $Tests) {
    $out = Join-Path $binDir "QFrame.exe"
    $files = $srcFiles | ForEach-Object { $_.FullName }
    $icon = Join-Path $srcDir "res\QFrame.ico"
    $iconArg = if (Test-Path $icon) { @("/win32icon:$icon") } else { @() }
    $args = @("/nologo", "/codepage:65001", "/target:winexe", "/optimize+", "/out:$out") + $iconArg + $refs + $files
    Write-Host "Building $out"
    & $csc @args
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    CopyDeps
    CopySatellites
    MakeConfig "QFrame.exe"
    Write-Host "OK: $out"
    return
}

$out = Join-Path $binDir "QFrame.Tests.exe"
$manifest = Join-Path $srcDir "app.manifest"
$files = ($srcFiles | Where-Object { $_.Name -ne "Program.cs" } | ForEach-Object { $_.FullName })
$files += (Get-ChildItem -Path $testDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName })
$args = @("/nologo", "/codepage:65001", "/target:exe", "/optimize+", "/out:$out", "/win32manifest:$manifest") + $refs + $files
Write-Host "Building $out"
    & $csc @args
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    CopyDeps
    CopySatellites
    MakeConfig "QFrame.Tests.exe"
    Write-Host "OK: $out"

if ($Run) {
    if ($Screenshot.Length -gt 0) {
        $target = if ([IO.Path]::IsPathRooted($Screenshot)) { $Screenshot } else { Join-Path $binDir $Screenshot }
        & $out --screenshot $target
    } else {
        & $out
    }
    exit $LASTEXITCODE
}
