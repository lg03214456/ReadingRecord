namespace ReadingRecord;

internal sealed record ReadingGoals(int DailyMinutes, int WeeklyDays)
{
    public static ReadingGoals Default { get; } = new(10, 3);
    public bool IsValid => DailyMinutes is >= 1 and <= 1440 && WeeklyDays is >= 1 and <= 7;
}

internal sealed record ReadingQuests(long TodayMinutes, int WeekDays, ReadingGoals Goals)
{
    public bool DailyComplete => TodayMinutes >= Goals.DailyMinutes;
    public bool WeeklyComplete => WeekDays >= Goals.WeeklyDays;

    public static ReadingQuests Calculate(IEnumerable<ReadingDay> segments, DateTime today, ReadingGoals goals)
    {
        today = today.Date;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var week = segments.Where(item => item.Date >= monday && item.Date <= today).ToList();
        return new ReadingQuests(week.Where(item => item.Date == today).Sum(item => (long)(item.Minutes ?? 0)),
            week.Select(item => item.Date).Distinct().Count(), goals);
    }
}
