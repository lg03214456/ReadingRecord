using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using ReadingRecord;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var outDir = args[0];
        Directory.CreateDirectory(outDir);
        var results = new List<string>();
        void Check(string item, bool ok, string detail) => results.Add($"{(ok ? "PASS" : "FAIL")}｜{item}｜{detail}");
        try
        {
            var app = new App();
            app.InitializeComponent();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            foreach (var f in Directory.GetFiles(AppContext.BaseDirectory, "ReadingRecord*.json")) File.Delete(f);
            var x = Path.Combine(AppContext.BaseDirectory, "ReadingRecord.xlsx");
            if (File.Exists(x)) File.Delete(x);
            MainWindow window = new MainWindow { Opacity = 0, ShowInTaskbar = false };
            window.Show();
            void Idle() => window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Idle();
            T E<T>(string n) where T : class => (T)(window.FindName(n) ?? throw new Exception("missing " + n));
            void Invoke(string name, object sender = null) { typeof(MainWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [sender, new RoutedEventArgs()]); Idle(); }
            void Page(string nav) => Invoke("SwitchPage", E<Wpf.Ui.Controls.Button>(nav));
            string Status() => E<TextBlock>("Status").Text;
            string Err() => E<TextBlock>("ErrorMessage").Text;
            void Render(string name, int w = 1080, int h = 790)
            {
                window.Width = w; window.Height = h; Idle();
                var root = (FrameworkElement)window.Content;
                root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
                var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(root);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
                using var o = File.Create(Path.Combine(outDir, name)); png.Save(o);
            }
            void AddBook(string title, string pages)
            {
                E<TextBox>("BookTitle").Text = title; E<TextBox>("BookCategory").Text = "小說"; E<TextBox>("BookPages").Text = pages;
                Invoke("SaveBook");
            }
            void Choose(string title)
            {
                var c = E<ComboBox>("BookChoice");
                c.SelectedItem = c.Items.Cast<object>().First(i => (string)i.GetType().GetProperty("Title")!.GetValue(i) == title);
                Idle();
            }
            void Log(string title, DateTime date, string first, string last, string start, string end)
            {
                Choose(title);
                E<DatePicker>("LogDate").SelectedDate = date;
                E<TextBox>("FirstPage").Text = first; E<TextBox>("LastPage").Text = last;
                E<TextBox>("Started").Text = start; E<TextBox>("Finished").Text = end; Idle();
                Invoke("SaveLog");
                results.Add($"INFO｜存紀錄 {title} {date:M/d} {first}-{last} {start}-{end}｜狀態=「{Status()}」錯誤條={E<UIElement>("ErrorBanner").IsVisible}「{Err()}」");
            }
            const string longTitle = "一本書名非常非常非常非常非常非常長的測試用書籍";
            Page("BooksNav");
            AddBook(longTitle, "45");
            Check("A9", Status() == $"已儲存《{longTitle}》", $"狀態列：「{Status()}」");
            AddBook("短書", "100");
            AddBook("第三本", "200");
            Render("A9_books.png");

            Page("LogsNav");
            var today = DateTime.Today;
            Log(longTitle, today.AddDays(-1), "1", "45", "20:00", "20:30");
            var s1 = Status();
            Check("A8", s1.StartsWith($"已儲存《{longTitle}》的閱讀紀錄") && !s1.EndsWith("。"), $"狀態列：「{s1}」，錯誤：「{Err()}」");
            Log("短書", today.AddDays(-7), "1", "60", "19:00", "20:00");
            Log("第三本", today.AddDays(-3), "1", "20", "18:00", "18:20");
            Log("短書", today.AddDays(-1), "61", "70", "", "");
            var minutes = E<DataGrid>("LogList").Items.Cast<object>().Select(i => (string)i.GetType().GetProperty("MinutesLabel")?.GetValue(i)).ToList();
            Check("A5", minutes.Contains("—"), $"分鐘欄：{string.Join(" / ", minutes)}");

            Choose(longTitle);
            var detail = E<TextBlock>("BookDetail").Text; var resume = E<TextBlock>("ResumeInfo").Text; var fp = E<TextBox>("FirstPage").Text;
            Check("A3 已讀完", detail.Contains("這本已讀完") && fp == "", $"書籍說明：「{detail}」，提示：「{resume}」，起始頁：「{fp}」");
            Render("A2_A3_logs_finished_book.png");
            var save = E<FrameworkElement>("SaveLogButton");
            var scroller = FindAncestor<ScrollViewer>(save);
            var p = save.TransformToAncestor(scroller).Transform(new Point(0, save.ActualHeight));
            Check("A2 1080×790", p.Y <= scroller.ViewportHeight + 0.5 && scroller.VerticalOffset == 0, $"按鈕底部 y={p.Y:F0}，可視高度={scroller.ViewportHeight:F0}");
            Check("A2 Ctrl+S 提示", (save.ToolTip?.ToString() ?? "").Contains("Ctrl+S"), $"提示：「{save.ToolTip}」");

            Choose("短書"); Idle();
            var cont = E<FrameworkElement>("ContinueButton"); var choice = E<FrameworkElement>("BookChoice");
            Check("A3 續讀位置", cont.IsVisible && FindAncestor<DockPanel>(cont) == FindAncestor<DockPanel>(choice), $"開始續讀可見={cont.IsVisible}，與書籍選單同一列={FindAncestor<DockPanel>(cont) == FindAncestor<DockPanel>(choice)}");
            Render("A3_logs_continue.png");
            var startBtn = E<UIElement>("StartReadingButton"); var finBtn = E<UIElement>("FinishReadingButton"); var pick = E<UIElement>("PickStart");
            var before = $"開始前：現在開始={startBtn.IsEnabled}、結束閱讀={finBtn.IsEnabled}";
            Invoke("StartNow");
            Check("A4", !startBtn.IsEnabled && finBtn.IsEnabled && !pick.IsEnabled, $"{before}；按現在開始後：現在開始={startBtn.IsEnabled}、結束閱讀={finBtn.IsEnabled}、時鐘={pick.IsEnabled}");
            Render("A4_logs_timing.png");

            // A10
            Invoke("CancelLogEdit");
            Choose("第三本");
            var contBtn = E<UIElement>("ContinueButton");
            Invoke("ContinueReading");
            var sel = E<ComboBox>("BookChoice").SelectedItem;
            var selTitle = sel == null ? "(無)" : (string)sel.GetType().GetProperty("Title")!.GetValue(sel);
            Check("A10 續讀所選的書", selTitle == "第三本" && E<TextBox>("FirstPage").Text == "20", $"按續讀後選單=「{selTitle}」，起始頁=「{E<TextBox>("FirstPage").Text}」（最近讀的是「短書」）");
            Render("A10_continue_selected.png");
            Invoke("CancelLogEdit");
            Choose(longTitle);
            Check("A10 已讀完停用", !contBtn.IsEnabled, $"已讀完的書：開始續讀可按={contBtn.IsEnabled}，提示=「{((FrameworkElement)contBtn).ToolTip}」");
            Render("A10_finished_disabled.png");
            Invoke("CancelLogEdit");
            E<ComboBox>("BookChoice").SelectedIndex = -1; Idle();
            Invoke("ContinueReading");
            sel = E<ComboBox>("BookChoice").SelectedItem;
            selTitle = sel == null ? "(無)" : (string)sel.GetType().GetProperty("Title")!.GetValue(sel);
            Check("A10 未選書", selTitle == "短書", $"沒選書時按續讀，選單=「{selTitle}」");
            Invoke("CancelLogEdit");

            // A11
            var titleCol = E<DataGrid>("LogList").Columns.OfType<DataGridTextColumn>().First(c => (c.Header?.ToString() ?? "") == "書名");
            var setters = titleCol.ElementStyle?.Setters.OfType<Setter>().ToList() ?? new();
            var trim = setters.Any(st => st.Property == TextBlock.TextTrimmingProperty && Equals(st.Value, TextTrimming.CharacterEllipsis));
            var tip = setters.Any(st => st.Property == FrameworkElement.ToolTipProperty);
            Check("A11", trim && tip, $"最近紀錄書名欄：省略號={trim}，完整書名提示={tip}");
            Render("A11_logs_titles.png");

            Page("ChartNav");
            foreach (var w in new[] { 1080, 850 })
            {
                Render($"A1_chart_{w}.png", w, 790);
                var cols = E<DataGrid>("ProgressList").Columns.Select(c => $"{c.Header}={c.ActualWidth:F0}").ToList();
                var ok = E<DataGrid>("ProgressList").Columns.Skip(1).All(c => c.ActualWidth >= c.MinWidth - 0.5);
                Check($"A1 寬 {w}", ok, string.Join("、", cols));
            }
            window.Width = 1080; Idle();

            Page("StatsNav");
            var msg = E<TextBlock>("GrowthMessage").Text;
            Check("A6", msg.Contains("讀了 ") , $"比較句：「{msg}」（今天 {today:M/d}）");
            Render("A6_stats.png");

            Page("SettingsNav");
            var rem = E<FrameworkElement>("ReminderEnabled");
            Check("A7", FindAncestor<StackPanel>(rem, "SettingsPage") != null, "每日提醒在設定頁內");
            Render("A7_settings.png");
            Page("AchievementsNav"); Render("achievements.png");

            // ===== 第二輪：待實測項目 =====
            // A6 少讀
            Page("StatsNav");
            Invoke("SetStatsPeriod", E<Wpf.Ui.Controls.Button>("StatsWeek"));
            var gm = E<TextBlock>("GrowthMessage"); var gb = (Border)FindAncestor<Border>(gm);
            Check("A6 少讀", gm.Text.Contains("少讀了 ") && gm.IsVisible, $"本週比較句：「{gm.Text}」，可見={gm.IsVisible}，底色={(gb?.Background as SolidColorBrush)?.Color}");
            Render("T_A6_week_decrease.png");
            var empty = E<FrameworkElement>("StatsEmpty");
            Check("A17", empty.IsVisible && E<TextBlock>("StatsEmptyMessage").Text.Length > 0, $"本週無紀錄空狀態可見={empty.IsVisible}，文字=「{E<TextBlock>("StatsEmptyMessage").Text}」");

            // 時間選擇器鍵盤
            Page("LogsNav");
            Invoke("CancelLogEdit");
            Choose("第三本");
            var popup = E<System.Windows.Controls.Primitives.Popup>("TimePickerPopup");
            KeyEventArgs K(Key k) => new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, k) { RoutedEvent = Keyboard.KeyDownEvent };
            void KeyDown(Key k) { typeof(MainWindow).GetMethod("TimePickerKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [popup, K(k)]); Idle(); }
            Invoke("OpenTimePicker", E<Wpf.Ui.Controls.Button>("PickStart"));
            var opened = popup.IsOpen;
            KeyDown(Key.Escape);
            var escClosed = !popup.IsOpen && E<TextBox>("Started").Text == "";
            Invoke("OpenTimePicker", E<Wpf.Ui.Controls.Button>("PickStart"));
            E<ListBox>("TimeHours").SelectedIndex = 7; E<ListBox>("TimeMinutes").SelectedIndex = 5; Idle();
            KeyDown(Key.Enter);
            Check("時間選擇器 Esc/Enter", opened && escClosed && !popup.IsOpen && E<TextBox>("Started").Text == "07:05",
                $"開啟={opened}，Esc 關閉且不填入={escClosed}，Enter 後開始時間=「{E<TextBox>("Started").Text}」");
            Invoke("CancelLogEdit");

            // Excel 被鎖住
            var xlsx = Path.Combine(AppContext.BaseDirectory, "ReadingRecord.xlsx");
            Choose("短書");
            E<DatePicker>("LogDate").SelectedDate = today;
            E<TextBox>("FirstPage").Text = "71"; E<TextBox>("LastPage").Text = "75"; E<TextBox>("Notes").Text = "鎖檔測試"; Idle();
            var countBefore = E<DataGrid>("LogList").Items.Count;
            using (new FileStream(xlsx, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Invoke("SaveLog");
                var errVis = E<UIElement>("ErrorBanner").IsVisible;
                Check("Excel 鎖住時存檔", errVis && E<TextBox>("LastPage").Text == "75" && E<TextBox>("Notes").Text == "鎖檔測試",
                    $"錯誤條可見={errVis}，錯誤文字=「{Err()}」，表單保留結束頁=「{E<TextBox>("LastPage").Text}」、心得=「{E<TextBox>("Notes").Text}」，狀態列=「{E<TextBlock>("WorkbookStatus").Text}」");
                Render("T_excel_locked.png");
                var em = Err();
                Check("A12", em.Contains("存檔失敗") && !System.Text.RegularExpressions.Regex.IsMatch(em, @"[A-Za-z]:\\|process|file"), $"錯誤文字=「{em}」");
                Check("A18", em.Contains("Excel") && !em.Contains("活頁簿") && !em.Contains("試算表"), $"錯誤文字=「{em}」");
            }
            Invoke("SaveLog");
            Check("解鎖後重存", E<DataGrid>("LogList").Items.Count == countBefore + 1, $"重存後筆數 {countBefore}→{E<DataGrid>("LogList").Items.Count}，錯誤條仍可見={E<UIElement>("ErrorBanner").IsVisible}，狀態=「{Status()}」");
            Render("T_after_unlock_save.png");
            Check("A13", !E<UIElement>("ErrorBanner").IsVisible, $"重存成功後錯誤條可見={E<UIElement>("ErrorBanner").IsVisible}");

            // 草稿還原
            Invoke("CancelLogEdit");
            Choose("第三本");
            E<TextBox>("LastPage").Text = "30"; E<TextBox>("Notes").Text = "草稿測試"; Idle();
            window.Close(); Idle();
            var draftFile = File.Exists(Path.Combine(AppContext.BaseDirectory, "ReadingRecord.draft.json"));
            window = new MainWindow { Opacity = 0, ShowInTaskbar = false };
            window.Show(); Idle();
            var bannerVis = E<UIElement>("DraftBanner").IsVisible; var editorOn = E<UIElement>("LogEditor").IsEnabled;
            Render("T_draft_banner.png");
            var ds = E<TextBlock>("DraftSummary").Text;
            var inLogs = FindAncestor<FrameworkElement>(E<FrameworkElement>("DraftBanner"), "LogsPage") != null;
            Check("A14", ds.Contains("《第三本》") && ds.Contains("30") && inLogs, $"草稿提示=「{ds}」，位於閱讀紀錄頁={inLogs}");
            Invoke("AcceptDraft");
            Check("草稿還原", draftFile && bannerVis && !editorOn && E<TextBox>("LastPage").Text == "30" && E<TextBox>("Notes").Text == "草稿測試",
                $"關閉時存草稿={draftFile}，重開後提示條={bannerVis}，表單鎖定={!editorOn}；還原後結束頁=「{E<TextBox>("LastPage").Text}」、心得=「{E<TextBox>("Notes").Text}」，狀態=「{Status()}」");
            Render("T_draft_restored.png");

            // 提醒彈窗
            Invoke("ShowCompanion");
            var comp = (Window)typeof(MainWindow).GetField("companion", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window);
            if (comp != null)
            {
                comp.UpdateLayout();
                var ce = (FrameworkElement)comp.Content;
                var cb = new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(ce.ActualWidth)), Math.Max(1,(int)Math.Ceiling(ce.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
                cb.Render(ce); var cp = new PngBitmapEncoder(); cp.Frames.Add(BitmapFrame.Create(cb));
                using (var o = File.Create(Path.Combine(outDir, "T_companion.png"))) cp.Save(o);
                Check("提醒彈窗", comp.IsVisible, $"彈窗顯示={comp.IsVisible}，大小={ce.ActualWidth:F0}×{ce.ActualHeight:F0}");
                comp.Close();
            }
            else Check("提醒彈窗", false, "沒有開出彈窗");

            // 最小視窗 850×560
            foreach (var (nav, name) in new[] { ("BooksNav","books"), ("LogsNav","logs"), ("ChartNav","chart"), ("StatsNav","stats"), ("AchievementsNav","achievements"), ("SettingsNav","settings") })
            { Page(nav); Render($"T_min_{name}.png", 850, 560); }
            bool Reachable(string nav, string btn, out string info)
            {
                Page(nav); window.Width = 850; window.Height = 560; Idle();
                var root = (FrameworkElement)window.Content; root.UpdateLayout();
                var b = E<FrameworkElement>(btn);
                var bottom = b.TransformToAncestor(root).Transform(new Point(0, b.ActualHeight)).Y;
                var sv = FindAncestor<ScrollViewer>(b);
                var svBottom = sv == null ? double.MaxValue : sv.TransformToAncestor(root).Transform(new Point(0, sv.ViewportHeight)).Y;
                var ok = b.IsVisible && bottom <= Math.Min(root.ActualHeight, svBottom) + 0.5 && (sv == null || sv.VerticalOffset == 0);
                info = $"{btn} 底部 y={bottom:F0}，視窗內容高={root.ActualHeight:F0}，所在捲動區底={(sv == null ? "無" : svBottom.ToString("F0"))}";
                return ok;
            }
            Check("A15 閱讀紀錄", Reachable("LogsNav", "SaveLogButton", out var i1), i1);
            Check("A15 書庫", Reachable("BooksNav", "SaveBookButton", out var i2), i2);
            Page("BooksNav"); Idle();
            var bt = E<DataGrid>("BookList").Columns.OfType<DataGridTextColumn>().First(c => (c.Header?.ToString() ?? "") == "書名");
            var btTrim = bt.ElementStyle?.Setters.OfType<Setter>().Any(st => st.Property == TextBlock.TextTrimmingProperty) ?? false;
            Page("LogsNav"); Idle();
            var lc = E<DataGrid>("LogList").Columns.Select(c => $"{c.Header}={c.ActualWidth:F0}").ToList();
            var minCol = E<DataGrid>("LogList").Columns.First(c => (c.Header?.ToString() ?? "") == "分鐘").ActualWidth;
            Check("A16", btTrim && minCol >= 44, $"書庫書名省略號={btTrim}；850 寬最近紀錄欄寬：{string.Join("、", lc)}");
            foreach (var (nav, name) in new[] { ("BooksNav","books"), ("LogsNav","logs"), ("StatsNav","stats") })
            { Page(nav); Render($"T_min_{name}.png", 850, 560); }
            window.Close();
        }
        catch (Exception ex) { results.Add("ERROR｜" + ex); }
        File.WriteAllLines(Path.Combine(outDir, "results.txt"), results);
        return 0;
    }
    static T FindAncestor<T>(DependencyObject d, string name = null) where T : FrameworkElement
    {
        for (var p = VisualTreeHelper.GetParent(d); p != null; p = VisualTreeHelper.GetParent(p))
            if (p is T t && (name == null || t.Name == name)) return t;
        return null;
    }
}
