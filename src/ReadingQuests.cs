namespace ReadingRecord;

internal sealed record ReadingQuests(long TodayMinutes, int WeekDays)
{
    public const int DailyTarget = 10;
    public const int WeeklyTarget = 3;

    public bool DailyComplete => TodayMinutes >= DailyTarget;
    public bool WeeklyComplete => WeekDays >= WeeklyTarget;

    public static ReadingQuests Calculate(IEnumerable<ReadingDay> segments, DateTime today)
    {
        today = today.Date;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var week = segments.Where(item => item.Date >= monday && item.Date <= today).ToList();
        return new ReadingQuests(week.Where(item => item.Date == today).Sum(item => (long)(item.Minutes ?? 0)),
            week.Select(item => item.Date).Distinct().Count());
    }
}
