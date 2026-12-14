namespace ReadingRecord;

internal sealed record ReadingDraft(string? BookId, string? LogId, DateTime? Date,
    string FirstPage, string LastPage, string Started, string Finished, string Notes);

internal sealed record ReminderSettings(bool Enabled, int MinutesAfterMidnight, DateTime? LastShown, bool MinimizeOnClose = false)
{
    public static ReminderSettings Default { get; } = new(false, 20 * 60, null);
}
