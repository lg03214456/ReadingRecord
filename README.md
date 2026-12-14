# 閱讀筆記 ReadingRecord

Windows 上可離線使用的個人閱讀紀錄工具。先在書庫加入書籍，再記錄閱讀日期、頁碼、開始及結束時間、心得。時間軸和週／月統計會按實際讀到午夜前後的時間，分攤跨日紀錄的分鐘和頁數。

## 使用

- 在可寫入的資料夾執行 `ReadingRecord.exe`。第一次啟動會在同一個資料夾建立 `ReadingRecord.xlsx`。更新程式時，可以繼續使用原有檔案。
- 閱讀任務預設每日 10 分鐘、每週 3 個閱讀日。點「調整目標」可自訂，提醒也會依新目標判斷。「閱讀成就」顯示連續天數、里程碑、閱讀點數及分類徽章。
- 選好書後點書籍選單旁的「開始續讀」，會帶入這本書的上次頁碼和目前時間；沒選書時接續最近讀的那本，已讀完的書不能續讀。時間欄右側的時鐘圖示可選時間（Enter 確定、Esc 取消）。讀完點「結束閱讀」，確認時長、跨日分攤與結束頁後儲存，也可以按 Ctrl+S 儲存。最近紀錄支援以書名或心得搜尋，再用日期範圍和分類篩選。
- 在書庫選一本書，點「查看閱讀歷程」可瀏覽該書的紀錄和心得，以及符合篩選條件的閱讀次數與已記錄時長。
- 編輯閱讀紀錄時會自動保留本機草稿，重新開啟時表單上方會顯示草稿的書名與頁碼，可選還原或捨棄。Excel 每次成功更新時會保留上一版備份。底部會顯示最近一次 Excel 讀取或儲存結果；存檔失敗時會說明原因（例如 Excel 正開著），表單內容會保留，重新存檔成功後錯誤提示會自動收起。
- 左側「設定」頁可勾選「每日提醒」並選提醒時間（使用 Windows 本機時區），程式在開啟或最小化且今日任務未完成時會提醒。同一頁可設定啟用提醒時關閉視窗改為最小化、測試彈出提醒，以及「完全結束程式」。點「小書籤」可回到閱讀紀錄。

## 從原始碼建置

開發環境需要 Windows 和 .NET 10 SDK。在專案根目錄執行：

```powershell
dotnet restore src/ReadingRecord.csproj --configfile src/NuGet.Config
dotnet run --project src/ReadingRecord.csproj --no-restore
```

發佈含 .NET 執行環境的 Windows x64 單檔程式：

```powershell
dotnet restore src/ReadingRecord.csproj --configfile src/NuGet.Config -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true
dotnet publish src/ReadingRecord.csproj --no-restore -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o release
```

Windows 上也可以直接雙擊 `scripts/release.bat` 發佈：它使用 `.build/dotnet`，只替換 `release/ReadingRecord.exe` 和 `release/ReadingRecord-Windows-x64.zip`（舊 zip 另存為 `-backup-日期時間.zip`，不會覆蓋之前的備份），不會動到 `release/ReadingRecord.xlsx` 和 `backups/`。結果記錄在 `scripts/release.log`。

## 驗收

雙擊 `verify/run-verify.bat`：在暫存資料夾建置並用全新測試資料自動操作，截圖存到 `verify/shots/`，檢查結果在 `verify/shots/results.txt`。不會使用真正的閱讀紀錄。需求與驗收流程記錄在 `UX待辦.md`。

`src/` 是 WPF 桌面程式，`preview/` 是早期互動預覽。Excel、備份、草稿、提醒與閱讀目標設定及發佈檔案都留在本機。

## 推送到 GitHub

推送前先在 PowerShell 執行 `./scripts/Test-PushSafety.ps1`。它會檢查工作目錄、暫存區和目前分支的提交歷史，找出可能被推送的個人資料檔或常見憑證格式。發現問題時只列出檔案位置。

在 GitHub 建立空白儲存庫後，替換下列範例中的帳號，再執行：

```powershell
git remote add origin https://github.com/YOUR-ACCOUNT/ReadingRecord.git
git push -u origin main
```

## 依賴

- [WPF UI](https://github.com/lepoco/wpfui)
- [ClosedXML](https://github.com/ClosedXML/ClosedXML)

另行散布執行檔時，請隨附相對應版本的第三方授權與通知。
