namespace ReadingRecord;

internal enum ReadingGoal { Minutes, Days }

internal sealed record ReadingMilestone(ReadingGoal Goal, int Target, int Points)
{
    public string Label => Goal == ReadingGoal.Minutes ? $"{Target:N0} 分鐘" : $"{Target:N0} 天";
}

internal sealed record ReadingReward(ReadingMilestone Milestone, DateTime? EarnedDate);

internal sealed record ReadingAchievements(
    IReadOnlySet<DateTime> Dates, long TotalMinutes, int CurrentStreak, int LongestStreak, IReadOnlyList<ReadingReward> Rewards)
{
    private static readonly ReadingMilestone[] Milestones =
    [
        new(ReadingGoal.Minutes, 60, 10), new(ReadingGoal.Minutes, 300, 25),
        new(ReadingGoal.Minutes, 900, 50), new(ReadingGoal.Minutes, 1800, 100),
        new(ReadingGoal.Days, 3, 10), new(ReadingGoal.Days, 7, 25),
        new(ReadingGoal.Days, 14, 50), new(ReadingGoal.Days, 30, 100)
    ];

    public int TotalDays => Dates.Count;
    public int Points => Rewards.Where(reward => reward.EarnedDate.HasValue).Sum(reward => reward.Milestone.Points);

    public static ReadingAchievements Calculate(IEnumerable<ReadingDay> segments, DateTime today)
    {
        today = today.Date;
        var days = segments.Where(day => day.Date <= today)
            .GroupBy(day => day.Date)
            .OrderBy(group => group.Key);
        var dates = new HashSet<DateTime>();
        var earned = new Dictionary<ReadingMilestone, DateTime>();
        DateTime? previous = null;
        var streak = 0;
        var longest = 0;
        long minutes = 0;
        foreach (var day in days)
        {
            dates.Add(day.Key);
            minutes += day.Sum(segment => (long)(segment.Minutes ?? 0));
            streak = previous is { } date && (day.Key - date).Days == 1 ? streak + 1 : 1;
            longest = Math.Max(longest, streak);
            previous = day.Key;
            foreach (var milestone in Milestones)
            {
                if ((milestone.Goal == ReadingGoal.Minutes ? minutes : dates.Count) >= milestone.Target)
                    earned.TryAdd(milestone, day.Key);
            }
        }
        var current = previous is { } last && (today - last).Days <= 1 ? streak : 0;
        return new ReadingAchievements(dates, minutes, current, longest,
            Milestones.Select(milestone => new ReadingReward(milestone,
                earned.TryGetValue(milestone, out var date) ? date : null)).ToArray());
    }
}
