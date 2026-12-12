$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path

$cacheDirs = @('_build', '_decompiled', 'release')
foreach ($name in $cacheDirs) {
    $path = Join-Path $Root $name
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Recurse -Force
        Write-Host "[clean] removed $name\"
    }
}

Get-ChildItem -LiteralPath $Root -Directory -Recurse -Force |
    Where-Object { $_.Name -in @('bin', 'obj') } |
    Sort-Object { $_.FullName.Length } -Descending |
    ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Recurse -Force
        Write-Host "[clean] removed $($_.FullName.Substring($Root.Length + 1))\"
    }

$looseArtifacts = @(
    '0Harmony.dll',
    'KXTrainerV2.LangLauncher.exe',
    'KXTrainerV2.LangStartupHook.dll',
    'ui_translations.kxl',
    'LaunchKXTrainerV2_CN.bat'
)
foreach ($name in $looseArtifacts) {
    $path = Join-Path $Root $name
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Force
        Write-Host "[clean] removed $name"
    }
}

Write-Host "[clean] done. Source and dist\ kept; run build_lang_inject.bat to rebuild."
