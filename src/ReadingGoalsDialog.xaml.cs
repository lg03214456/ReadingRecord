using System.Windows;
using System.Windows.Controls;

namespace ReadingRecord;

public partial class ReadingGoalsDialog : Window
{
    internal ReadingGoals? Goals { get; private set; }

    internal ReadingGoalsDialog(ReadingGoals goals)
    {
        InitializeComponent();
        ShowGoals(goals);
        Loaded += (_, _) =>
        {
            DailyMinutesField.Focus();
            DailyMinutesField.SelectAll();
        };
    }

    private void ShowGoals(ReadingGoals goals)
    {
        DailyMinutesField.Text = goals.DailyMinutes.ToString();
        WeeklyDaysField.Text = goals.WeeklyDays.ToString();
        Validate();
    }

    private void FieldsChanged(object sender, TextChangedEventArgs e)
    {
        if (ConfirmGoals is not null) Validate();
    }

    private void Validate()
    {
        var daily = int.TryParse(DailyMinutesField.Text, out var minutes) ? minutes : 0;
        var weekly = int.TryParse(WeeklyDaysField.Text, out var days) ? days : 0;
        var candidate = new ReadingGoals(daily, weekly);
        Goals = candidate.IsValid ? candidate : null;
        ConfirmGoals.IsEnabled = Goals is not null;
        ValidationText.Text = Goals is null ? "請輸入範圍內的整數。" : "";
    }

    private void Reset(object sender, RoutedEventArgs e) => ShowGoals(ReadingGoals.Default);

    private void Save(object sender, RoutedEventArgs e)
    {
        if (Goals is not null) DialogResult = true;
    }
}
