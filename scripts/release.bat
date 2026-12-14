@echo off
chcp 65001 >nul
setlocal
set "ROOT=%~dp0.."
set "WORK=%TEMP%\rr-release"
set "LOG=%~dp0release.log"
set "REL=%ROOT%\release"
echo 閱讀筆記 發布中，請稍候（約 1–2 分鐘）...
echo === %DATE% %TIME% === > "%LOG%"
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
set DOTNET_NOLOGO=1
set "DOTNET=%ROOT%\.build\dotnet\dotnet.exe"
echo === restore === >> "%LOG%"
"%DOTNET%" restore "%WORK%\src\ReadingRecord.csproj" --configfile "%WORK%\src\NuGet.Config" -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true >> "%LOG%" 2>&1
if errorlevel 1 goto fail
echo === publish === >> "%LOG%"
"%DOTNET%" publish "%WORK%\src\ReadingRecord.csproj" --no-restore -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o "%WORK%\publish" >> "%LOG%" 2>&1
if errorlevel 1 goto fail
if not exist "%WORK%\publish\ReadingRecord.exe" goto fail

rem 保留舊版 zip 以便還原（不動 ReadingRecord.xlsx 與 backups）
for /f %%t in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmm"') do set "STAMP=%%t"
if exist "%REL%\ReadingRecord-Windows-x64.zip" (
  copy /y "%REL%\ReadingRecord-Windows-x64.zip" "%REL%\ReadingRecord-Windows-x64-backup-%STAMP%.zip" >nul
  powershell -NoProfile -Command "Expand-Archive -LiteralPath '%REL%\ReadingRecord-Windows-x64.zip' -DestinationPath '%WORK%\oldzip' -Force" >> "%LOG%" 2>&1
)

echo === replace exe === >> "%LOG%"
copy /y "%WORK%\publish\ReadingRecord.exe" "%REL%\ReadingRecord.exe" >> "%LOG%" 2>&1
if errorlevel 1 (
  echo EXE LOCKED >> "%LOG%"
  echo.
  echo 無法替換 release\ReadingRecord.exe：閱讀筆記可能還開著。
  echo 請在「設定」頁按「完全結束程式」後，再執行一次這個檔案。
  pause
  exit /b 1
)

echo === zip === >> "%LOG%"
mkdir "%WORK%\zip\licenses"
if exist "%WORK%\oldzip\licenses" xcopy /y /q "%WORK%\oldzip\licenses\*" "%WORK%\zip\licenses\" >nul
xcopy /y /q "%REL%\licenses\*" "%WORK%\zip\licenses\" >nul
copy /y "%WORK%\publish\ReadingRecord.exe" "%WORK%\zip\" >nul
powershell -NoProfile -Command "Compress-Archive -Path '%WORK%\zip\*' -DestinationPath '%WORK%\ReadingRecord-Windows-x64.zip' -Force" >> "%LOG%" 2>&1
if errorlevel 1 goto fail
copy /y "%WORK%\ReadingRecord-Windows-x64.zip" "%REL%\ReadingRecord-Windows-x64.zip" >nul
echo RELEASE OK >> "%LOG%"
echo.
echo 發布完成：release\ReadingRecord.exe 已更新，資料檔沒有變動。
pause
exit /b 0

:fail
echo RELEASE FAILED >> "%LOG%"
echo.
echo 發布失敗，release 資料夾沒有變動。請把 scripts\release.log 交給 Claude 或 Codex 查看。
pause
exit /b 1
