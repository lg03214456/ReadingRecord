using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;
using Button = Wpf.Ui.Controls.Button;
using Appearance = Wpf.Ui.Controls.ControlAppearance;

namespace ReadingRecord;

public partial class MainWindow : FluentWindow
{
    private readonly string dataPath = Path.Combine(AppContext.BaseDirectory, "ReadingRecord.xlsx");
    private static readonly string DraftPath = Path.Combine(AppContext.BaseDirectory, "ReadingRecord.draft.json");
    private readonly WorkbookStore store;
    private readonly LocalJsonFile<ReadingDraft> drafts = new(DraftPath);
    private readonly LocalJsonFile<ReminderSettings> reminderFile = new(Path.Combine(AppContext.BaseDirectory, "ReadingRecord.reminder.json"));
    private readonly LocalJsonFile<ReadingGoals> goalsFile = new(Path.Combine(AppContext.BaseDirectory, "ReadingRecord.goals.json"));
    private readonly DispatcherTimer reminderTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer draftTimer = new() { Interval = TimeSpan.FromMilliseconds(750) };
    private ReadingDraft? pendingDraft;
    private ReadingCompanion? companion;
    private ReminderSettings reminder = ReminderSettings.Default;
    private ReadingGoals goals = ReadingGoals.Default;
    private bool quitRequested;
    private string? logHistoryBookId;
    private Library data = new([], []);
    private IReadOnlyList<ReadingDay> readingDays = [];
    private ReadingAchievements? achievements;
    private IReadOnlyList<CategoryBadgeRow> categoryBadges = [];
    private Book? continueBook;
    private string? bookEdit;
    private string? logEdit;
    private bool liveReading;
    private string suggestedStart = "";
    private string chartMode = "month";
    private DateTime chartAnchor = DateTime.Today;
    private bool ready;
    private bool refreshing;
    private bool dataAvailable;
    private Button? timePickerAnchor;
    private bool statsWeekly;
    private bool statsDaily;
    private bool statsPageUnits;
    private ReadingStatistics? statistics;
    private int statsSelectedDay;
    private Ellipse? statsMarker;
    private const double ChartLeft = 48;
    private const double ChartRight = 22;
    private const double ChartTop = 23;
    private const double ChartBottom = 29;

    public MainWindow()
    {
        InitializeComponent();
        Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(
            Color.FromRgb(33, 98, 73), Wpf.Ui.Appearance.ApplicationTheme.Light, false, false);
        store = new WorkbookStore(dataPath);
        StorageName.Text = "ReadingRecord.xlsx";
        StorageName.ToolTip = dataPath;
        LogDate.SelectedDate = DateTime.Today;
        ChartDate.SelectedDate = chartAnchor;
        TimeHours.ItemsSource = TimeChoices(24);
        TimeMinutes.ItemsSource = TimeChoices(60);
        reminderTimer.Tick += (_, _) => CheckReminder(DateTime.Now);
        draftTimer.Tick += (_, _) => AutoSaveDraft();
        ready = true;
        LoadData();
        FindSavedDraft();
        RestoreReadingGoals();
        RestoreReminder();
    }

    private void LoadData()
    {
        try
        {
            data = store.Load();
            if (!File.Exists(dataPath)) store.Save(data);
            dataAvailable = true;
            RefreshViews();
            WorkbookStatus.Text = $"{DateTime.Now:HH:mm} 已讀取 Excel";
            ShowPage(data.Books.Count == 0 ? "books" : "chart");
        }
        catch (Exception exception)
        {
            SetStatus("無法開啟 Excel。 " + exception.Message, true);
            WorkbookStatus.Text = $"{DateTime.Now:HH:mm} Excel 讀取失敗";
            ShowPage("books");
        }
        SaveBookButton.IsEnabled = dataAvailable;
        SaveLogButton.IsEnabled = dataAvailable;
    }

    private void ShowPage(string page)
    {
        PageScroller.VerticalScrollBarVisibility = page is "books" or "logs" ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        PageScroller.ScrollToTop();
        BooksPage.Visibility = ShowWhen(page == "books");
        LogsPage.Visibility = ShowWhen(page == "logs");
        ChartPage.Visibility = ShowWhen(page == "chart");
        StatsPage.Visibility = ShowWhen(page == "stats");
        AchievementsPage.Visibility = ShowWhen(page == "achievements");
        SettingsPage.Visibility = ShowWhen(page == "settings");
        BooksNav.Appearance = page == "books" ? Appearance.Primary : Appearance.Secondary;
        LogsNav.Appearance = page == "logs" ? Appearance.Primary : Appearance.Secondary;
        ChartNav.Appearance = page == "chart" ? Appearance.Primary : Appearance.Secondary;
        StatsNav.Appearance = page == "stats" ? Appearance.Primary : Appearance.Secondary;
        AchievementsNav.Appearance = page == "achievements" ? Appearance.Primary : Appearance.Secondary;
        SettingsNav.Appearance = page == "settings" ? Appearance.Primary : Appearance.Secondary;
        PageTitle.Text = page switch
        {
            "books" => "書庫", "logs" => "閱讀紀錄", "stats" => "閱讀統計", "achievements" => "閱讀成就",
            "settings" => "設定", _ => "閱讀時間軸"
        };
        if (page == "stats") RenderStatistics();
        if (page == "achievements") RenderAchievements();
        if (page == "logs") RenderQuests();
    }

