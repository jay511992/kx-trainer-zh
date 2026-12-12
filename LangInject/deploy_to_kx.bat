@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "KX_ROOT=%~1"
if not defined KX_ROOT (
    if exist "%~dp0kx_target.txt" (
        set /p KX_ROOT=<"%~dp0kx_target.txt"
    )
)
if not defined KX_ROOT set "KX_ROOT=%~dp0..\.."

for %%I in ("%KX_ROOT%") do set "KX_ROOT=%%~fI"
set "APP_DIR=%KX_ROOT%\app"
set "DIST=%~dp0dist"

if not exist "%APP_DIR%\KXTrainerV2.exe" (
    echo [deploy] KX app directory not found: %APP_DIR%
    echo [deploy] Pass KX root path as argument, or set kx_target.txt
    exit /b 1
)

if not exist "%DIST%\app\KXTrainerV2.LangStartupHook.dll" (
    echo [deploy] dist package not found. Run build_lang_inject.bat first.
    exit /b 1
)

set "FAILED=0"

for %%F in (
    0Harmony.dll
    KXTrainerV2.LangStartupHook.dll
    ui_translations.kxl
) do (
    if not exist "%DIST%\app\%%F" (
        echo [deploy] Missing dist\app\%%F
        set "FAILED=1"
    ) else (
        copy /Y "%DIST%\app\%%F" "%APP_DIR%\%%F" >nul
        if errorlevel 1 (
            echo [deploy] Failed to copy: %%F
            set "FAILED=1"
        ) else (
            echo [deploy] app\%%F
        )
    )
)

if exist "%DIST%\app\wwwroot" (
    xcopy /E /I /Y "%DIST%\app\wwwroot" "%APP_DIR%\wwwroot" >nul
    if errorlevel 1 (
        echo [deploy] Failed to copy wwwroot
        set "FAILED=1"
    ) else (
        echo [deploy] app\wwwroot\
    )
) else (
    echo [deploy] Missing dist\app\wwwroot
    set "FAILED=1"
)

if exist "%APP_DIR%\ui_translations.json" del /F /Q "%APP_DIR%\ui_translations.json" >nul 2>&1
if exist "%APP_DIR%\KXTrainerV2.LangLauncher.exe" del /F /Q "%APP_DIR%\KXTrainerV2.LangLauncher.exe" >nul 2>&1
if exist "%APP_DIR%\wwwroot\assets\kx-web-boot.js" del /F /Q "%APP_DIR%\wwwroot\assets\kx-web-boot.js" >nul 2>&1

for %%J in ("%APP_DIR%\wwwroot\assets\main-shell-*.kxj") do set "HAS_KXJ=1"
if defined HAS_KXJ (
    del /F /Q "%APP_DIR%\wwwroot\assets\main-shell-*.js" >nul 2>&1
    echo [deploy] removed stale main-shell-*.js
)

if exist "%DIST%\汉化说明.txt" (
    copy /Y "%DIST%\汉化说明.txt" "%KX_ROOT%\汉化说明.txt" >nul
    echo [deploy] 汉化说明.txt
)

if "%FAILED%"=="1" (
    echo [deploy] Deploy failed.
    exit /b 1
)

echo [deploy] Done: %KX_ROOT%
exit /b 0
