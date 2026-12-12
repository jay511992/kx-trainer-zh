param([switch]$SkipDeploy)

$ErrorActionPreference = 'Stop'
$env:PYTHONUTF8 = '1'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$buildRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
Set-Location -LiteralPath $buildRoot

function Invoke-BuildCommand {
    param([string]$Executable, [string[]]$TaskArguments)
    & $Executable @TaskArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Build command failed ($LASTEXITCODE): $Executable"
    }
}

$outputDir = [System.IO.Path]::GetFullPath((Join-Path $buildRoot '_build'))
if ($outputDir -ne (Join-Path $buildRoot '_build') -or -not $outputDir.StartsWith($buildRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Invalid build output directory.'
}
if (Test-Path -LiteralPath $outputDir) {
    $resolvedOutput = (Resolve-Path -LiteralPath $outputDir).ProviderPath
    if ($resolvedOutput -ne $outputDir -or (Get-Item -LiteralPath $outputDir).Attributes.HasFlag([System.IO.FileAttributes]::ReparsePoint)) {
        throw 'Refusing to replace a redirected build directory.'
    }
    Remove-Item -LiteralPath $outputDir -Recurse -Force
}
New-Item -ItemType Directory -Path $outputDir | Out-Null

if (-not (Test-Path -LiteralPath (Join-Path $buildRoot 'verification\node_modules\acorn'))) {
    Push-Location -LiteralPath (Join-Path $buildRoot 'verification')
    try { Invoke-BuildCommand 'npm.cmd' @('ci', '--no-audit', '--no-fund', '--ignore-scripts') }
    finally { Pop-Location }
}

Write-Host '[1/7] Preparing v4.3 vendor resources...'
Invoke-BuildCommand 'python' @('vendor_assets.py')
Invoke-BuildCommand 'python' @('lang_paths.py')

Write-Host '[2/7] Localizing the Web UI and checking JavaScript...'
Invoke-BuildCommand 'python' @('complete_web_i18n.py')
$html = Get-Content -LiteralPath (Join-Path $buildRoot 'wwwroot\main-shell.html') -Raw -Encoding UTF8
$scriptMatch = [regex]::Match($html, 'src="/assets/(main-shell-[^"]+\.js)"')
if (-not $scriptMatch.Success) { throw 'The Web shell script reference was not found.' }
Invoke-BuildCommand 'node' @('--check', (Join-Path $buildRoot ("wwwroot\assets\" + $scriptMatch.Groups[1].Value)))

Write-Host '[3/7] Generating package keys...'
Invoke-BuildCommand 'python' @('generate_lang_secrets.py')

Write-Host '[4/7] Encrypting and verifying language resources...'
Invoke-BuildCommand 'dotnet' @('run', '--project', 'LangPackTool\LangPackTool.csproj', '-c', 'Release', '--', (Join-Path $buildRoot 'ui_translations.json'), (Join-Path $outputDir 'ui_translations.kxl'))
Invoke-BuildCommand 'python' @('encrypt_wwwroot_js.py')
Invoke-BuildCommand 'python' @('verify_build.py')

Write-Host '[5/7] Staging the v4.3.1 Web package...'
Invoke-BuildCommand 'python' @('stage_release.py')

Write-Host '[6/7] Publishing the installer...'
Invoke-BuildCommand 'dotnet' @('publish', 'LangInstaller\LangInstaller.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '/p:PublishSingleFile=true', '/p:IncludeNativeLibrariesForSelfExtract=true', '-v', 'q')
$installer = Join-Path $buildRoot 'LangInstaller\bin\Release\net8.0-windows\win-x64\publish\KXTrainerV2.LangInstaller.exe'
Invoke-BuildCommand 'python' @('package_installer.py', '--source', $installer, '--output', (Join-Path $buildRoot 'dist\KXTrainerV2.LangInstaller.exe'), '--bootstrap', (Join-Path $buildRoot 'runtime_bootstrap.ps1'), '--report', (Join-Path $buildRoot 'verification\installer-bootstrap-report.json'))
Copy-Item -LiteralPath (Join-Path $buildRoot 'dist\KXTrainerV2.LangInstaller.exe') -Destination (Join-Path (Split-Path -Parent $buildRoot) 'KXTrainerV2.LangInstaller.exe') -Force

Write-Host '[7/7] Package ready.'
if (-not $SkipDeploy -and (Test-Path -LiteralPath (Join-Path $buildRoot 'kx_target.txt'))) {
    & (Join-Path $buildRoot 'deploy_to_kx.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Verified deployment failed.' }
} else {
    & (Join-Path $buildRoot 'deploy_to_kx.ps1') -SkipDeploy
    if ($LASTEXITCODE -ne 0) { throw 'Installer verification failed.' }
}
Write-Host "Build complete: $(Join-Path $buildRoot 'dist')"
