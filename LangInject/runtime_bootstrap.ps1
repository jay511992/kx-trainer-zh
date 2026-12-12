param([switch]$CheckRuntimeOnly)

$ErrorActionPreference = 'Stop'
$runtimeDownloadUrl = 'https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe'
Add-Type -AssemblyName System.Windows.Forms

function Test-DesktopRuntime8 {
    $programRoots = @($env:ProgramFiles, ${env:ProgramFiles(x86)}) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    $dotnetCandidates = $programRoots |
        ForEach-Object { Join-Path $_ 'dotnet\dotnet.exe' } |
        Where-Object { Test-Path -LiteralPath $_ }

    foreach ($dotnet in $dotnetCandidates) {
        $runtimes = & $dotnet --list-runtimes 2>$null
        if ($LASTEXITCODE -eq 0 -and $runtimes -match '(?m)^Microsoft\.WindowsDesktop\.App\s+8\.\d+\.\d+\s+\[') {
            return $true
        }
    }

    return $false
}

function Show-BootstrapError {
    param([string]$Message)

    Add-Type -AssemblyName System.Windows.Forms
    [System.Windows.Forms.MessageBox]::Show(
        $Message,
        'KX Trainer 汉化安装器',
        [System.Windows.Forms.MessageBoxButtons]::OK,
        [System.Windows.Forms.MessageBoxIcon]::Error
    ) | Out-Null
}

try {
    $installerPath = Join-Path $PSScriptRoot 'KXTrainerV2.LangInstaller.exe'
    if ($env:KX_LANG_BOOTSTRAP_SELF_TEST -eq '1') {
        $hasPayload = (Test-Path -LiteralPath $installerPath) -and (Test-Path -LiteralPath $PSCommandPath)
        $selfTestReport = [ordered]@{
            result = if ($hasPayload) { 'passed' } else { 'failed' }
            installerPresent = Test-Path -LiteralPath $installerPath
            bootstrapPresent = Test-Path -LiteralPath $PSCommandPath
            runtimeDetected = Test-DesktopRuntime8
        }
        $selfTestReport | ConvertTo-Json -Compress | Set-Content -LiteralPath $env:KX_LANG_BOOTSTRAP_SELF_TEST_REPORT -Encoding UTF8
        exit $(if ($hasPayload) { 0 } else { 1 })
    }

    if (-not (Test-Path -LiteralPath $installerPath)) {
        throw '安装包文件不完整，请重新下载汉化安装器。'
    }

    if ($CheckRuntimeOnly) {
        if (-not (Test-DesktopRuntime8)) {
            throw '未检测到 .NET 8 Windows Desktop Runtime。'
        }
        Write-Output '.NET 8 Windows Desktop Runtime is installed.'
        exit 0
    }

    if (-not (Test-DesktopRuntime8)) {
        $choice = [System.Windows.Forms.MessageBox]::Show(
            '需要安装微软 .NET 8 Windows Desktop Runtime 才能运行汉化安装器。现在将从微软官网下载并安装。',
            '安装运行环境',
            [System.Windows.Forms.MessageBoxButtons]::OKCancel,
            [System.Windows.Forms.MessageBoxIcon]::Information
        )
        if ($choice -ne [System.Windows.Forms.DialogResult]::OK) {
            exit 1
        }

        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $runtimeInstaller = Join-Path ([System.IO.Path]::GetTempPath()) ('windowsdesktop-runtime-8-' + [guid]::NewGuid().ToString('N') + '.exe')
        try {
            $ProgressPreference = 'SilentlyContinue'
            Invoke-WebRequest -Uri $runtimeDownloadUrl -OutFile $runtimeInstaller -UseBasicParsing
            $signature = Get-AuthenticodeSignature -LiteralPath $runtimeInstaller
            if ($signature.Status -ne [System.Management.Automation.SignatureStatus]::Valid -or
                $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation') {
                throw '微软运行时安装文件的数字签名无效，已停止安装。'
            }

            $isAdministrator = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
                [Security.Principal.WindowsBuiltInRole]::Administrator
            )
            if ($isAdministrator) {
                $process = Start-Process -FilePath $runtimeInstaller -ArgumentList '/install /quiet /norestart' -Wait -PassThru
            }
            else {
                $process = Start-Process -FilePath $runtimeInstaller -ArgumentList '/install /quiet /norestart' -Verb RunAs -Wait -PassThru
            }

            if ($process.ExitCode -notin 0, 3010) {
                throw "微软运行时安装失败，退出代码：$($process.ExitCode)"
            }
        }
        finally {
            if (Test-Path -LiteralPath $runtimeInstaller) {
                Remove-Item -LiteralPath $runtimeInstaller -Force
            }
        }

        if (-not (Test-DesktopRuntime8)) {
            throw '运行时安装程序已结束，但仍未检测到 .NET 8 Desktop Runtime。请重新启动电脑后再运行汉化安装器。'
        }
    }

    $process = Start-Process -FilePath $installerPath -WorkingDirectory $PSScriptRoot -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        exit $process.ExitCode
    }
}
catch {
    Show-BootstrapError $_.Exception.Message
    exit 1
}
