using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace ReadingRecord;

public partial class FinishReadingDialog : Window
{
    private readonly Func<string, Reading> read;
    internal Reading? Record { get; private set; }
    internal string EndPageText => EndPageField.Text;

    internal FinishReadingDialog(string title, string endPage, Func<string, Reading> read)
    {
        this.read = read;
        InitializeComponent();
        BookLabel.Text = title;
        EndPageField.Text = endPage;
        RefreshSummary();
        Loaded += (_, _) => EndPageField.Focus();
    }

    private void EndPageChanged(object sender, TextChangedEventArgs e)
    {
        if (SummaryText is not null && ConfirmSave is not null) RefreshSummary();
    }

    private void RefreshSummary()
    {
        try
        {
            var record = read(EndPageField.Text);
            Record = record;
            var end = ReadingDay.EndDate(record.Date, record.Started, record.Finished);
            var lines = new List<string>
            {
                $"開始 {record.Date:yyyy/MM/dd} {Clock(record.Started)}",
                $"結束 {end:yyyy/MM/dd} {Clock(record.Finished)}",
                $"閱讀時長 {record.Minutes:N0} 分鐘"
            };
            if (end != record.Date)
            {
                lines.AddRange(ReadingDay.Split(record).Select(day =>
                    $"{day.Date:MM/dd}  {day.Minutes} 分鐘" + (day.Pages > 0 ? $"、{day.Pages:#,0.##} 頁" : "")));
            }
            SummaryText.Text = string.Join("\n", lines);
            ErrorText.Text = "";
        }
        catch (FormatException error)
        {
            Record = null;
            SummaryText.Text = "";
            ErrorText.Text = error.Message;
        }
        ConfirmSave.IsEnabled = Record is not null;
    }

    private static string Clock(TimeSpan? time) => time?.ToString(@"hh\:mm", CultureInfo.InvariantCulture) ?? "";
    private void Confirm(object sender, RoutedEventArgs e)
    {
        if (Record is not null) DialogResult = true;
    }
}
