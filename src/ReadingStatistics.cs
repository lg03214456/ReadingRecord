namespace ReadingRecord;

internal sealed record DailyReading(DateTime Date, long Minutes, long CumulativeMinutes, decimal Pages, decimal CumulativePages);

internal sealed record ReadingStatistics(
    DateTime From, DateTime Through, int ActiveDays, long TotalMinutes,
    long LifetimeMinutes, decimal TotalPages, decimal LifetimePages, int UntimedSessions,
    long MinutesChange, decimal PagesChange, int ComparisonDays, IReadOnlyList<DailyReading> Days)
{
    private static readonly (int Minutes, string Name)[] Levels =
        [(0, "起步"), (60, "養成"), (300, "穩定"), (900, "深耕"), (1800, "持續精進")];

    public int LevelIndex => Array.FindLastIndex(Levels, level => LifetimeMinutes >= level.Minutes);
    public string LevelName => Levels[LevelIndex].Name;
    public int LevelFloor => Levels[LevelIndex].Minutes;
    public int? NextLevel => LevelIndex + 1 < Levels.Length ? Levels[LevelIndex + 1].Minutes : null;
    public static string LevelGuide => string.Join("　·　", Levels.Select((level, index) =>
        $"Lv.{index + 1} {level.Name} {level.Minutes / 60} 小時"));

    public static ReadingStatistics Calculate(IEnumerable<ReadingDay> segments, DateTime through, bool weekly)
    {
        through = through.Date;
        var from = weekly ? through.AddDays(-(((int)through.DayOfWeek + 6) % 7)) :
            new DateTime(through.Year, through.Month, 1);
        var previousFrom = weekly ? from.AddDays(-7) : from.AddMonths(-1);
        var comparisonDays = Math.Min((through - from).Days + 1, (from - previousFrom).Days);
        var currentCutoff = from.AddDays(comparisonDays);
        var previousCutoff = previousFrom.AddDays(comparisonDays);
        var recorded = segments.Where(segment => segment.Date <= through).ToList();
        var inPeriod = recorded.Where(segment => segment.Date >= from).ToList();
        var currentMatched = inPeriod.Where(segment => segment.Date < currentCutoff).ToList();
        var previousMatched = recorded.Where(segment => segment.Date >= previousFrom && segment.Date < previousCutoff).ToList();
        var byDay = inPeriod.ToLookup(segment => segment.Date);
        var days = new List<DailyReading>();
        long runningMinutes = 0;
        decimal runningPages = 0;
        for (var day = from; day <= through; day = day.AddDays(1))
        {
            var minutes = Minutes(byDay[day]);
            var pages = Pages(byDay[day]);
            runningMinutes += minutes;
            runningPages += pages;
            days.Add(new DailyReading(day, minutes, runningMinutes, pages, runningPages));
        }
        return new ReadingStatistics(from, through, byDay.Count, runningMinutes, Minutes(recorded), runningPages,
            Pages(recorded), inPeriod.Count(segment => segment.Minutes is null),
            Minutes(currentMatched) - Minutes(previousMatched), Pages(currentMatched) - Pages(previousMatched), comparisonDays, days);
    }

    private static long Minutes(IEnumerable<ReadingDay> days) => days.Sum(day => (long)(day.Minutes ?? 0));
    private static decimal Pages(IEnumerable<ReadingDay> days) => days.Sum(day => day.Pages);
}
