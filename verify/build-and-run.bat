@echo off
setlocal
set "ROOT=%~dp0.."
set "WORK=%TEMP%\rr-verify"
set "LOG=%~dp0build.log"
if exist "%WORK%" rmdir /s /q "%WORK%"
mkdir "%WORK%\src"
copy /y "%ROOT%\src\*.cs" "%WORK%\src\" >nul
copy /y "%ROOT%\src\*.xaml" "%WORK%\src\" >nul
copy /y "%ROOT%\src\ReadingRecord.csproj" "%WORK%\src\" >nul
copy /y "%ROOT%\src\NuGet.Config" "%WORK%\src\" >nul
set "NUGET_PACKAGES=%ROOT%\.build\packages"
set "DOTNET_CLI_HOME=%WORK%\home"
set DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
set DOTNET_CLI_TELEMETRY_OPTOUT=1
echo === restore === > "%LOG%"
"%ROOT%\.build\dotnet\dotnet.exe" restore "%WORK%\src\ReadingRecord.csproj" --configfile "%WORK%\src\NuGet.Config" >> "%LOG%" 2>&1
echo === build === >> "%LOG%"
"%ROOT%\.build\dotnet\dotnet.exe" build "%WORK%\src\ReadingRecord.csproj" --no-restore -c Debug -o "%WORK%\out" >> "%LOG%" 2>&1
if errorlevel 1 (
  echo BUILD FAILED >> "%LOG%"
  exit /b 1
)
echo BUILD OK >> "%LOG%"
set "DOTNET_ROOT=%ROOT%\.build\dotnet"
start "" "%WORK%\out\ReadingRecord.exe"
