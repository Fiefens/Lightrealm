@echo off
set "term=%~1"
if not defined term set /p "term=Text to search for: "
if not defined term exit /b
findstr /s /n /i /l /c:"%term%" "%~dp0*.cs"
if errorlevel 1 echo No matches found.
pause