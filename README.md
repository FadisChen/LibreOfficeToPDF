# LibreOfficeToPDF

ASP.NET Core 9 Razor Pages 範例專案：使用者填寫表單送出後，後端把欄位值套入固定的 `.odt` 樣板，透過 LibreOffice 轉成 PDF，存到伺服器磁碟供下載。核心設計重點是**多使用者同時送出時的併發安全，以及因應高併發場景的非同步處理架構**。表單送出後不等轉檔完成即立即回應，實際合併/轉檔工作交由背景工作佇列處理，使用者於狀態頁輪詢進度、完成後下載。

## 功能

- 單頁表單：姓名 / 身分證字號（格式驗證）/ 申請日期 / 事由
- 固定 `.odt` 樣板 + `${欄位}` 佔位符替換
- 表單送出後立即導向 `/Status/{jobId}` 處理狀態頁（`Channel<T>` 有界工作佇列 + `BackgroundService` 背景消費），前端輪詢進度、完成後顯示下載連結——HTTP 請求不再綁死轉檔耗時，佇列滿載時優雅回應「系統忙碌」而非無限排隊
- 命令列呼叫 LibreOffice 轉檔，`SemaphoreSlim` 限制同時轉檔數 + 每請求獨立暫存目錄與 LibreOffice profile（雙層防護，由背景 worker 呼叫，邏輯不變）
- PDF 存於 `App_Data/GeneratedPdfs`（非 `wwwroot`，避免內含個資的檔案被靜態路由存取），同時串流回瀏覽器下載
- 無資料庫、無登入機制、無列表頁——Job 狀態存於記憶體（`ConcurrentDictionary`），非資料庫，逾時自動清理，刻意保持最小可行規模

## 事前準備

| 項目 | 版本/路徑 |
|---|---|
| .NET SDK | 9.0.x（見 `global.json`） |
| LibreOffice | 需安裝，預設路徑 `C:\Program Files\LibreOffice\program\soffice.exe`（可於 `appsettings.json` 調整） |

## 執行方式

```powershell
dotnet run --launch-profile http
```

啟動後開啟 `http://localhost:5251`。啟動時會 fail-fast 檢查樣板檔與 `soffice.exe` 路徑是否存在，設定錯誤會直接讓應用程式啟動失敗，而不是等第一次送出表單才發現。

## 專案結構

```
Pages/Index.cshtml(.cs)      表單頁面，送出後建立 Job 並 enqueue，導向 /Status/{jobId}
Pages/Status.cshtml(.cs)     處理狀態頁：輪詢 Job 狀態（OnGetPoll）、完成後下載（OnGetDownloadAsync）
Models/                       ApplicationFormInputModel（DataAnnotations 驗證）
Options/                      LibreOfficeOptions / StorageOptions / JobQueueOptions / AppPaths（設定綁定）
Services/
  OdtMergeService.cs           佔位符替換（ZipArchive + regex + XML escape）
  LibreOfficeConverter.cs       轉檔（Process 呼叫 + 併發控制）
  JobModels.cs / IJobStore.cs / JobStore.cs        Job 狀態追蹤（記憶體 ConcurrentDictionary）
  IPdfJobQueue.cs / JobQueue.cs                     非同步工作佇列（有界 Channel<T>）
  JobProcessingWorker.cs                            背景消費佇列，呼叫既有合併/轉檔服務
  JobCleanupWorker.cs                                定期清理逾時的已完成/失敗 Job 記錄
Templates/ApplicationTemplate.odt   固定樣板（內含 ${Name}/${IDNo}/${Date}/${Reason}）
App_Data/GeneratedPdfs/        PDF 永久存放處（執行期建立，.gitignore 排除內容）
App_Data/Temp/                 每請求暫存目錄（執行期建立，.gitignore 排除內容）
```

## appsettings.json 設定鍵

