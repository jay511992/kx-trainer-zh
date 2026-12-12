param(
    [string]$KxRoot,
    [switch]$SkipDeploy
)

$ErrorActionPreference = 'Stop'
$buildRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$verifyOnly = $SkipDeploy.IsPresent
if (-not $verifyOnly -and [string]::IsNullOrWhiteSpace($KxRoot)) {
    $targetFile = Join-Path $buildRoot 'kx_target.txt'
    if (-not (Test-Path -LiteralPath $targetFile)) { throw 'Set kx_target.txt or pass the KX root directory.' }
    $KxRoot = (Get-Content -LiteralPath $targetFile -TotalCount 1 -Encoding UTF8).Trim()
}

$installerDll = Join-Path $buildRoot 'LangInstaller\bin\Release\net8.0-windows\win-x64\KXTrainerV2.LangInstaller.dll'
$installerExe = Join-Path $buildRoot 'dist\KXTrainerV2.LangInstaller.exe'
if (-not (Test-Path -LiteralPath $installerDll) -or -not (Test-Path -LiteralPath $installerExe)) { throw 'Build the installer before deployment.' }

$html = Get-Content -LiteralPath (Join-Path $buildRoot 'wwwroot\main-shell.html') -Raw -Encoding UTF8
$match = [regex]::Match($html, 'src="/assets/(main-shell-[^"]+\.js)"')
if (-not $match.Success) { throw 'The Web shell script reference was not found.' }
$expectedJs = Join-Path $buildRoot ("wwwroot\assets\" + $match.Groups[1].Value)
$probe = Join-Path $buildRoot 'verification\InstallerProbe\InstallerProbe.csproj'
$report = Join-Path $buildRoot 'verification\installer-report.json'
$probeRoot = $null

if ($verifyOnly) {
    $tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\', '/')
    $probeRoot = [System.IO.Path]::GetFullPath((Join-Path $tempRoot ('kx43-installer-probe-' + [guid]::NewGuid().ToString('N'))))
    if (-not $probeRoot.StartsWith($tempRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw 'Invalid installer probe directory.'
    }

    $originalWebBackup = Join-Path (Split-Path -Parent $buildRoot) '原版Web界面-v4.3.1.zip'
    New-Item -ItemType Directory -Path (Join-Path $probeRoot 'app') -Force | Out-Null
    $depsSource = $null
    $targetFile = Join-Path $buildRoot 'kx_target.txt'
    if (Test-Path -LiteralPath $targetFile) {
        $kxTarget = (Get-Content -LiteralPath $targetFile -TotalCount 1).Trim()
        $candidate = Join-Path $kxTarget 'app\KXTrainerV2.deps.json'
        if (Test-Path -LiteralPath $candidate) { $depsSource = $candidate }
    }
    if (-not $depsSource) {
        $depsSource = Join-Path $env:TEMP ('kx43-deps-' + [guid]::NewGuid().ToString('N') + '.json')
        @{ targets = @{ '.NETCoreApp,Version=v8.0/win-x64' = @{ 'KXTrainerV2/4.3.1' = @{} } } } |
            ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $depsSource -Encoding UTF8
    }
    Set-Content -LiteralPath (Join-Path $probeRoot 'app\KXTrainerV2.exe') -Value 'placeholder'
    Copy-Item -LiteralPath $depsSource -Destination (Join-Path $probeRoot 'app\KXTrainerV2.deps.json')
    if (Test-Path -LiteralPath $originalWebBackup) {
        Expand-Archive -LiteralPath $originalWebBackup -DestinationPath $probeRoot
    }
    $KxRoot = $probeRoot
} else {
    $KxRoot = [System.IO.Path]::GetFullPath($KxRoot)
}

try {
    & dotnet run --project $probe -c Release -- $installerDll $KxRoot $expectedJs $report
    if ($LASTEXITCODE -ne 0) { throw 'Installer deployment or JS preparation failed.' }
} finally {
    if ($verifyOnly -and $probeRoot -and (Test-Path -LiteralPath $probeRoot)) {
        $resolvedProbeRoot = (Resolve-Path -LiteralPath $probeRoot).ProviderPath
        $isInTempRoot = $resolvedProbeRoot.StartsWith($tempRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)
        $isReparsePoint = (Get-Item -LiteralPath $probeRoot).Attributes.HasFlag([System.IO.FileAttributes]::ReparsePoint)
        if ($resolvedProbeRoot -ne $probeRoot -or -not $isInTempRoot -or $isReparsePoint) {
            throw 'Refusing to remove a redirected installer probe directory.'
        }
        Remove-Item -LiteralPath $probeRoot -Recurse -Force
    }
}

if (-not $verifyOnly) {
    Copy-Item -LiteralPath $installerExe -Destination (Join-Path $KxRoot 'KXTrainerV2.LangInstaller.exe') -Force
    Write-Host "Deployed and verified: $KxRoot"
}
