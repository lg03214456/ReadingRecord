using System.Windows;

namespace ReadingRecord;

public partial class ReadingCompanion : Window
{
    internal ReadingCompanion(string message, Action openReading)
    {
        InitializeComponent();
        MessageText.Text = message;
        open = openReading;
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width - 16;
        Top = Math.Max(area.Top, area.Bottom - 125);
    }

    private readonly Action open;

    private void OpenReading(object sender, RoutedEventArgs e)
    {
        open();
        Close();
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();
}
