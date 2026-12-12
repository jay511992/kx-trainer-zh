@echo off
setlocal EnableExtensions
cd /d "%~dp0"
call "%~dp0build_lang_inject.bat"
exit /b %ERRORLEVEL%
