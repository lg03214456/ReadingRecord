@echo off
setlocal
set "ROOT=%~dp0.."
set "WORK=%TEMP%\rr-verify2"
set "LOG=%~dp0verify.log"
set "SHOTS=%~dp0shots"
if exist "%WORK%" rmdir /s /q "%WORK%"
if exist "%SHOTS%" rmdir /s /q "%SHOTS%"
mkdir "%WORK%\src" "%WORK%\Verify"
copy /y "%ROOT%\src\*.cs" "%WORK%\src\" >nul
copy /y "%ROOT%\src\*.xaml" "%WORK%\src\" >nul
copy /y "%ROOT%\src\ReadingRecord.csproj" "%WORK%\src\" >nul
copy /y "%ROOT%\src\NuGet.Config" "%WORK%\src\" >nul
copy /y "%~dp0Verify\*.*" "%WORK%\Verify\" >nul
set "NUGET_PACKAGES=%ROOT%\.build\packages"
set "DOTNET_CLI_HOME=%WORK%\home"
set DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
set DOTNET_CLI_TELEMETRY_OPTOUT=1
set DOTNET_NOLOGO=1
echo === restore === > "%LOG%"
"%ROOT%\.build\dotnet\dotnet.exe" restore "%WORK%\Verify\Verify.csproj" --configfile "%WORK%\src\NuGet.Config" >> "%LOG%" 2>&1
echo === build === >> "%LOG%"
"%ROOT%\.build\dotnet\dotnet.exe" build "%WORK%\Verify\Verify.csproj" --no-restore -c Debug -o "%WORK%\out" >> "%LOG%" 2>&1
if errorlevel 1 (
  echo BUILD FAILED >> "%LOG%"
  exit /b 1
)
echo === run === >> "%LOG%"
"%ROOT%\.build\dotnet\dotnet.exe" "%WORK%\out\Verify.dll" "%SHOTS%" >> "%LOG%" 2>&1
echo DONE >> "%LOG%"