```json
{
  "LibreOffice": {
    "ExecutablePath": "C:\\Program Files\\LibreOffice\\program\\soffice.exe",
    "MaxConcurrentConversions": 2,
    "ConversionTimeoutSeconds": 60
  },
  "Storage": {
    "TemplatePath": "Templates\\ApplicationTemplate.odt",
    "OutputStoragePath": "App_Data\\GeneratedPdfs",
    "TempWorkingPath": "App_Data\\Temp"
  },
  "JobQueue": {
    "ChannelCapacity": 50,
    "JobRetentionHours": 24,
    "CleanupIntervalMinutes": 30
  }
}
```

---

## 如何在其他專案中加上「LibreOffice 轉 PDF」功能

以下是把這套機制搬到別的 ASP.NET Core（.NET Core/.NET 5+）專案時，實際要做的步驟。這不是憑空設計——每一步都是本專案實際踩過、驗證過的路徑。

### 為什麼不用官方 LibreOffice C# UNO SDK

官方 SDK（`cli_ure.dll`、`cli_basetypes.dll` 等，`uno.util.Bootstrap.bootstrap()`）是舊 ASP.NET Framework 專案（如 `CVacc_Backend`）常見的做法，但這個 C# UNO Bridge 依賴 `System.Runtime.Remoting`，而 **.NET Core / .NET 5+ 完全不支援 Remoting**。所以在 .NET Core 專案裡這條路走不通，必須改用命令列呼叫 `soffice --headless --convert-to`。這是目前 .NET Core 生態下的標準作法（另一派是常駐 listener + 自寫 UNO Remote Protocol client，複雜度高很多，除非有大量轉檔吞吐量需求，否則不建議）。

### Step 1 — 確認 LibreOffice 已安裝，記下 `soffice.exe` 路徑

Windows 預設路徑通常是 `C:\Program Files\LibreOffice\program\soffice.exe`。之後所有轉檔都是對這支執行檔下命令列參數，不需要安裝任何 NuGet 套件。

### Step 2 — 製作帶佔位符的樣板文件（`.odt`）

用 LibreOffice Writer 開新文件，把要替換的欄位打成連續字串，例如 `${Name}`、`${IDNo}`，**每個 token 中途不要切換字型/格式**（否則 LibreOffice 存檔時可能把同一個 token 拆成多個 `<text:span>`，之後用字串比對就找不到完整 token 了）。存成 `.odt`。

**驗證方式（在寫任何 C# 程式碼之前先做）：**
1. 複製一份改副檔名為 `.zip` 解壓縮，檢查 `content.xml` 內的 `${...}` 是否為完整連續字串（用 regex `\$\{[A-Za-z]+\}` 搜尋確認無斷裂）。
2. 直接命令列測試轉檔可行性：
   ```
   & "C:\Program Files\LibreOffice\program\soffice.exe" --headless --norestore --convert-to pdf:writer_pdf_Export --outdir "C:\Temp\lo-test" "你的樣板.odt"
   ```
   確認能正常產出 PDF。

若沒有 GUI 環境可用 LibreOffice Writer，也可以先寫一份含佔位符的 `.html`（`<meta charset="utf-8">` + 純文字/段落標籤），用 `soffice --headless --convert-to odt` 把它轉成 `.odt`，一樣能產生結構正確的 ODF 文件（本專案的樣板就是這樣做的）。

### Step 3 — 佔位符替換：用 `ZipArchive`，不要整包重新壓縮

`.odt` 本質是 zip + XML。不要把整包解壓縮再用其他 zip 函式庫重新壓縮（要小心處理 ODF 對 `mimetype` entry 必須是第一個且不壓縮的慣例，容易出錯）。改成：

1. 複製樣板到暫存路徑
2. 用 `ZipFile.Open(path, ZipArchiveMode.Update)` 開啟這個副本
3. 取出 `content.xml` entry，讀出文字內容
4. **用單次 `Regex.Replace(xml, pattern, MatchEvaluator)` 掃描原始字串一次性替換所有佔位符**——不要對同一個字串依序呼叫多次 `string.Replace`。原因：若某欄位的使用者輸入內容本身剛好包含另一個欄位的佔位符字面字串（例如「事由」欄位打了 `${Name}` 這幾個字），依序 `.Replace` 會把這段使用者輸入誤判成佔位符再次替換掉。單次 regex 掃描只看原始字串，不會重新掃描自己已經寫入的替換結果，徹底避免這個問題。
5. 替換前**務必對使用者輸入做 XML escape**（`&` 必須最先處理，否則後面插入的實體會被二次轉義）：
   ```csharp
   value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&apos;");
   ```
