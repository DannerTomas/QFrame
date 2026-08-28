$ErrorActionPreference = "Stop"
$bin = Join-Path (Split-Path -Parent $PSScriptRoot) "bin"

# All third-party dlls currently shipped in bin
$shipped = Get-ChildItem -LiteralPath $bin -Filter "*.dll" | ForEach-Object { $_.Name }

$frameworkNames = @("mscorlib","System","System.Core","System.Drawing","System.Windows.Forms",
    "System.Xml","System.Xaml","netstandard","WindowsBase","PresentationCore","PresentationFramework",
    "WindowsFormsIntegration","System.Configuration","System.Security","System.Runtime.Serialization",
    "System.Xml.Linq","System.Numerics","System.Data","System.Web","System.ComponentModel.DataAnnotations",
    "System.Management","System.IO.Compression","System.IO.Compression.FileSystem","Microsoft.CSharp",
    "System.Net.Http","System.Core.resources","mscorlib.resources")

function IsFramework([string]$n) { return ($frameworkNames -icontains $n) }

$closure = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$queue = New-Object 'System.Collections.Generic.Queue[string]'
$queue.Enqueue((Join-Path $bin "QFrame.exe"))

while ($queue.Count -gt 0)
{
    $path = $queue.Dequeue()
    if (-not (Test-Path -LiteralPath $path)) { continue }
    $asm = $null
    try { $asm = [System.Reflection.Assembly]::ReflectionOnlyLoadFrom($path) } catch { continue }
    foreach ($ref in $asm.GetReferencedAssemblies())
    {
        $name = $ref.Name
        if ($closure.Contains($name)) { continue }
        if (IsFramework $name) { continue }
        $dll = Join-Path $bin ($name + ".dll")
        if (Test-Path -LiteralPath $dll)
        {
            [void]$closure.Add($name)
            $queue.Enqueue($dll)
        }
    }
}

Write-Output "=== REFERENCED CLOSURE ($($closure.Count)) ==="
$closure | Sort-Object | ForEach-Object { Write-Output ("  KEEP  " + $_) }

Write-Output ""
Write-Output "=== SHIPPED BUT UNREFERENCED ($($shipped.Count) total shipped) ==="
foreach ($s in ($shipped | Sort-Object))
{
    $n = [IO.Path]::GetFileNameWithoutExtension($s)
    if (-not ($closure -icontains $n))
    {
        $size = [math]::Round((Get-Item (Join-Path $bin $s)).Length / 1KB)
        Write-Output ("  DROP  " + $s + "  (" + $size + " KB)")
    }
}
