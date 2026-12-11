<#
    Build JgswPieceLabels.dll with the .NET Framework C# compiler.

    .\build.ps1
    .\build.ps1 -GameDir "D:\Steam\steamapps\common\Jgsw" -Out "dist\JgswPieceLabels.dll"
#>
param(
    [string]$GameDir,
    [string]$Out
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Out) { $Out = Join-Path $root 'dist\JgswPieceLabels.dll' }

# --- locate the game -------------------------------------------------------
if (-not $GameDir) {
    $guess = @(
        'C:\Program Files (x86)\Steam\steamapps\common\Jgsw',
        'C:\Program Files\Steam\steamapps\common\Jgsw',
        'D:\Steam\steamapps\common\Jgsw',
        'D:\SteamLibrary\steamapps\common\Jgsw',
        'E:\SteamLibrary\steamapps\common\Jgsw'
    ) | Where-Object { Test-Path (Join-Path $_ 'Jgsw_Data\Managed') } | Select-Object -First 1
    if (-not $guess) { throw 'Jgsw not found; pass -GameDir <game folder>.' }
    $GameDir = $guess
}

$managed = Join-Path $GameDir 'Jgsw_Data\Managed'
$core    = Join-Path $GameDir 'BepInEx\core'
foreach ($p in @($managed, (Join-Path $core 'BepInEx.dll'), (Join-Path $core '0Harmony.dll'))) {
    if (-not (Test-Path $p)) { throw "missing: $p  (install BepInEx 5.4.23.3 x64 into the game folder first)" }
}

# --- locate csc ------------------------------------------------------------
$csc = @(
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
    'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw 'csc.exe not found (needs .NET Framework 4.x).' }

# --- references ------------------------------------------------------------
# Only the game assemblies; mscorlib/System*.dll from Managed\ would collide (CS1703).
$refs = @()
$refs += Get-ChildItem $managed -Filter *.dll |
         Where-Object { $_.Name -match '^(Assembly-CSharp|UnityEngine)' } |
         ForEach-Object { "/r:`"$($_.FullName)`"" }
$refs += "/r:`"$(Join-Path $core 'BepInEx.dll')`""
$refs += "/r:`"$(Join-Path $core '0Harmony.dll')`""

$src = Join-Path $root 'src\PieceLabels.cs'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Out) | Out-Null

$cscArgs = @('/target:library', '/nologo', "/out:`"$Out`"") + $refs + @("`"$src`"")
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

$dll = Get-Item $Out
"built: $($dll.FullName)  ($($dll.Length) bytes)"
"install: copy it to $GameDir\BepInEx\plugins\"