6. `entry.Delete()` + `archive.CreateEntry("content.xml", ...)` 寫回，其餘 entries 維持原樣

參考實作：[Services/OdtMergeService.cs](Services/OdtMergeService.cs)

### Step 4 — 轉檔：命令列呼叫 + 併發控制（這是重點）

```
soffice --headless --norestore --convert-to pdf:writer_pdf_Export
        --outdir "<每請求獨立的輸出目錄>"
        -env:UserInstallation=file:///<每請求獨立的 profile 目錄>
        "<合併後的 odt 路徑>"
```

用 `System.Diagnostics.Process`（`ArgumentList`，不要手動組字串再用 `Arguments`，避免特殊字元/空白問題）非同步執行，搭配 timeout（`CancellationTokenSource.CancelAfter` + 逾時後 `Kill(entireProcessTree: true)`）。

**併發安全靠兩層防護，缺一不可：**
1. 全域 `SemaphoreSlim`（singleton 持有）限制同時執行的 `soffice.exe` 行程數（建議預設 2~3，依伺服器規格調整）
2. **每個請求要有自己專屬的 `-env:UserInstallation` profile 目錄**——多個 soffice 行程若共用同一個 profile，會因為 profile lock 卡死或互相干擾。這一步比 semaphore 更底層，兩者疊加才是真正安全。

參考實作：[Services/LibreOfficeConverter.cs](Services/LibreOfficeConverter.cs)

**踩過的坑：`-env:UserInstallation` 的路徑不能太長。** Windows 未開啟長路徑支援時有 260 字元的 MAX_PATH 限制，LibreOffice 會在 profile 目錄底下建立自己的子目錄結構（`user/config` 等），若你把暫存目錄放在很深層的巢狀路徑下（例如某些 CI/IDE 產生的深層暫存路徑），整個轉檔會**靜默失敗**（行程直接以非常規的結束碼結束，沒有任何 stdout/stderr 訊息，很難排查）。保持暫存路徑淺層（例如專案根目錄下的 `App_Data\Temp\{guid}\profile`）就沒有這個問題。

### Step 5 — 設定與 DI 註冊

在 `appsettings.json` 加 LibreOffice 執行檔路徑、最大併發數、逾時秒數等設定鍵，並在 `Program.cs` 啟動時做 fail-fast 檢查（樣板檔、`soffice.exe` 路徑是否存在），設定錯誤直接讓應用程式拒絕啟動，不要等到第一個使用者請求才發現。

轉檔服務（持有 semaphore）要註冊成 **Singleton**，佔位符替換服務可以是 Transient。參考：[Program.cs](Program.cs)

### Step 6 — 串接到 Controller/PageModel

最簡單的基礎版本（流量不大、不需要因應高併發時適用）：驗證輸入 → 建立本次請求專屬的暫存目錄（GUID 命名）→ 呼叫合併服務 → 呼叫轉檔服務 → 複製結果到永久儲存位置 → **讀取 bytes 到記憶體後才在 `finally` 清除暫存目錄**（順序很重要，不能先刪再讀）→ 回傳檔案下載。整段流程都在同一個 HTTP request 內完成，request 會被綁死到轉檔所需的秒數。若真實環境有高併發需求，建議直接採用 Step 8 的非同步工作佇列版本。

若用 ASP.NET Core MVC Controller 或 Razor Pages `PageModel`，注意一個常見陷阱：`Controller`/`PageModel` 基底類別本身有一個叫 `File(...)` 的 helper method（用來回傳檔案下載結果），這會**遮蔽** `System.IO.File` 這個型別！在這些類別內部呼叫 `File.Copy(...)` 或 `File.ReadAllBytesAsync(...)` 編譯器會誤判成呼叫 `File(...)` helper 而報錯（`CS0119`）。解法是明確寫成 `System.IO.File.Copy(...)`。本專案的背景 worker（[Services/JobProcessingWorker.cs](Services/JobProcessingWorker.cs)）內部仍是同樣的合併/轉檔/複製/清理邏輯，只是搬到非同步佇列的消費端執行。