    private void SwitchPage(object sender, RoutedEventArgs e) => ShowPage((string)((Button)sender).Tag);

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (ready && !refreshing) RefreshLists();
    }

    private void LogFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ready && !refreshing) RefreshLists();
    }

    private void OpenBookHistory(object sender, RoutedEventArgs e)
    {
        if (BookList.SelectedItem is not Book selected)
        {
            SetStatus("請先選擇一本書，再查看閱讀歷程。", true);
            return;
        }
        logHistoryBookId = selected.Id;
        ResetLogFilters();
        ShowPage("logs");
        LogList.SelectedIndex = LogList.Items.Count > 0 ? 0 : -1;
        SetStatus($"已開啟《{selected.Title}》的閱讀歷程。");
    }

    private void ClearBookHistory(object sender, RoutedEventArgs e)
    {
        logHistoryBookId = null;
        RefreshLists();
    }

    private void ClearLogFilters(object sender, RoutedEventArgs e) => ResetLogFilters();

    private void ResetLogFilters()
    {
        refreshing = true;
        LogSearch.Clear();
        LogFromFilter.SelectedDate = null;
        LogThroughFilter.SelectedDate = null;
        LogCategoryFilter.SelectedIndex = 0;
        refreshing = false;
        RefreshLists();
    }

    private void RefreshLists()
    {
        static bool Matches(string text, string query) =>
            text.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase);
        var books = data.Books.ToDictionary(item => item.Id);
        BookList.ItemsSource = data.Books.Where(book =>
            Matches(book.Title, BookSearch.Text) || Matches(book.Author, BookSearch.Text)).ToList();
        var from = LogFromFilter.SelectedDate;
        var through = LogThroughFilter.SelectedDate;
        var category = (LogCategoryFilter.SelectedItem as LogCategoryOption)?.Key;
        var scopedBook = logHistoryBookId is { } id ? books.GetValueOrDefault(id) : null;
        LogListHeading.Text = scopedBook is null ? "最近紀錄" : "書籍閱讀歷程";
        BookHistoryScope.Visibility = ShowWhen(scopedBook is not null);
        BookHistoryLabel.Text = scopedBook?.Choice ?? "";
        var selectedLogId = (LogList.SelectedItem as LogRow)?.Item.Id;
        var matches = data.Readings.Where(item => (scopedBook is null || item.BookId == scopedBook.Id) &&
                (!from.HasValue || item.Date >= from.Value) &&
                (!through.HasValue || item.Date <= through.Value) &&
                (category is null || StringComparer.CurrentCultureIgnoreCase.Equals(category, books[item.BookId].Category.Trim())))
            .OrderByDescending(item => item.Date)
            .ThenByDescending(item => item.Started)
            .Select(item => new LogRow(item, books[item.BookId].Title))
            .Where(row => Matches(row.Title, LogSearch.Text) || Matches(row.Item.Notes, LogSearch.Text)).ToList();
        LogList.ItemsSource = matches;
        LogList.SelectedItem = matches.FirstOrDefault(row => row.Item.Id == selectedLogId);
        var count = $"符合 {matches.Count:N0} 筆";
        if (scopedBook is not null && matches.Count > 0)
        {
            var timed = matches.Where(row => row.Minutes.HasValue).ToList();
            count += timed.Count == 0 ? " · 未填閱讀時間" :
                $" · 已記錄 {timed.Sum(row => (long)row.Minutes!.Value):N0} 分鐘";
        }
        LogMatchCount.Text = from > through ? "迄日不能早於起日。" : count;
    }

    private void ShowSelectedNotes(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        var selected = LogList.SelectedItem as LogRow;
        LogNotePanel.Visibility = ShowWhen(selected is not null);
        LogNotePreview.Text = selected is null ? "" : string.IsNullOrWhiteSpace(selected.Item.Notes) ? "這筆沒有填寫心得。" : selected.Item.Notes;
    }

    private void RefreshViews(string? selectBook = null)
    {
        var selected = selectBook ?? (BookChoice.SelectedItem as Book)?.Id;
        refreshing = true;
        BookChoice.ItemsSource = data.Books.ToList();
        BookChoice.SelectedItem = data.Books.SingleOrDefault(item => item.Id == selected);
        var filter = (LogCategoryFilter.SelectedItem as LogCategoryOption)?.Key;
        var categories = new[] { new LogCategoryOption(null, "全部分類") }.Concat(data.Books.Select(book => book.Category.Trim())
            .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(value => value, StringComparer.CurrentCulture)
            .Select(category => new LogCategoryOption(category, category.Length == 0 ? "未分類" : category))).ToList();
        LogCategoryFilter.ItemsSource = categories;
        LogCategoryFilter.SelectedItem = categories.FirstOrDefault(option => StringComparer.CurrentCultureIgnoreCase.Equals(option.Key, filter)) ?? categories[0];
        refreshing = false;
        readingDays = data.Readings.SelectMany(ReadingDay.Split).ToList();
        RefreshLists();
        RenderProgress();
        RenderQuests();
        RenderChart();
        RenderStatistics();
        RenderAchievements();
        UpdateLogDetails();
    }

    private void SaveBook(object sender, RoutedEventArgs e)
    {
        try
        {
            var title = BookTitle.Text.Trim();
            if (title.Length == 0) throw new FormatException("請輸入書名。");
            var book = new Book(bookEdit ?? NewId(), title, BookAuthor.Text.Trim(), BookCategory.Text.Trim(),
                PageNumber(BookPages.Text, "總頁數"), BookIsbn.Text.Trim());
            if (!Commit(data with { Books = Updated(data.Books, item => item.Id == book.Id, book) })) return;
            ResetBook();
            RefreshViews();
            SetStatus($"已儲存《{book.Title}》");
        }
        catch (FormatException exception) { SetStatus(exception.Message, true); }
    }

    private void EditBook(object sender, RoutedEventArgs e)
    {
        if (BookList.SelectedItem is not Book book) return;
        bookEdit = book.Id;
        BookHeading.Text = "編輯書籍";
        CancelBook.Visibility = Visibility.Visible;
        BookTitle.Text = book.Title;
        BookAuthor.Text = book.Author;
        BookCategory.Text = book.Category;
        BookPages.Text = book.TotalPages?.ToString() ?? "";
        BookIsbn.Text = book.Isbn;
        BookTitle.Focus();
    }

    private void CancelBookEdit(object sender, RoutedEventArgs e) => ResetBook();

    private void ResetBook()
    {
        bookEdit = null;
        BookHeading.Text = "新增書籍";
        CancelBook.Visibility = Visibility.Collapsed;
        BookTitle.Clear();
        BookAuthor.Clear();
        BookCategory.Clear();
        BookPages.Clear();
        BookIsbn.Clear();
    }

    private void SaveLog(object sender, RoutedEventArgs e)
    {
        try { StoreReading(ReadLog(LastPage.Text)); }
        catch (FormatException exception) { SetStatus(exception.Message, true); }
    }

    private Reading ReadLog(string endPageText)
    {
        if (pendingDraft is not null) throw new FormatException("請先還原或捨棄上次的草稿。");
        if (BookChoice.SelectedItem is not Book book) throw new FormatException("請從書庫選一本書。");
        if (LogDate.SelectedDate is not { } date) throw new FormatException("請選擇閱讀日期。");
        var startPage = PageNumber(FirstPage.Text, "起始頁");
        var endPage = PageNumber(endPageText, "結束頁");
        if (startPage > endPage) throw new FormatException("結束頁不能小於起始頁。");
        if (book.TotalPages is int total && (startPage > total || endPage > total))
            throw new FormatException($"頁碼不能超過全書的 {total} 頁。");
        var started = TimeValue(Started.Text, "開始時間");
        var finished = TimeValue(Finished.Text, "結束時間");
        if (started.HasValue != finished.HasValue)
            throw new FormatException("請填完開始與結束時間，或將兩欄都留空。");
        return new Reading(logEdit ?? NewId(), book.Id, date.Date, startPage, endPage,
            started, finished, MinutesBetween(started, finished), Notes.Text.Trim());
    }

    private void StoreReading(Reading item)
    {
        var today = DateTime.Today;
        var previousQuests = ReadingQuests.Calculate(readingDays, today, goals);
        var previousBadges = categoryBadges.Where(badge => badge.Earned).Select(badge => badge.Name).ToHashSet();
        var previousRewards = ReadingAchievements.Calculate(readingDays, today).Rewards
            .Where(reward => reward.EarnedDate.HasValue).Select(reward => reward.Milestone).ToHashSet();
        if (!Commit(data with { Readings = Updated(data.Readings, log => log.Id == item.Id, item) })) return;
        ResetLog(item.BookId);
        var draftCleared = SaveDraft(null);
        RefreshViews(item.BookId);
        SuggestStart(true);
        var unlocked = achievements!.Rewards.Where(reward =>
            reward.EarnedDate.HasValue && !previousRewards.Contains(reward.Milestone)).ToList();
        var currentQuests = ReadingQuests.Calculate(readingDays, today, goals);
        var title = data.Books.Single(book => book.Id == item.BookId).Title;
        var feedback = new List<string> { $"已儲存《{title}》的閱讀紀錄" };
        if (!previousQuests.DailyComplete && currentQuests.DailyComplete) feedback.Add("今日任務完成");
        if (!previousQuests.WeeklyComplete && currentQuests.WeeklyComplete) feedback.Add("本週任務完成");
        if (unlocked.Count > 0)
            feedback.Add($"解鎖 {string.Join("、", unlocked.Select(reward => reward.Milestone.Label))} 里程碑，獲得 {unlocked.Sum(reward => reward.Milestone.Points)} 點");
        var badges = categoryBadges.Where(badge => badge.Earned && !previousBadges.Contains(badge.Name)).Select(badge => badge.Name).ToList();
        if (badges.Count > 0) feedback.Add($"解鎖徽章：{string.Join("、", badges)}");
        if (!draftCleared) feedback.Add("舊草稿無法清除");
        SetStatus(string.Join(" · ", feedback));
    }

    private void EditLog(object sender, RoutedEventArgs e)
    {
        if (pendingDraft is not null)
        {
            SetStatus("請先還原或捨棄上次的草稿。", true);
            return;
        }
        if (LogList.SelectedItem is not LogRow row) return;
        var item = row.Item;
        refreshing = true;
        liveReading = false;
        logEdit = item.Id;
        LogHeading.Text = "編輯閱讀紀錄";
        CancelLog.Content = "取消編輯";
        CancelLog.Visibility = Visibility.Visible;
        BookChoice.SelectedItem = data.Books.Single(book => book.Id == item.BookId);
        LogDate.SelectedDate = item.Date;
        FirstPage.Text = item.StartPage?.ToString() ?? "";
        LastPage.Text = item.EndPage?.ToString() ?? "";
        Started.Text = ClockText(item.Started);
        Finished.Text = ClockText(item.Finished);
        Notes.Text = item.Notes;
        refreshing = false;
        UpdateLogDetails();
        QueueDraftSave();
        BookChoice.Focus();
    }

    private void CancelLogEdit(object sender, RoutedEventArgs e)
    {
        ResetLog((BookChoice.SelectedItem as Book)?.Id);
        if (!SaveDraft(null)) SetStatus("無法清除本機草稿。", true);
    }

    private void ResetLog(string? bookId)
    {
        refreshing = true;
        liveReading = false;
        logEdit = null;
        suggestedStart = "";
        LogHeading.Text = "新增閱讀紀錄";
        CancelLog.Visibility = Visibility.Collapsed;
        BookChoice.SelectedItem = data.Books.SingleOrDefault(book => book.Id == bookId);
        LogDate.SelectedDate = DateTime.Today;
        FirstPage.Clear();
        LastPage.Clear();
        Started.Clear();
        Finished.Clear();
        Notes.Clear();
        refreshing = false;
        SuggestStart(true);
    }

    private void BookChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        SuggestStart(true);
        QueueDraftSave();
    }

    private void LogDateChanged(object sender, SelectionChangedEventArgs e)
    {
        SuggestStart(false);
        QueueDraftSave();
    }

    private void LogFieldsChanged(object sender, TextChangedEventArgs e)
    {
        UpdateLogDetails();
        QueueDraftSave();
    }

    private int? ResumePage(Book? book, DateTime throughDate)
    {
        if (book is null) return null;
        return data.Readings.Where(item => item.BookId == book.Id && item.Date <= throughDate && item.EndPage.HasValue)
            .Reverse().OrderByDescending(item => item.Date).FirstOrDefault()?.EndPage;
    }

    private static bool IsResumeComplete(Book? book, int? page) =>
        book?.TotalPages is int total && page >= total;

    private void SuggestStart(bool replace)
    {
        if (!ready || refreshing) return;
        if (logEdit is null)
        {
            var book = BookChoice.SelectedItem as Book;
            var page = ResumePage(book, LogDate.SelectedDate ?? DateTime.Today);
            var next = IsResumeComplete(book, page) ? "" : page?.ToString() ?? "";
            var replaceValue = replace || FirstPage.Text == suggestedStart;
            suggestedStart = next;
            if (replaceValue) FirstPage.Text = next;
        }
        UpdateLogDetails();
    }

    private void UpdateLogDetails()
    {
        if (!ready || refreshing) return;
        var book = BookChoice.SelectedItem as Book;
        var resumePage = ResumePage(book, LogDate.SelectedDate ?? DateTime.Today);
        var completed = IsResumeComplete(book, resumePage);
        if (book is not null)
        {
            var pageDetail = completed ? $"這本已讀完（第 {resumePage} 頁）" :
                book.TotalPages is int total ? $"全書 {total} 頁" : "";
            var description = string.Join(" · ", new[] { book.Author, pageDetail }
                .Where(item => item.Length > 0));
            BookDetail.Text = description;
        }
        else BookDetail.Text = data.Books.Count == 0 ? "請先到書庫新增一本書。" : "從書庫選擇一本書";
        var notes = new List<string>();
        if (logEdit is null && !completed && resumePage is int page) notes.Add($"上次停在第 {page} 頁");
        int? first = int.TryParse(FirstPage.Text, out var startPage) ? startPage : null;
        int? last = int.TryParse(LastPage.Text, out var endPage) ? endPage : null;
        var pages = ReadingDay.PagesInRange(first, last);
        if (pages > 0) notes.Add($"頁碼範圍共 {pages:N0} 頁");
        ResumeInfo.Text = string.Join(" · ", notes);
        ResumeInfo.Visibility = ShowWhen(notes.Count > 0);
        var start = TryClock(Started.Text);
        var end = TryClock(Finished.Text);
        var hasBook = book is not null;
        StartReadingButton.IsEnabled = hasBook && !liveReading;
        FinishReadingButton.IsEnabled = hasBook && start.HasValue;
        UpdateContinueButton(book ?? continueBook);
        PickStart.IsEnabled = PickFinish.IsEnabled = !liveReading;
        Started.IsReadOnly = Finished.IsReadOnly = liveReading;
        var minutes = MinutesBetween(start, end);
        var date = LogDate.SelectedDate;
        var overnight = ReadingDay.IsOvernight(start, end);
        DurationInfo.Text = minutes is int elapsed ? $"閱讀時長　{elapsed} 分鐘{(overnight ? "（結束為隔日）" : "")}" : "閱讀時長　—";
        LogSpan.Text = date is not { } day ? "" : end.HasValue && start.HasValue
            ? $"開始 {FullDate(day)} {ClockText(start)}\n結束 {FullDate(ReadingDay.EndDate(day, start, end))} {ClockText(end)}"
            : $"開始 {FullDate(day)}{(start.HasValue ? " " + ClockText(start) : "")}";
        SplitInfo.Visibility = ShowWhen(overnight && date.HasValue);
        if (overnight && date is { } startDay)
        {
            var draft = new Reading("", "", startDay, first, last, start, end, minutes, "");
            SplitInfo.Text = string.Join("　·　", ReadingDay.Split(draft).Select(segment =>
                $"{segment.Date:M/d} {segment.Minutes} 分鐘{(pages > 0 ? $"、{PageText(segment.Pages)} 頁" : "")}"));
        }
    }

    private ReadingDraft? CaptureDraft()
    {
        var bookId = (BookChoice.SelectedItem as Book)?.Id;
        if (logEdit is null && LastPage.Text.Length == 0 && Notes.Text.Length == 0 &&
            Started.Text.Length == 0 && Finished.Text.Length == 0 &&
            (FirstPage.Text.Length == 0 || FirstPage.Text == suggestedStart) &&
            LogDate.SelectedDate == DateTime.Today) return null;
        var draft = new ReadingDraft(bookId, logEdit, LogDate.SelectedDate,
            FirstPage.Text, LastPage.Text, Started.Text, Finished.Text, Notes.Text);
        var saved = logEdit is null ? null : data.Readings.FirstOrDefault(item => item.Id == logEdit);
        return saved is not null && draft == new ReadingDraft(saved.BookId, saved.Id, saved.Date,
            saved.StartPage?.ToString() ?? "", saved.EndPage?.ToString() ?? "",
            ClockText(saved.Started), ClockText(saved.Finished), saved.Notes) ? null : draft;
    }

    private void QueueDraftSave()
    {
        if (!ready || refreshing || !dataAvailable || pendingDraft is not null) return;
        draftTimer.Stop();
        draftTimer.Start();
    }

    private void AutoSaveDraft()
    {
        draftTimer.Stop();
        if (!dataAvailable || pendingDraft is not null) return;
        if (!SaveDraft(CaptureDraft())) SetStatus("無法自動保留草稿。請確認資料夾可寫入。", true);
    }

    private bool SaveDraft(ReadingDraft? draft)
    {
        draftTimer.Stop();
        try
        {
            drafts.Save(draft);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void FindSavedDraft()
    {
        if (!dataAvailable) return;
        try
        {
            if (drafts.Load() is not { } draft) return;
            var book = data.Books.FirstOrDefault(item => item.Id == draft.BookId);
            var first = int.TryParse(draft.FirstPage, out var startPage) && startPage > 0 ? (int?)startPage : null;
            var last = int.TryParse(draft.LastPage, out var endPage) && endPage > 0 ? (int?)endPage : null;
            var pages = first.HasValue && last.HasValue && first != last ? $"第 {first}–{last} 頁" :
                (first ?? last) is int page ? $"第 {page} 頁" : "";
            DraftSummary.Text = $"上次有未儲存的草稿：{(book is null ? "書籍未選或已不存在" : $"《{book.Title}》")}{pages}（{File.GetLastWriteTime(DraftPath):M/d HH:mm}）";
            pendingDraft = draft;
            DraftBanner.Visibility = Visibility.Visible;
            LogEditor.IsEnabled = false;
            ShowPage("logs");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            SetStatus("無法讀取本機草稿。", true);
        }
    }

    private void AcceptDraft(object sender, RoutedEventArgs e)
    {
        if (pendingDraft is not { } draft) return;
        refreshing = true;
        logEdit = data.Readings.Any(item => item.Id == draft.LogId) ? draft.LogId : null;
        LogHeading.Text = logEdit is null ? "新增閱讀紀錄" : "編輯閱讀紀錄";
        CancelLog.Content = logEdit is null ? "捨棄草稿" : "取消編輯";
        CancelLog.Visibility = Visibility.Visible;
        BookChoice.SelectedItem = data.Books.FirstOrDefault(book => book.Id == draft.BookId);
        LogDate.SelectedDate = draft.Date;
        FirstPage.Text = draft.FirstPage;
        LastPage.Text = draft.LastPage;
        Started.Text = draft.Started;
        Finished.Text = draft.Finished;
        Notes.Text = draft.Notes;
        refreshing = false;
        CloseDraftBanner();
        ShowPage("logs");
        UpdateLogDetails();
        SetStatus("已恢復上次未儲存的閱讀草稿。");
    }

    private void DiscardDraft(object sender, RoutedEventArgs e)
    {
        if (!SaveDraft(null))
        {
            SetStatus("無法清除本機草稿。請確認資料夾可寫入。", true);
            return;
        }
        CloseDraftBanner();
        SetStatus("已捨棄上次的草稿。");
    }

    private void CloseDraftBanner()
    {
        pendingDraft = null;
        DraftBanner.Visibility = Visibility.Collapsed;
        LogEditor.IsEnabled = true;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        if (dataAvailable && pendingDraft is null && !SaveDraft(CaptureDraft()))
        {
            e.Cancel = true;
            SetStatus("草稿無法存到目前的資料夾。請先保留視窗，或檢查資料夾寫入權限。", true);
            return;
        }
        if (!quitRequested && reminder is { Enabled: true, MinimizeOnClose: true })
        {
            e.Cancel = true;
            WindowState = WindowState.Minimized;
            SetStatus($"已最小化。小書籤會在每日 {ReminderTimeText()} 提醒。");
            return;
        }
        reminderTimer.Stop();
        companion?.Close();
    }

    private void ReminderChanged(object sender, RoutedEventArgs e)
    {
        if (!ready || reminder.Enabled == (ReminderEnabled.IsChecked == true)) return;
        reminder = reminder with { Enabled = ReminderEnabled.IsChecked == true };
        if (SaveReminder()) SetStatus(reminder.Enabled ? $"每日 {ReminderTimeText()} 提醒已開啟。可將程式最小化。" : "每日閱讀提醒已關閉。");
        UpdateReminderTimer();
    }

    private string ReminderTimeText() => ClockText(TimeSpan.FromMinutes(reminder.MinutesAfterMidnight));

    private void RestoreReminder()
    {
        try
        {
            if (reminderFile.Load() is { MinutesAfterMidnight: >= 0 and < 1440 } saved) reminder = saved;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            SetStatus("提醒設定無法讀取，已使用預設時間 20:00。", true);
        }
        ReminderEnabled.IsChecked = reminder.Enabled;
        KeepReminderOpen.IsChecked = reminder.MinimizeOnClose;
        PickReminder.Content = ReminderTimeText();
        UpdateReminderTimer();
    }

    private bool SaveReminder(bool userInitiated = true)
    {
        try
        {
            reminderFile.Save(reminder);
            if (userInitiated) ErrorBanner.Visibility = Visibility.Collapsed;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SetStatus("提醒設定無法儲存，本次開啟期間仍會生效。", true);
            return false;
        }
    }

    private void UpdateReminderTimer()
    {
        if (!reminder.Enabled)
        {
            reminderTimer.Stop();
            return;
        }
        reminderTimer.Start();
        CheckReminder(DateTime.Now);
    }

    private void CheckReminder(DateTime now)
    {
        if (!reminder.Enabled || now.TimeOfDay.TotalMinutes < reminder.MinutesAfterMidnight ||
            reminder.LastShown == now.Date || ReadingQuests.Calculate(readingDays, now.Date, goals).DailyComplete) return;
        reminder = reminder with { LastShown = now.Date };
        SaveReminder(userInitiated: false);
        OpenCompanion();
    }

    private void ShowCompanion(object sender, RoutedEventArgs e) => OpenCompanion("這是測試提醒，點一下就能回到閱讀紀錄。");

    private void MinimizePreferenceChanged(object sender, RoutedEventArgs e)
    {
        if (!ready || reminder.MinimizeOnClose == (KeepReminderOpen.IsChecked == true)) return;
        reminder = reminder with { MinimizeOnClose = KeepReminderOpen.IsChecked == true };
        if (SaveReminder())
            SetStatus(reminder.MinimizeOnClose ? "啟用每日提醒時，關閉視窗會改為最小化。" : "關閉視窗時會結束程式。");
    }

    private void QuitProgram(object sender, RoutedEventArgs e)
    {
        quitRequested = true;
        Close();
        quitRequested = false;
    }

    private void OpenCompanion(string? message = null)
    {
        if (companion is { IsVisible: true }) return;
        var quest = ReadingQuests.Calculate(readingDays, DateTime.Today, goals);
        message ??= quest.DailyComplete ? "今天的閱讀任務已完成！" :
            $"今天再讀 {goals.DailyMinutes - quest.TodayMinutes} 分鐘，就完成任務。";
        companion = new ReadingCompanion(message, () =>
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            ShowPage("logs");
            Activate();
        });
        companion.Closed += (_, _) => companion = null;
        companion.Show();
    }

    private void StartNow(object sender, RoutedEventArgs e)
    {
        if (liveReading || BookChoice.SelectedItem is not Book) return;
        var now = DateTime.Now;
        if (logEdit is null) LogDate.SelectedDate = now.Date;
        liveReading = true;
        Finished.Clear();
        Started.Text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        UpdateLogDetails();
        FinishReadingButton.Focus();
    }
    private void FinishNow(object sender, RoutedEventArgs e)
    {
        if (BookChoice.SelectedItem is not Book book)
        {
            SetStatus("請先選一本書。", true);
            BookChoice.Focus();
            return;
        }
        if (TryClock(Started.Text) is null)
        {
            SetStatus("請先填開始時間，再結束閱讀。", true);
            Started.Focus();
            return;
        }
        liveReading = false;
        Finished.Text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        UpdateLogDetails();
        var dialog = new FinishReadingDialog(book.Title, LastPage.Text, ReadLog) { Owner = this };
        var confirmed = dialog.ShowDialog() == true;
        LastPage.Text = dialog.EndPageText;
        if (confirmed && dialog.Record is { } record) StoreReading(record);
    }

    private static string[] TimeChoices(int count) => Enumerable.Range(0, count)
        .Select(value => value.ToString("00", CultureInfo.InvariantCulture)).ToArray();

    private void OpenTimePicker(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        timePickerAnchor = button;
        var selectingReminder = button == PickReminder;
        var value = selectingReminder ? TimeSpan.FromMinutes(reminder.MinutesAfterMidnight) :
            TryClock(button == PickStart ? Started.Text : Finished.Text) ?? DateTime.Now.TimeOfDay;
        TimeHours.SelectedIndex = value.Hours;
        TimeMinutes.SelectedIndex = value.Minutes;
        TimePickerTitle.Text = selectingReminder ? "選擇每日提醒時間" : button == PickStart ? "選擇開始時間" : "選擇結束時間";
        TimePickerClear.Visibility = ShowWhen(!selectingReminder);
        TimePickerPopup.PlacementTarget = button;
        TimePickerPopup.IsOpen = true;
    }

    private void TimePickerOpened(object? sender, EventArgs e)
    {
        TimeHours.ScrollIntoView(TimeHours.SelectedItem);
        TimeMinutes.ScrollIntoView(TimeMinutes.SelectedItem);
        TimeHours.Focus();
    }

    private void TimePickerClosed(object? sender, EventArgs e)
    {
        TimePickerPopup.PlacementTarget = null;
        timePickerAnchor = null;
    }

    private void TimePickerKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) CloseTimePicker();
        else if (e.Key == Key.Enter && e.Source is not Button) ConfirmPickedTime(sender, e);
        else return;
        e.Handled = true;
    }

    private void ConfirmPickedTime(object sender, RoutedEventArgs e)
    {
        if (timePickerAnchor is null || TimeHours.SelectedIndex < 0 || TimeMinutes.SelectedIndex < 0) return;
        var time = new TimeSpan(TimeHours.SelectedIndex, TimeMinutes.SelectedIndex, 0);
        if (timePickerAnchor == PickReminder)
        {
            reminder = reminder with { MinutesAfterMidnight = (int)time.TotalMinutes };
            PickReminder.Content = ReminderTimeText();
            if (SaveReminder())
                SetStatus(reminder.Enabled ? $"提醒時間已改為每日 {ReminderTimeText()}。" : $"已儲存 {ReminderTimeText()}。勾選「每日提醒」即可啟用。");
            UpdateReminderTimer();
        }
        else (timePickerAnchor == PickStart ? Started : Finished).Text = ClockText(time);
        CloseTimePicker();
    }

    private void ClearPickedTime(object sender, RoutedEventArgs e)
    {
        if (timePickerAnchor is null || timePickerAnchor == PickReminder) return;
        (timePickerAnchor == PickStart ? Started : Finished).Clear();
        CloseTimePicker();
    }

    private void CloseTimePicker()
    {
        var anchor = timePickerAnchor;
        TimePickerPopup.IsOpen = false;
        anchor?.Focus();
    }

    private void RenderProgress()
    {
        var farthest = data.Readings.Where(item => item.EndPage.HasValue)
            .GroupBy(item => item.BookId).ToDictionary(group => group.Key, group => group.Max(item => item.EndPage!.Value));
        var rows = data.Books.Select(book => new ProgressRow(book, farthest.GetValueOrDefault(book.Id))).ToList();
        ProgressList.ItemsSource = rows;
        var completed = rows.Count(row => row.Completed);
        Completion.Text = $"累計完成 {completed} 本";
        var categories = rows.GroupBy(row => string.IsNullOrWhiteSpace(row.Book.Category) ? "未分類" : row.Book.Category.Trim(),
                StringComparer.CurrentCultureIgnoreCase)
            .Select(group => new CategoryRow(group.Key, group.Count(), group.Count(row => row.Completed)))
            .OrderByDescending(row => row.Books).ThenBy(row => row.Category, StringComparer.CurrentCulture).ToList();
        CategoryTotal.Text = $"全書庫 {rows.Count:N0} 本 · 完成 {completed:N0} 本";
        CategoryList.ItemsSource = categories;
        CategoryList.Visibility = ShowWhen(categories.Count > 0);
        CategoryEmpty.Visibility = ShowWhen(categories.Count == 0);
        var classified = categories.Where(category => category.Category != "未分類").ToList();
        categoryBadges = new[]
            {
                new CategoryBadgeRow("跨類探索", "讀完 3 種不同分類的書", classified.Count(category => category.Completed > 0), 3, "類")
            }
            .Concat(classified.Select(category =>
                new CategoryBadgeRow($"{category.Category}專家", $"讀完 3 本{category.Category}書籍", category.Completed, 3, "本"))).ToList();
        CategoryBadgeList.ItemsSource = categoryBadges;

        var inProgress = rows.Where(row => !row.Completed).ToDictionary(row => row.Book.Id, row => row.Book);
        var recent = data.Readings.AsEnumerable().Reverse()
            .Where(item => item.Date <= DateTime.Today && inProgress.ContainsKey(item.BookId))
            .OrderByDescending(item => item.Date).FirstOrDefault();
        continueBook = recent is null ? null : inProgress[recent.BookId];
    }

    private void RestoreReadingGoals()
    {
        try
        {
            if (goalsFile.Load() is not { } saved) return;
            if (saved.IsValid)
            {
                goals = saved;
                RenderQuests();
            }
            else SetStatus("閱讀目標超出範圍，已使用預設值。", true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            SetStatus("無法讀取閱讀目標，已使用預設值。", true);
        }
    }

    private void EditReadingGoals(object sender, RoutedEventArgs e)
    {
        var dialog = new ReadingGoalsDialog(goals) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Goals is not { } updated || updated == goals) return;
        try
        {
            goalsFile.Save(updated);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SetStatus("無法儲存閱讀目標。請確認目前資料夾可以寫入。", true);
            return;
        }
        goals = updated;
        RenderQuests();
        ErrorBanner.Visibility = Visibility.Collapsed;
        SetStatus($"閱讀目標已更新：每日 {goals.DailyMinutes} 分鐘、每週 {goals.WeeklyDays} 天。");
    }

    private void RenderQuests()
    {
        var quests = ReadingQuests.Calculate(readingDays, DateTime.Today, goals);
        DailyQuestLabel.Text = $"今日讀 {goals.DailyMinutes} 分鐘";
        WeeklyQuestLabel.Text = $"本週讀 {goals.WeeklyDays} 天";
        DailyQuestBar.Maximum = goals.DailyMinutes;
        DailyQuestBar.Value = quests.TodayMinutes;
        DailyQuestText.Text = quests.DailyComplete ? $"已讀 {quests.TodayMinutes:N0} 分鐘 · 已完成" :
            $"{quests.TodayMinutes:N0}／{goals.DailyMinutes} 分鐘";
        WeeklyQuestBar.Maximum = goals.WeeklyDays;
        WeeklyQuestBar.Value = quests.WeekDays;
        WeeklyQuestText.Text = quests.WeeklyComplete ? $"已讀 {quests.WeekDays} 天 · 已完成" :
            $"{quests.WeekDays}／{goals.WeeklyDays} 天";
    }

    private void UpdateContinueButton(Book? book)
    {
        var page = ResumePage(book, DateTime.Today);
        var completed = IsResumeComplete(book, page);
        ContinueButton.Visibility = ShowWhen(book is not null);
        ContinueButton.IsEnabled = book is not null && !completed && !liveReading;
        ContinueButton.ToolTip = book is null ? null : completed ? "這本已讀完" :
            page.HasValue ? $"上次閱讀《{book.Title}》 · 第 {page} 頁" : $"開始閱讀《{book.Title}》";
    }

    private void ContinueReading(object sender, RoutedEventArgs e)
    {
        if (pendingDraft is not null)
        {
            SetStatus("請先還原或捨棄上次的草稿。", true);
            return;
        }
        var book = BookChoice.SelectedItem as Book ?? continueBook;
        if (book is null || IsResumeComplete(book, ResumePage(book, DateTime.Today))) return;
        if (logEdit is not null || LastPage.Text.Length > 0 || Notes.Text.Length > 0 ||
            Started.Text.Length > 0 || Finished.Text.Length > 0 ||
            (FirstPage.Text.Length > 0 && FirstPage.Text != suggestedStart))
        {
            SetStatus("這裡有正在編輯的紀錄。請先儲存，再接續上次的書。", true);
            return;
        }
        BookChoice.SelectedItem = book;
        StartNow(sender, e);
        SuggestStart(true);
        LastPage.BringIntoView();
        LastPage.Focus();
    }

    private void RenderAchievements()
    {
        var today = DateTime.Today;
        var habit = ReadingAchievements.Calculate(readingDays, today);
        achievements = habit;
        ReadingPoints.Text = $"閱讀點數　{habit.Points:N0} 點";
        CurrentStreak.Text = $"{habit.CurrentStreak:N0} 天";
        LongestStreak.Text = $"最長 {habit.LongestStreak:N0} 天";
        LifetimeReadingDays.Text = $"{habit.TotalDays:N0} 天";
        LifetimeReadingMinutes.Text = $"{habit.TotalMinutes:N0} 分鐘";
        HabitWeek.Children.Clear();
        for (var index = 6; index >= 0; index--)
        {
            var day = today.AddDays(-index);
            var done = habit.Dates.Contains(day);
            var label = new TextBlock
            {
                Text = $"{day:M/d}\n{(done ? "已讀" : day == today ? "今天" : "—")}",
                TextAlignment = TextAlignment.Center,
                Foreground = Brush(done ? "Accent" : "Muted")
            };
            HabitWeek.Children.Add(new Border
            {
                Margin = new Thickness(2),
                Padding = new Thickness(3, 6, 3, 6),
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                BorderBrush = Brush(day == today ? "Accent" : "Line"),
                Background = Brush(done ? "Tint" : "Canvas"),
                Child = label
            });
        }
        HabitPrompt.Text = habit.Dates.Contains(today) ? "今天的閱讀已記下來。" :
            habit.CurrentStreak > 0 ? "今天還來得及延續你的閱讀紀錄。" : "記下一次閱讀，就能開始新的連續紀錄。";
        RenderRewards(habit, ReadingGoal.Minutes, MinuteGoal, MinuteGoalProgress, MinuteRewards);
        RenderRewards(habit, ReadingGoal.Days, DayGoal, DayGoalProgress, DayRewards);
    }

    private void RenderRewards(ReadingAchievements habit, ReadingGoal kind, TextBlock goal, ProgressBar bar, StackPanel list)
    {
        var rewards = habit.Rewards.Where(reward => reward.Milestone.Goal == kind).ToList();
        var next = rewards.FirstOrDefault(reward => !reward.EarnedDate.HasValue);
        var value = kind == ReadingGoal.Minutes ? habit.TotalMinutes : habit.TotalDays;
        if (next is not null)
        {
            var unit = kind == ReadingGoal.Minutes ? "分鐘" : "天";
            goal.Text = $"距離 {next.Milestone.Label} 還差 {next.Milestone.Target - value:N0} {unit}，可得 {next.Milestone.Points} 點";
            bar.Maximum = next.Milestone.Target;
            bar.Value = value;
        }
        else goal.Text = "這一組里程碑已全部達成。";
        bar.Visibility = ShowWhen(next is not null);
        list.Children.Clear();
        foreach (var reward in rewards)
        {
            var isEarned = reward.EarnedDate.HasValue;
            var date = isEarned ? FullDate(reward.EarnedDate!.Value) : "未達成";
            var row = new DockPanel { LastChildFill = true };
            var points = new TextBlock
            {
                Text = (isEarned ? "+" : "") + $"{reward.Milestone.Points} 點",
                Foreground = Brush(isEarned ? "RewardInk" : "Muted"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            DockPanel.SetDock(points, Dock.Right);
            row.Children.Add(points);
            row.Children.Add(new TextBlock
            {
                Text = $"{reward.Milestone.Label}　{date}",
                Foreground = Brush(isEarned ? "Ink" : "Muted"),
                TextWrapping = TextWrapping.Wrap
            });
            list.Children.Add(new Border
            {
                Margin = new Thickness(0, 4, 0, 0),
                Padding = new Thickness(7, 5, 7, 5),
                CornerRadius = new CornerRadius(5),
                Background = Brush(isEarned ? "RewardTint" : "Canvas"),
                Child = row
            });
        }
    }

    private void SetChartMode(object sender, RoutedEventArgs e)
    {
        chartMode = (string)((Button)sender).Tag;
        RenderChart();
    }

    private void SetStatsPeriod(object sender, RoutedEventArgs e)
    {
        statsWeekly = (string)((Button)sender).Tag == "week";
        RenderStatistics();
    }

    private void SetStatsMetric(object sender, RoutedEventArgs e)
    {
        statsDaily = (string)((Button)sender).Tag == "daily";
        RenderStatistics();
    }

    private void SetStatsUnit(object sender, RoutedEventArgs e)
    {
        statsPageUnits = (string)((Button)sender).Tag == "pages";
        RenderStatistics();
    }

    private void RenderStatistics()
    {
        statistics = ReadingStatistics.Calculate(readingDays, DateTime.Today, statsWeekly);
        statsSelectedDay = statistics.Days.Count - 1;
        StatsWeek.Appearance = statsWeekly ? Appearance.Primary : Appearance.Secondary;
        StatsMonth.Appearance = statsWeekly ? Appearance.Secondary : Appearance.Primary;
        StatsDaily.Appearance = statsDaily ? Appearance.Primary : Appearance.Secondary;
        StatsCumulative.Appearance = statsDaily ? Appearance.Secondary : Appearance.Primary;
        StatsTimeUnit.Appearance = statsPageUnits ? Appearance.Secondary : Appearance.Primary;
        StatsPageUnit.Appearance = statsPageUnits ? Appearance.Primary : Appearance.Secondary;
        StatsRange.Text = $"{statistics.From:M/d} – {statistics.Through:M/d}";
        StatsMinutes.Text = $"共 {statistics.TotalMinutes:N0} 分鐘";
        StatsPages.Text = $"共 {PageText(statistics.TotalPages)} 頁";
        StatsDays.Text = $"閱讀 {statistics.ActiveDays} 天";
        var hasReadings = statistics.ActiveDays > 0;
        StatsEmptyMessage.Text = $"{(statsWeekly ? "本週" : "本月")}還沒有閱讀紀錄，讀完記一筆就會出現曲線";
        StatsEmpty.Visibility = ShowWhen(!hasReadings);
        StatsChart.Visibility = StatsPointPanel.Visibility = ShowWhen(hasReadings);
        var increases = new List<string>();
        var decreases = new List<string>();
        if (statistics.MinutesChange > 0) increases.Add($"{statistics.MinutesChange:N0} 分鐘");
        if (statistics.MinutesChange < 0) decreases.Add($"{-statistics.MinutesChange:N0} 分鐘");
        if (statistics.PagesChange > 0) increases.Add($"{PageText(statistics.PagesChange)} 頁");
        if (statistics.PagesChange < 0) decreases.Add($"{PageText(-statistics.PagesChange)} 頁");
        var changes = new List<string>();
        if (increases.Count > 0) changes.Add($"多讀了 {string.Join("、", increases)}");
        if (decreases.Count > 0) changes.Add($"少讀了 {string.Join("、", decreases)}");
        GrowthBanner.Visibility = ShowWhen(changes.Count > 0);
        GrowthBanner.Background = decreases.Count > 0 ? Brushes.WhiteSmoke : Brush("Tint");
        GrowthMessage.Foreground = decreases.Count > 0 ? Brushes.DimGray : Brush("Accent");
        GrowthMessage.Text = $"前 {statistics.ComparisonDays} 天比{(statsWeekly ? "上週" : "上月")}同期{string.Join("，", changes)}。";
        StatsCoverage.Text = "跨日紀錄按兩天的閱讀時間分攤分鐘與頁數。" + (statistics.UntimedSessions > 0
            ? $"另有 {statistics.UntimedSessions} 筆未填時間，仍計入閱讀天數及已填頁數。" : "");
        StatsLevel.Text = $"Lv.{statistics.LevelIndex + 1} {statistics.LevelName}";
        StatsLifetime.Text = $"歷來累積 {statistics.LifetimeMinutes:N0} 分鐘 · {PageText(statistics.LifetimePages)} 頁";
        StatsLevelGuide.Text = ReadingStatistics.LevelGuide;
        StatsLevelProgress.Visibility = ShowWhen(statistics.NextLevel.HasValue);
        if (statistics.NextLevel is int next)
        {
            StatsLevelProgress.Maximum = next - statistics.LevelFloor;
            StatsLevelProgress.Value = statistics.LifetimeMinutes - statistics.LevelFloor;
            StatsNextLevel.Text = $"距離 Lv.{statistics.LevelIndex + 2} 還差 {next - statistics.LifetimeMinutes:N0} 分鐘";
        }
        else StatsNextLevel.Text = "已達最高等級。";
        DrawStatistics();
        UpdateStatsPoint();
    }

    private void StatsChartSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ready) DrawStatistics();
    }

    private double PlotValue(DailyReading day) => statsPageUnits
        ? (double)(statsDaily ? day.Pages : day.CumulativePages)
        : statsDaily ? day.Minutes : day.CumulativeMinutes;

    private double ChartScale(ReadingStatistics stats) => Math.Max(4, Math.Ceiling(stats.Days.Max(PlotValue) / 4d) * 4);

    private Point ChartPosition(ReadingStatistics stats, int index, double width, double height, double scale)
    {
        var x = ChartLeft + width * (stats.Days.Count == 1 ? 0.5 : index / (double)(stats.Days.Count - 1));
        var y = ChartTop + height * (1 - PlotValue(stats.Days[index]) / scale);
        return new Point(x, y);
    }

    private void DrawStatistics()
    {
        if (statistics?.ActiveDays == 0)
        {
            StatsChart.Children.Clear();
            statsMarker = null;
            return;
        }
        if (statistics is not { } stats || StatsChart.ActualWidth < 140 || StatsChart.ActualHeight < 80) return;
        var width = StatsChart.ActualWidth - ChartLeft - ChartRight;
        var height = StatsChart.ActualHeight - ChartTop - ChartBottom;
        var scale = ChartScale(stats);
        StatsChart.Children.Clear();
        Label((statsDaily ? "每日" : "累積") + (statsPageUnits ? "頁數" : "分鐘"), 0, 1);
        for (var index = 0; index <= 4; index++)
        {
            var y = ChartTop + height * index / 4;
            StatsChart.Children.Add(new Line
            {
                X1 = ChartLeft, X2 = ChartLeft + width, Y1 = y, Y2 = y,
                Stroke = Brush("Line"), StrokeThickness = 1
            });
            Label((scale * (4 - index) / 4).ToString("N0"), ChartLeft - 7, y - 8, centered: false, right: true);
        }
        var points = new PointCollection();
        for (var index = 0; index < stats.Days.Count; index++)
            points.Add(ChartPosition(stats, index, width, height, scale));
        if (points.Count > 1)
            StatsChart.Children.Add(new Polyline { Points = points, Stroke = Brush("Accent"), StrokeThickness = 2.4, StrokeLineJoin = PenLineJoin.Round });
        var ticks = Math.Min(stats.Days.Count, statsWeekly ? 7 : 6);
        for (var tick = 0; tick < ticks; tick++)
        {
            var index = ticks == 1 ? 0 : (int)Math.Round((stats.Days.Count - 1) * tick / (double)(ticks - 1));
            Label($"{stats.Days[index].Date:M/d}", points[index].X, ChartTop + height + 6, centered: true);
        }
        statsMarker = new Ellipse { Width = 8, Height = 8, Fill = Brush("Accent"), Stroke = Brushes.White, StrokeThickness = 1 };
        StatsChart.Children.Add(statsMarker);
        UpdateStatsPoint();

        void Label(string text, double x, double y, bool centered = false, bool right = false)
        {
            var label = new TextBlock { Text = text, FontSize = 11, Foreground = Brush("Muted") };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, Math.Max(0, x - label.DesiredSize.Width * (right ? 1 : centered ? 0.5 : 0)));
            Canvas.SetTop(label, y);
            StatsChart.Children.Add(label);
        }
    }

    private void StatsChartMouseMove(object sender, MouseEventArgs e)
    {
        if (statistics is not { } stats || StatsChart.ActualWidth <= ChartLeft + ChartRight) return;
        var fraction = (e.GetPosition(StatsChart).X - ChartLeft) / (StatsChart.ActualWidth - ChartLeft - ChartRight);
        statsSelectedDay = (int)Math.Round(Math.Clamp(fraction, 0, 1) * (stats.Days.Count - 1));
        UpdateStatsPoint();
    }

    private void StatsChartKeyDown(object sender, KeyEventArgs e)
    {
        if (statistics is not { } stats || e.Key is not (Key.Left or Key.Right)) return;
        statsSelectedDay = Math.Clamp(statsSelectedDay + (e.Key == Key.Left ? -1 : 1), 0, stats.Days.Count - 1);
        UpdateStatsPoint();
        e.Handled = true;
    }

    private void UpdateStatsPoint()
    {
        if (statistics is not { ActiveDays: > 0 } stats) return;
        var day = stats.Days[statsSelectedDay];
        StatsPoint.Text = $"{day.Date:M/d}　當日 {day.Minutes:N0} 分鐘、{PageText(day.Pages)} 頁　·　" +
            $"累積 {day.CumulativeMinutes:N0} 分鐘、{PageText(day.CumulativePages)} 頁";
        if (statsMarker is null || StatsChart.ActualWidth < 140 || StatsChart.ActualHeight < 80) return;
        var point = ChartPosition(stats, statsSelectedDay, StatsChart.ActualWidth - ChartLeft - ChartRight,
            StatsChart.ActualHeight - ChartTop - ChartBottom, ChartScale(stats));
        Canvas.SetLeft(statsMarker, point.X - statsMarker.Width / 2);
        Canvas.SetTop(statsMarker, point.Y - statsMarker.Height / 2);
    }

    private void MovePeriod(object sender, RoutedEventArgs e)
    {
        var step = int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture);
        if ((step < 0 && chartAnchor.Year <= 1900) || (step > 0 && chartAnchor.Year >= 9998)) return;
        chartAnchor = chartMode == "month" ? chartAnchor.AddMonths(step) : chartAnchor.AddDays(step * 7);
        RenderChart();
    }

    private void GoToday(object sender, RoutedEventArgs e)
    {
        chartAnchor = DateTime.Today;
        RenderChart();
    }

    private void ChartDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || refreshing || ChartDate.SelectedDate is not { } day) return;
        if (day.Year is < 1900 or > 9998) return;
        chartAnchor = day.Date;
        RenderChart();
    }

    private void RenderChart()
    {
        refreshing = true;
        ChartDate.SelectedDate = chartAnchor;
        refreshing = false;
        MonthButton.Appearance = chartMode == "month" ? Appearance.Primary : Appearance.Secondary;
        WeekButton.Appearance = chartMode == "week" ? Appearance.Primary : Appearance.Secondary;
        ChartGrid.Children.Clear();
        ChartGrid.ColumnDefinitions.Clear();
        ChartGrid.RowDefinitions.Clear();
        if (chartMode == "month") RenderMonth();
        else RenderWeek();
    }

    private void RenderMonth()
    {
        var first = new DateTime(chartAnchor.Year, chartAnchor.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var gridStart = Monday(first);
        var weekCount = (Monday(last) - gridStart).Days / 7 + 1;
        var sessionsByDay = readingDays.ToLookup(item => item.Date);
        PeriodLabel.Text = $"{first:yyyy 年 M 月}";
        SetChartColumns(false);
        for (var index = 0; index < 7; index++) Place(Header("一二三四五六日"[index].ToString()), 0, index);
        for (var offset = 0; offset < weekCount * 7; offset++)
        {
            var day = gridStart.AddDays(offset);
            if (day < first || day > last) continue;
            var entries = sessionsByDay[day].ToList();
            var total = FormatTiming(entries);
            var label = entries.Count > 0 ? $"{day.Day}\n{total.Mark}" : day.Day.ToString(CultureInfo.InvariantCulture);
            var cell = ChartButton(label, day == chartAnchor, entries.Count > 0);
            System.Windows.Automation.AutomationProperties.SetName(cell, $"{day:yyyy-MM-dd}，{(entries.Count > 0 ? total.Description : "沒有閱讀紀錄")}");
            cell.Click += (_, _) => { chartAnchor = day; RenderChart(); };
            Place(cell, 1 + offset / 7, offset % 7);
        }
        var selected = sessionsByDay[chartAnchor].ToList();
        var lines = selected.GroupBy(item => item.BookId).Select(group =>
            $"{data.Books.Single(book => book.Id == group.Key).Title} · {FormatTiming(group.ToList()).Description}");
        ChartDetails.Text = selected.Count == 0 ? $"{chartAnchor:M/d} · 當天沒有閱讀紀錄" :
            $"{chartAnchor:M/d} · {selected.Count} 筆閱讀紀錄\n{string.Join("\n", lines)}";
    }

    private void RenderWeek()
    {
        var first = Monday(chartAnchor);
        var last = first.AddDays(6);
        var week = readingDays.Where(item => item.Date >= first && item.Date <= last).ToList();
        PeriodLabel.Text = $"{first:yyyy/M/d} – {last:M/d}";
        SetChartColumns(true);
        Place(Header("書籍"), 0, 0);
        for (var index = 0; index < 7; index++) Place(Header($"{first.AddDays(index):M/d}"), 0, index + 1);
        ChartDetails.Text = week.Count == 0 ? "這一週沒有閱讀紀錄。" : "選取有紀錄的日期，即可查看當天明細。";
        var row = 1;
        foreach (var book in data.Books.Where(item => week.Any(entry => entry.BookId == item.Id)))
        {
            Place(Header(book.Title), row, 0);
            for (var index = 0; index < 7; index++)
            {
                var day = first.AddDays(index);
                var entries = week.Where(item => item.BookId == book.Id && item.Date == day).ToList();
                if (entries.Count == 0) continue;
                var timing = FormatTiming(entries);
                var cell = ChartButton(timing.Mark, false, true);
                var detail = $"{day:yyyy/M/d} · {book.Title} · {entries.Count} 筆 · {timing.Description}";
                System.Windows.Automation.AutomationProperties.SetName(cell, detail);
                cell.Click += (_, _) => ChartDetails.Text = detail;
                Place(cell, row, index + 1);
            }
            row++;
        }
    }

    private void SetChartColumns(bool bookColumn)
    {
        if (bookColumn) ChartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        for (var index = 0; index < 7; index++)
            ChartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
    }

    private void Place(UIElement element, int row, int column)
    {
        while (ChartGrid.RowDefinitions.Count <= row)
            ChartGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        ChartGrid.Children.Add(element);
    }

    private TextBlock Header(string label) => new()
    {
        Text = label, TextWrapping = TextWrapping.Wrap, Foreground = Brush("Muted"),
        Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center
    };

    private Button ChartButton(string label, bool selected, bool hasEntries) => new()
    {
        Content = label, Appearance = selected ? Appearance.Primary : Appearance.Secondary,
        Background = selected ? Brush("Accent") : hasEntries ? Brush("Tint") : Brush("Paper"),
        Foreground = selected ? Brushes.White : Brush("Ink"),
        MinHeight = 36, Padding = new Thickness(3), Margin = new Thickness(2),
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center
    };

    private Brush Brush(string name) => (Brush)FindResource(name);

    private bool Commit(Library pending)
    {
        if (!dataAvailable) return false;
        try
        {
            store.Save(pending);
            data = pending;
            WorkbookStatus.Text = $"{DateTime.Now:HH:mm} 已儲存 Excel（已備份）";
            ErrorBanner.Visibility = Visibility.Collapsed;
            return true;
        }
        catch (Exception exception)
        {
            WorkbookStatus.Text = $"{DateTime.Now:HH:mm} Excel 儲存失敗";
            var message = exception switch
            {
                WorkbookChangedException => "存檔失敗：Excel 檔案已被外部修改。請先保留目前填寫的內容，重新開啟程式讀取最新資料。",
                IOException { HResult: unchecked((int)0x80070020) or unchecked((int)0x80070021) } =>
                    "存檔失敗：ReadingRecord.xlsx 正被其他程式開啟。請關閉 Excel 或其他開啟此檔案的程式，再按一次儲存，剛剛填的內容還在。",
                UnauthorizedAccessException => "存檔失敗：無法寫入 Excel 檔案。請確認資料夾和檔案可以寫入，再按一次儲存。",
                _ => "存檔失敗：無法更新 Excel 檔案。請確認 Excel 已關閉且資料夾可以寫入，再按一次儲存。"
            };
            SetStatus(message, true);
            return false;
        }
    }

    private void SetStatus(string text, bool error = false)
    {
        Status.Text = text;
        Status.Visibility = ShowWhen(!error);
        if (!error) return;
        ErrorMessage.Text = text;
        ErrorBanner.Visibility = Visibility.Visible;
    }

    private void DismissError(object sender, RoutedEventArgs e) => ErrorBanner.Visibility = Visibility.Collapsed;

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.S || Keyboard.Modifiers != ModifierKeys.Control) return;
        if (BooksPage.IsVisible) SaveBook(sender, e);
        else if (LogsPage.IsVisible) SaveLog(sender, e);
        else return;
        e.Handled = true;
    }

    private static DateTime Monday(DateTime date) => date.Date.AddDays(-((int)date.DayOfWeek + 6) % 7);
    private static Visibility ShowWhen(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    private static string NewId() => Guid.NewGuid().ToString("N");
    private static string FullDate(DateTime date) => date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
    private static string PageText(decimal pages) => pages.ToString("#,0.##", CultureInfo.CurrentCulture);
    private static string ClockText(TimeSpan? value) => value?.ToString(@"hh\:mm", CultureInfo.InvariantCulture) ?? "";
    private static TimeSpan? TryClock(string value) => TimeSpan.TryParseExact(value.Trim(), [@"h\:mm", @"hh\:mm"],
        CultureInfo.InvariantCulture, out var time) && time < TimeSpan.FromDays(1) ? time : null;
    private static TimeSpan? TimeValue(string text, string label) => string.IsNullOrWhiteSpace(text) ? null :
        TryClock(text) ?? throw new FormatException($"{label}請用 24 小時格式，例如 19:30。");
    private static int? PageNumber(string text, string label) => string.IsNullOrWhiteSpace(text) ? null :
        int.TryParse(text.Trim(), out var value) && value > 0 ? value : throw new FormatException($"{label}請輸入正整數。");

    internal static int? MinutesBetween(TimeSpan? started, TimeSpan? finished) =>
        started is { } from && finished is { } to ? ((int)(to - from).TotalMinutes + 1440) % 1440 : null;

    private static List<T> Updated<T>(List<T> source, Predicate<T> match, T value)
    {
        var updated = new List<T>(source);
        var index = updated.FindIndex(match);
        if (index < 0) updated.Add(value);
        else updated[index] = value;
        return updated;
    }

    private static (string Mark, string Description) FormatTiming(List<ReadingDay> entries)
    {
        var timed = entries.Where(item => item.Minutes.HasValue).ToList();
        var total = timed.Sum(item => (long)item.Minutes!.Value);
        var pages = entries.Sum(item => item.Pages);
        var time = timed.Count == 0 ? "未填時間" : $"{total} 分鐘{(timed.Count < entries.Count ? "（部分未填時間）" : "")}";
        return (timed.Count == 0 ? "●" : total.ToString(), time + (pages > 0 ? $" · {PageText(pages)} 頁" : ""));
    }

    private sealed record LogRow(Reading Item, string Title)
    {
        public string DateLabel => Item.Date.ToString("yyyy-MM-dd");
        public string PageLabel => Item.StartPage.HasValue && Item.EndPage.HasValue
            ? $"{Item.StartPage}–{Item.EndPage}" : (Item.EndPage ?? Item.StartPage)?.ToString() ?? "—";
        public int? Minutes => Item.Minutes;
        public string MinutesLabel => Minutes?.ToString() ?? "—";
    }

    private sealed record LogCategoryOption(string? Key, string Label);

    private sealed record ProgressRow(Book Book, int Farthest)
    {
        public string Title => Book.Title;
        public string Pages => $"{(Farthest > 0 ? Farthest.ToString() : "—")} / {Book.TotalPages?.ToString() ?? "—"}";
        public bool Completed => Book.TotalPages is int total && total > 0 && Farthest >= total;
        public string Status => Completed ? "已完成" : Farthest > 0 ? "閱讀中" : "無頁碼紀錄";
        public double PercentValue => Book.TotalPages is int total && total > 0 ? Math.Min(100, 100d * Farthest / total) : 0;
        public string PercentText => BarVisibility == Visibility.Visible ? $"{Math.Floor(PercentValue)}%" : "—";
        public Visibility BarVisibility => ShowWhen(Book.TotalPages is > 0);
    }

    private sealed record CategoryRow(string Category, int Books, int Completed);

    private sealed record CategoryBadgeRow(string Name, string Condition, int Completed, int Target, string Unit)
    {
        public bool Earned => Completed >= Target;
        public string Progress => Earned ? "已解鎖" : $"{Completed}／{Target} {Unit}";
    }
}
