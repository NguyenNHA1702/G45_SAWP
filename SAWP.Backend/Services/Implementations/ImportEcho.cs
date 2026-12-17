using Core.DTOs;

namespace Services.Implementations;

/// <summary>
/// Keeps the preview answers of the imports small: a long value is quoted shortened in the messages about it.
///
/// A preview sends every row back with its messages, and a message quotes the value it is about twice (as its value and
/// inside its text). (The rows' older error list repeated the texts; it is no longer sent.) A file of 5,000 rows with long values in every cell gave an
/// answer of 118 MB (limit test of 17/12/2026), too much for a browser. The row's own fields stay complete: the marked
/// file to download is built from them and keeps every value as typed (IMP-R04). Only the messages quote a long value
/// shortened (a marked value, see <see cref="ImportText"/>, keeps its key at the right place): its first <see cref="KeptStart"/> characters, "…", and its last
/// <see cref="KeptEnd"/>.
/// </summary>
public static class ImportEcho
{
    /// <summary>A value longer than this is quoted shortened. The longest valid name has 100 characters.</summary>
    public const int LongValueLength = 100;

    // What a shortened value keeps: its start and its end, around the gap mark
    private const int KeptStart = 40;
    private const int KeptEnd = 20;
    private const string GapMark = "…";

    /// <summary>The value as quoted in a message: the value itself, or its start and end around "…" when it is long.</summary>
    public static string Shorten(string value)
    {
        if (value.Length <= LongValueLength)
        {
            return value;
        }
        return value.Substring(0, KeptStart) + GapMark + value.Substring(value.Length - KeptEnd);
    }

    /// <summary>Shortens the long values quoted in the messages of each student row.</summary>
    public static void ShortenMessages(IEnumerable<ImportStudentRowDto> rows)
    {
        foreach (var row in rows)
        {
            var longValues = LongValuesOf(new[]
            {
                row.StudentCode, row.FullName, row.DateOfBirth, row.Gender, row.GuardianName, row.GuardianPhone,
                row.GuardianEmail, row.Relationship, row.ResidentialArea,
            }, row.Messages);
            ShortenIn(row.Messages, longValues);
        }
    }

    /// <summary>Shortens the long values quoted in the messages of each staff row.</summary>
    public static void ShortenMessages(IEnumerable<StaffImportRowDto> rows)
    {
        foreach (var row in rows)
        {
            var longValues = LongValuesOf(new[]
            {
                row.FullName, row.Email, row.PhoneNumber, row.Role, row.StaffCode, row.Position, row.Department,
            }, row.Messages);
            ShortenIn(row.Messages, longValues);
        }
    }

    /// <summary>Shortens the long values quoted in the messages of the class import's rows.</summary>
    public static void ShortenMessages(ClassImportPreviewDto preview)
    {
        foreach (var row in preview.Classes)
        {
            var longValues = LongValuesOf(new[] { row.ClassName, row.Grade, row.HomeroomTeacherCode }, row.Messages);
            ShortenIn(row.Messages, longValues);
        }
        foreach (var row in preview.Students)
        {
            var longValues = LongValuesOf(new[] { row.StudentCode, row.FullName, row.ClassName }, row.Messages);
            ShortenIn(row.Messages, longValues);
        }
    }

    /// <summary>The long values of a row: its long cells and the long values its messages are about, longest first.</summary>
    private static List<string> LongValuesOf(IEnumerable<string?> cells, IEnumerable<ImportMessageDto> messages)
    {
        var found = new List<string>();
        foreach (var cell in cells)
        {
            if (cell != null && cell.Length > LongValueLength && !found.Contains(cell))
            {
                found.Add(cell);
            }
        }
        foreach (var message in messages)
        {
            var value = message.Value;
            if (value != null && value.Length > LongValueLength && !found.Contains(value))
            {
                found.Add(value);
            }
        }
        // Longest first, so a long value that contains a shorter one is replaced whole
        found.Sort((a, b) => b.Length.CompareTo(a.Length));
        return found;
    }

    private static void ShortenIn(List<ImportMessageDto> messages, List<string> longValues)
    {
        foreach (var message in messages)
        {
            if (message.Keys != null && message.Keys.Count > 0)
            {
                // The values are marked: shorten each long one in place and move the keys after it
                ShortenKeys(message);
            }
            else if (longValues.Count > 0)
            {
                // A text without marks (a text shared with the forms): replace the row's long values wherever they are
                message.Text = Replace(message.Text, longValues);
            }
            if (message.Value != null)
            {
                message.Value = Shorten(message.Value);
            }
        }
    }

    /// <summary>Shortens every long marked value of the message's text, keeping the positions of its keys right.</summary>
    private static void ShortenKeys(ImportMessageDto message)
    {
        var keys = message.Keys!;
        keys.Sort((a, b) => a.Start.CompareTo(b.Start));
        var text = message.Text;
        var built = new System.Text.StringBuilder(text.Length);
        var newKeys = new List<ImportTextKey>();
        var copiedUpTo = 0;
        foreach (var key in keys)
        {
            // Keys that overlap or point outside the text are left out rather than guessed
            if (key.Start < copiedUpTo || key.Start + key.Length > text.Length)
            {
                continue;
            }
            built.Append(text, copiedUpTo, key.Start - copiedUpTo);
            var value = Shorten(text.Substring(key.Start, key.Length));
            newKeys.Add(new ImportTextKey { Start = built.Length, Length = value.Length });
            built.Append(value);
            copiedUpTo = key.Start + key.Length;
        }
        built.Append(text, copiedUpTo, text.Length - copiedUpTo);
        message.Text = built.ToString();
        message.Keys = newKeys;
    }

    /// <summary>The text with every long value in it replaced by its shortened form.</summary>
    private static string Replace(string text, List<string> longValues)
    {
        var result = text;
        foreach (var value in longValues)
        {
            result = result.Replace(value, Shorten(value), StringComparison.Ordinal);
        }
        return result;
    }
}