### Step 7 — 驗證

1. **單筆送出**：確認四個欄位正確替換、暫存目錄事後清空、永久儲存區多一筆檔案
2. **併發送出**（用腳本模擬 N 筆近乎同時送出）：確認同時執行的 soffice 行程數不超過設定上限，且每筆請求下載到的內容彼此不互相污染
3. **無效輸入**：確認驗證失敗時完全不會建立暫存目錄、不會啟動任何 soffice 行程（把檢查放在 `ModelState.IsValid` 判斷之後才建立目錄）
4. **特殊字元往返**：輸入含 `<script>&"'` 等字元，確認轉檔不出錯且輸出內容未被破壞、未被二次轉義；也測試使用者輸入本身包含字面佔位符（如 `${Name}`）時不會被誤替換

本專案用 Playwright 對實際跑起來的網頁做了以上四類測試，皆通過（本專案實際採用 Step 8 的非同步佇列版本，流程為送出→導向狀態頁→輪詢→下載，而非本節描述的單一 request 直接下載）。

### Step 8 — 高併發延伸：非同步工作佇列

Step 6 的基礎版本把整段合併/轉檔流程綁在同一個 HTTP request 內：等待中的請求數一旦超過 `MaxConcurrentConversions`，排隊時間沒有上限也沒有 timeout，很容易在 reverse proxy 逾時前就被判定失敗；而且 semaphore 是 process-local，水平擴展多實例時無法跨實例協調總併發數。若真實環境有高併發需求，建議直接改成非同步工作佇列：

1. **送出即回應**：`OnPost` 只做驗證 → 建立 `JobRecord(Queued)` 存進 `ConcurrentDictionary<string, JobRecord>`（[Services/JobStore.cs](Services/JobStore.cs)）→ `TryEnqueue` 寫入有界 `Channel<PdfJobRequest>`（[Services/JobQueue.cs](Services/JobQueue.cs)，容量滿載時非阻塞回傳 `false`，讓使用者立刻看到「系統忙碌」而非無限排隊）→ `RedirectToPage` 到狀態頁。因為沒有任何 I/O 等待，這個 handler 不需要是 `async`。
2. **背景消費**：`JobProcessingWorker`（[Services/JobProcessingWorker.cs](Services/JobProcessingWorker.cs)，`BackgroundService`）開 `MaxConcurrentConversions` 條平行迴圈消費 Channel，逐一呼叫既有的 `MergeAsync`/`ConvertToPdfAsync`——**轉檔核心邏輯完全不動**，只是把 Step 6 的 try/catch/finally 原封不動搬進背景執行，錯誤訊息寫進 `JobRecord` 而非 `ModelState`。`LibreOfficeConverter` 內部的 semaphore 依然保留，作為第二層防護。
3. **狀態頁輪詢**：`Pages/Status.cshtml(.cs)` 顯示目前狀態，JS 每 1.5 秒呼叫 `?handler=Poll` 取得 JSON 狀態，完成後顯示 `?handler=Download` 下載連結；無 JS 環境用 `<meta http-equiv="refresh">` 退化。
4. **記憶體不無限成長**：`JobCleanupWorker`（[Services/JobCleanupWorker.cs](Services/JobCleanupWorker.cs)）定期清除超過保留時限（`JobRetentionHours`）的已完成/失敗 Job 記錄，只清記憶體中的狀態，不動 `App_Data/GeneratedPdfs` 底下的實體 PDF。

這個改法把 HTTP 請求時間從「轉檔所需秒數」降到常數時間，且佇列滿載時能優雅拒絕而非讓所有請求一起變慢；semaphore 仍是必要的第二層防護，兩者搭配才是完整方案。已知取捨：Job 狀態存於記憶體，應用程式重啟會遺失進行中/已完成的 job 記錄（與本專案「無資料庫」哲學一致）；若要跨實例水平擴展，仍需把 Channel 換成外部佇列（如 Azure Storage Queue/RabbitMQ）並讓 PDF 改存共用儲存，這部分不在本次範圍內。
