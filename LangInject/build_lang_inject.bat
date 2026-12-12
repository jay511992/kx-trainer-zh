@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build_lang_inject.ps1" %*
exit /b %errorlevel%
