@echo off
rem CimCity.Desktop.exe is a windowed app, so a shell doesn't wait for it. "start /wait" does,
rem and passes its exit code back: 0 when every check passed.
set "out=%TEMP%\cimcity-selftest-%RANDOM%%RANDOM%.txt"
start "" /wait "%~dp0CimCity.Desktop.exe" --selftest "%out%"
set rc=%errorlevel%
type "%out%"
del "%out%" 2>nul
exit /b %rc%
