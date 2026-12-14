using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using ClosedXML.Excel;

namespace ReadingRecord;

internal sealed record Book(string Id, string Title, string Author, string Category, int? TotalPages, string Isbn)
{
    public string Choice => string.IsNullOrWhiteSpace(Author) ? Title : $"{Title} ／ {Author}";
}

internal sealed record Reading(string Id, string BookId, DateTime Date, int? StartPage, int? EndPage,
    TimeSpan? Started, TimeSpan? Finished, int? Minutes, string Notes);

internal sealed record Library(List<Book> Books, List<Reading> Readings);

internal sealed class WorkbookChangedException : IOException;

internal sealed class WorkbookStore(string path)
{
    private const string BooksSheet = "書庫";
    private const string ReadingsSheet = "閱讀紀錄";
    private static readonly string[] BookHeaders = ["書籍 ID", "書名", "作者", "分類", "總頁數", "ISBN"];
    private static readonly string[] ReadingHeaders =
        ["紀錄 ID", "書籍 ID", "書名", "閱讀日期", "起始頁", "結束頁", "開始時間", "結束時間", "閱讀分鐘", "心得"];
    private byte[]? revision;

    public Library Load()
    {
        revision = Fingerprint();
        if (revision is null) return new Library([], []);

        using var workbook = new XLWorkbook(path);
        var hasBooks = workbook.Worksheets.TryGetWorksheet(BooksSheet, out var books);
        var hasReadings = workbook.Worksheets.TryGetWorksheet(ReadingsSheet, out var readings);
        if (!hasBooks && !hasReadings && workbook.Worksheets.All(sheet => sheet.LastCellUsed() is null))
            return new Library([], []);
        if (!hasBooks || !hasReadings) throw new InvalidDataException("Excel 必須包含「書庫」與「閱讀紀錄」兩張表。");

        ValidateHeaders(books!, BookHeaders);
        ValidateHeaders(readings!, ReadingHeaders);
        var bookList = Rows(books!).Select(row => new Book(Text(row, 1), Text(row, 2), Text(row, 3),
            Text(row, 4), Number(row, 5), Text(row, 6))).ToList();
        var readingList = Rows(readings!).Select(row => new Reading(Text(row, 1), Text(row, 2),
            row.Cell(4).GetDateTime().Date, Number(row, 5), Number(row, 6), Time(row, 7), Time(row, 8),
            Number(row, 9), Text(row, 10))).ToList();
        var ids = bookList.Select(book => book.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Count != bookList.Count || bookList.Any(book => book.Id.Length == 0 || book.Title.Length == 0) ||
            readingList.Select(item => item.Id).Distinct().Count() != readingList.Count ||
            readingList.Any(item => item.Id.Length == 0 || !ids.Contains(item.BookId)))
            throw new InvalidDataException("Excel 有缺少或重複的識別碼，或閱讀紀錄對不到書庫中的書籍。");
        return new Library(bookList, readingList);
    }

