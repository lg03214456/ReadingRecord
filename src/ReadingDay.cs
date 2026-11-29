namespace ReadingRecord;

internal sealed record ReadingDay(string BookId, DateTime Date, int? Minutes, decimal Pages)
{
    public static bool IsOvernight(TimeSpan? started, TimeSpan? finished) =>
        started is { } from && finished is { } to && to < from;

    public static DateTime EndDate(DateTime startDate, TimeSpan? started, TimeSpan? finished) =>
        IsOvernight(started, finished) ? startDate.Date.AddDays(1) : startDate.Date;

    public static decimal PagesInRange(int? start, int? end) =>
        start is int first && end is int last && first > 0 && last >= first ? (long)last - first + 1 : 0;

    public static IEnumerable<ReadingDay> Split(Reading entry)
    {
        var day = entry.Date.Date;
        var pages = PagesInRange(entry.StartPage, entry.EndPage);
        if (!IsOvernight(entry.Started, entry.Finished))
        {
            yield return new ReadingDay(entry.BookId, day, entry.Minutes, pages);
            yield break;
        }

        var beforeMidnight = (int)(TimeSpan.FromDays(1) - entry.Started!.Value).TotalMinutes;
        var afterMidnight = (int)entry.Finished!.Value.TotalMinutes;
        var pagesBefore = pages * beforeMidnight / (beforeMidnight + afterMidnight);
        yield return new ReadingDay(entry.BookId, day, beforeMidnight, pagesBefore);
        if (afterMidnight > 0)
            yield return new ReadingDay(entry.BookId, day.AddDays(1), afterMidnight, pages - pagesBefore);
    }
}
