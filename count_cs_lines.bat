@echo off
setlocal enabledelayedexpansion

set total=0
set files=0

for /r %%f in (*.cs) do (
    set n=0
    for /f %%c in ('find /v /c "" ^< "%%f"') do set n=%%c
    set /a total+=n
    set /a files+=1
    echo !n!	%%f
)

echo.
echo Files: %files%
echo Total lines: %total%
pause