    public void Save(Library data)
    {
        EnsureUnchanged();
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".reading-{Guid.NewGuid():N}.xlsx");
        try
        {
            using (var workbook = revision is null ? new XLWorkbook() : new XLWorkbook(path))
            {
                if (!workbook.Worksheets.TryGetWorksheet(BooksSheet, out var books))
                {
                    var initialSheet = workbook.Worksheets.Count == 1 ? workbook.Worksheets.First() : null;
                    if (initialSheet is not null && initialSheet.LastCellUsed() is null)
                    {
                        books = initialSheet;
                        books.Name = BooksSheet;
                    }
                    else books = workbook.AddWorksheet(BooksSheet);
                    Prepare(books, BookHeaders, [36, 34, 22, 17, 12, 20]);
                }
                if (!workbook.Worksheets.TryGetWorksheet(ReadingsSheet, out var readings))
                    Prepare(readings = workbook.AddWorksheet(ReadingsSheet), ReadingHeaders, [36, 36, 32, 15, 10, 10, 13, 13, 13, 48]);
                var titles = data.Books.ToDictionary(book => book.Id, book => book.Title);
                for (var index = 0; index < data.Books.Count; index++)
                {
                    var book = data.Books[index];
                    var row = books.Row(index + 2);
                    row.Cell(1).Value = book.Id;
                    row.Cell(2).Value = book.Title;
                    row.Cell(3).Value = book.Author;
                    row.Cell(4).Value = book.Category;
                    SetNumber(row.Cell(5), book.TotalPages);
                    row.Cell(6).Value = book.Isbn;
                }
                for (var index = 0; index < data.Readings.Count; index++)
                {
                    var item = data.Readings[index];
                    var row = readings.Row(index + 2);
                    row.Cell(1).Value = item.Id;
                    row.Cell(2).Value = item.BookId;
                    row.Cell(3).Value = titles[item.BookId];
                    row.Cell(4).Value = item.Date.Date;
                    row.Cell(4).Style.DateFormat.Format = "yyyy-mm-dd";
                    SetNumber(row.Cell(5), item.StartPage);
                    SetNumber(row.Cell(6), item.EndPage);
                    SetTime(row.Cell(7), item.Started);
                    SetTime(row.Cell(8), item.Finished);
                    SetNumber(row.Cell(9), item.Minutes);
                    row.Cell(10).Value = item.Notes;
                }
                books.Range(1, 1, data.Books.Count + 1, BookHeaders.Length).SetAutoFilter();
                readings.Range(1, 1, data.Readings.Count + 1, ReadingHeaders.Length).SetAutoFilter();
                workbook.SaveAs(temporary);
            }
            EnsureUnchanged();
            var candidate = Fingerprint(temporary);
            if (revision is null) File.Move(temporary, path);
            else
            {
                var directory = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(path)!, "backups"));
                File.Replace(temporary, path, Path.Combine(directory.FullName, "ReadingRecord.previous.xlsx"));
            }
            revision = candidate;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private void EnsureUnchanged()
    {
        var current = Fingerprint();
        if ((revision is null) != (current is null) ||
            (revision is not null && current is not null && !revision.SequenceEqual(current)))
            throw new WorkbookChangedException();
    }

    private byte[]? Fingerprint() => File.Exists(path) ? Fingerprint(path) : null;

    private static byte[] Fingerprint(string file)
    {
        using var stream = File.OpenRead(file);
        return SHA256.HashData(stream);
    }

    private static IXLWorksheet Prepare(IXLWorksheet sheet, string[] headers, int[] widths)
    {
        for (var index = 0; index < headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = headers[index];
            sheet.Column(index + 1).Width = widths[index];
        }
        var header = sheet.Range(1, 1, 1, headers.Length);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#216249");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        sheet.Row(1).Height = 23;
        sheet.SheetView.FreezeRows(1);
        return sheet;
    }

    private static void ValidateHeaders(IXLWorksheet sheet, string[] headers)
    {
        if (!headers.Select((header, i) => header == sheet.Cell(1, i + 1).GetString()).All(match => match))
            throw new InvalidDataException($"「{sheet.Name}」的欄位與程式格式不符。");
    }

    private static IEnumerable<IXLRow> Rows(IXLWorksheet sheet) => sheet.RowsUsed().Where(row => row.RowNumber() > 1);
    private static string Text(IXLRow row, int col) => row.Cell(col).GetString();
    private static int? Number(IXLRow row, int col) => row.Cell(col).IsEmpty() ? null : row.Cell(col).GetValue<int>();
    private static TimeSpan? Time(IXLRow row, int col) => row.Cell(col).IsEmpty() ? null :
        row.Cell(col).TryGetValue<TimeSpan>(out var value) ? value :
        TimeSpan.Parse(Text(row, col), CultureInfo.InvariantCulture);

    private static void SetNumber(IXLCell cell, int? value)
    {
        if (value is { } number) cell.Value = number;
        else cell.Clear(XLClearOptions.Contents);
    }

    private static void SetTime(IXLCell cell, TimeSpan? value)
    {
        if (value is not { } time)
        {
            cell.Clear(XLClearOptions.Contents);
            return;
        }
        cell.Value = time;
        cell.Style.DateFormat.Format = "hh:mm";
    }
}
