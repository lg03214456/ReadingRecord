# 閱讀筆記 ReadingRecord

Windows 上可離線使用的個人閱讀紀錄工具。先在書庫加入書籍，再記錄閱讀日期、頁碼、開始及結束時間、心得。時間軸和週／月統計會按實際讀到午夜前後的時間，分攤跨日紀錄的分鐘和頁數。

## 使用

- 在可寫入的資料夾執行 `ReadingRecord.exe`。第一次啟動會在同一個資料夾建立 `ReadingRecord.xlsx`。更新程式時，可以繼續使用原有檔案。
- 閱讀任務包含每日 10 分鐘和每週 3 個閱讀日。「閱讀成就」顯示連續天數、里程碑、閱讀點數及分類徽章。
- 點「開始續讀」可帶入上次頁碼和目前時間。正常關閉時會保存未送出的閱讀草稿，Excel 每次成功更新時會保留上一版備份。
- 在右下角點時間可選每日提醒時間，勾選「每日提醒」啟用。時間使用 Windows 本機時區。程式在開啟或最小化且今日任務未完成時會提醒。點桌面助手「小書籤」可回到閱讀紀錄。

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

`src/` 是 WPF 桌面程式，`preview/` 是早期互動預覽。Excel、備份、草稿、提醒設定及發佈檔案都留在本機。

## 推送到 GitHub

在 GitHub 建立空白儲存庫後，替換下列範例中的帳號，再執行：

```powershell
git remote add origin https://github.com/YOUR-ACCOUNT/ReadingRecord.git
git push -u origin main
```

## 依賴

- [WPF UI](https://github.com/lepoco/wpfui)
- [ClosedXML](https://github.com/ClosedXML/ClosedXML)

另行散布執行檔時，請隨附相對應版本的第三方授權與通知。
