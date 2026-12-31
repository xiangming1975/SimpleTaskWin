using System.Text.RegularExpressions;

namespace SimpleTaskWin;

/// <summary>
/// One todo.txt line. Syntax (Simpletask compatible):
///   x YYYY-MM-DD [YYYY-MM-DD] (A) body due:YYYY-MM-DD t:YYYY-MM-DD rec:1w h:1 @context +project key:value
/// Raw text is preserved byte-exact; all edits are offset-based string surgery on Raw.
/// </summary>
public partial class TodoTask
{
    public string Raw { get; set; }

    [GeneratedRegex(@"\b[dD][uU][eE]:(\d{4}-\d{2}-\d{2})")]
    private static partial Regex RxDue();

    [GeneratedRegex(@"(?:^|\s)[tT]:(\d{4}-\d{2}-\d{2})")]
    private static partial Regex RxThreshold();

    [GeneratedRegex(@"\b[rR][eE][cE]:((\+?)\d*[dDwWmMyYbB])\b")]
    private static partial Regex RxRec();

    [GeneratedRegex(@"(?:^|\s)[hH]:([01])\b")]
    private static partial Regex RxHidden();

    [GeneratedRegex(@"(?:^|\s)[uU][uU][iI][dD]:([0-9a-fA-F-]{36})")]
    private static partial Regex RxUuid();

    public TodoTask(string raw) { Raw = raw ?? ""; }

    public string? Uuid { get { var m = RxUuid().Match(Raw); return m.Success ? m.Groups[1].Value : null; } }

    /// <summary>Remove the uuid: token for display/edit (token plus its leading space).</summary>
    public static string StripUuid(string raw)
    {
        var m = RxUuid().Match(raw);
        if (!m.Success) return raw;
        int start = m.Value[0] == ' ' ? m.Index : m.Index + m.Length;
        int end = m.Value[0] == ' ' ? m.Index + m.Length : m.Index;
        return raw.Remove(start, end - start).TrimEnd();
    }

    /// <summary>Set or replace the uuid: token (kept at the very end of the line).</summary>
    public static string WithUuid(string raw, string uuid)
    {
        return StripUuid(raw).TrimEnd() + " uuid:" + uuid;
    }

    public static string NewUuid() => Guid.NewGuid().ToString("D");

    public static string TodayStr => DateTime.Now.ToString("yyyy-MM-dd");

    // ---------- header parsing ----------

    /// <summary>Parsed leading fields of a todo.txt line, with char offsets into Raw for edits.</summary>
    public struct Header
    {
        public bool Completed;
        public string? CompletionDate, CreatedDate;
        public string Prio;                    // "" when none, single uppercase letter otherwise
        public string Body;                    // text after the header, single-space joined
        public int PrioStart, PrioLen;         // offset of "(A)" in raw; PrioStart=-1 when absent
        public int CreatedStart, CreatedLen;   // offset of the created date; CreatedStart=-1 when absent
        public int BodyStart;                  // offset where the body begins
    }

    internal static bool IsDateToken(string s)
    {
        if (s.Length != 10 || s[4] != '-' || s[7] != '-') return false;
        for (int i = 0; i < 10; i++)
            if (i != 4 && i != 7 && !char.IsAsciiDigit(s[i])) return false;
        return true;
    }

    static bool IsPrioToken(string s) =>
        s.Length == 3 && s[0] == '(' && s[2] == ')' && char.IsAsciiLetter(s[1]);

    static int SkipSpaces(string s, int pos) { while (pos < s.Length && s[pos] == ' ') pos++; return pos; }
    static int TokenLen(string s, int pos) { int e = pos; while (e < s.Length && s[e] != ' ') e++; return e - pos; }

    public static Header ParseHeader(string raw)
    {
        var h = new Header { Prio = "", PrioStart = -1, CreatedStart = -1 };
        int n = raw.Length, pos = 0, tok, len;

        // 1. "x" marker
        tok = SkipSpaces(raw, pos);
        if (TokenLen(raw, tok) == 1 && raw[tok] == 'x')
        {
            h.Completed = true;
            pos = tok + 1;
        }

        // 2. completion date
        if (h.Completed)
        {
            tok = SkipSpaces(raw, pos);
            len = TokenLen(raw, tok);
            if (len == 10 && IsDateToken(raw.Substring(tok, 10)))
            {
                h.CompletionDate = raw.Substring(tok, 10);
                pos = tok + 10;
            }
        }

        // 3+4. priority and created date, in either order (Simpletask accepts both)
        for (int pass = 0; pass < 2; pass++)
        {
            if (h.PrioStart < 0)
            {
                tok = SkipSpaces(raw, pos);
                len = TokenLen(raw, tok);
                if (len == 3 && IsPrioToken(raw.Substring(tok, 3)))
                {
                    h.Prio = char.ToUpperInvariant(raw[tok + 1]).ToString();
                    h.PrioStart = tok; h.PrioLen = 3;
                    pos = tok + 3;
                }
            }
            if (h.CreatedStart < 0)
            {
                tok = SkipSpaces(raw, pos);
                len = TokenLen(raw, tok);
                if (len == 10 && IsDateToken(raw.Substring(tok, 10)))
                {
                    h.CreatedDate = raw.Substring(tok, 10);
                    h.CreatedStart = tok; h.CreatedLen = 10;
                    pos = tok + 10;
                }
            }
        }

        h.BodyStart = Math.Min(SkipSpaces(raw, pos), n);
        h.Body = raw[h.BodyStart..].TrimEnd();
        return h;
    }

    public Header Head => ParseHeader(Raw);

    // ---------- getters ----------

    public bool IsCompleted => Head.Completed;
    public string? CompletionDate => Head.CompletionDate;
    public string? CreatedDate => Head.CreatedDate;
    public string Priority => Head.Prio;
    public string Body => Head.Body;

    public string? Due { get { var m = RxDue().Match(Raw); return m.Success ? m.Groups[1].Value : null; } }
    public string? Threshold
    {
        get
        {
            var m = RxThreshold().Match(Raw);
            return m.Success ? m.Groups[1].Value : null;
        }
    }
    public string? Recurrence { get { var m = RxRec().Match(Raw); return m.Success ? m.Groups[1].Value : null; } }
    public bool IsHidden { get { var m = RxHidden().Match(Raw); return m.Success && m.Groups[1].Value == "1"; } }
    public List<string> Contexts()
    {
        var r = new List<string>();
        foreach (Match m in Regex.Matches(Raw, @"(?:^|\s)@(\S+)")) r.Add(m.Groups[1].Value);
        return r;
    }
    public List<string> Projects()
    {
        var r = new List<string>();
        foreach (Match m in Regex.Matches(Raw, @"(?:^|\s)\+(\S+)")) r.Add(m.Groups[1].Value);
        return r;
    }

    public bool IsFuture(string today) => Threshold is { } t && string.CompareOrdinal(t, today) > 0;

    // ---------- mutations (return new raw text) ----------

    /// <summary>Set/replace the leading (X) priority. Empty string strips it.</summary>
    public static string WithPriority(string raw, string prio)
    {
        var h = ParseHeader(raw);
        if (string.IsNullOrEmpty(prio))
        {
            if (h.PrioStart < 0) return raw;
            int removeLen = h.PrioLen;
            if (h.PrioStart + removeLen < raw.Length && raw[h.PrioStart + removeLen] == ' ') removeLen++;
            else if (h.PrioStart > 0 && raw[h.PrioStart - 1] == ' ') { h.PrioStart--; removeLen++; }
            return raw.Remove(h.PrioStart, removeLen).TrimEnd();
        }
        if (h.PrioStart >= 0)
            return raw[..h.PrioStart] + "(" + prio.ToUpperInvariant() + ")" + raw[(h.PrioStart + h.PrioLen)..];
        return raw.Insert(h.BodyStart, $"({prio.ToUpperInvariant()}) ");
    }

    /// <summary>Insert, replace or remove the created date (position per todo.txt conventions).</summary>
    public static string WithCreatedDate(string raw, string? date)
    {
        var h = ParseHeader(raw);
        if (h.CreatedStart >= 0)
        {
            if (date == null)
            {
                int removeLen = h.CreatedLen;
                if (h.CreatedStart + removeLen < raw.Length && raw[h.CreatedStart + removeLen] == ' ') removeLen++;
                return raw.Remove(h.CreatedStart, removeLen).TrimEnd();
            }
            return raw[..h.CreatedStart] + date + raw[(h.CreatedStart + h.CreatedLen)..];
        }
        if (date == null) return raw;
        return raw.Insert(h.BodyStart, date + " ");
    }

    /// <summary>Set/replace due: token. Returns updated raw.</summary>
    public static string WithDue(string raw, string? date) => UpsertExt(raw, "due", date);
    public static string WithThreshold(string raw, string? date) => UpsertExt(raw, "t", date);

    /// <summary>Replace existing key:value (any casing) or append " key:value" at end.</summary>
    public static string UpsertExt(string raw, string key, string? value)
    {
        var rx = new Regex($@"(^|\s){Regex.Escape(key)}:\S+", RegexOptions.IgnoreCase);
        if (rx.IsMatch(raw))
        {
            if (value == null) return rx.Replace(raw, "$1", 1).TrimEnd();
            return rx.Replace(raw, m => m.Groups[1].Value + key + ":" + value, 1);
        }
        if (value == null) return raw;
        return raw.TrimEnd() + " " + key + ":" + value;
    }

    /// <summary>
    /// Mark complete: prepend "x [completionDate] ". Returns completed raw, or null if already completed.
    /// </summary>
    public string? CompleteRaw(string date)
    {
        if (IsCompleted) return null;
        return "x " + date + " " + Raw;
    }

    /// <summary>Remove x + completion date (keep created date if present).</summary>
    public static string UncompletedRaw(string raw)
    {
        var h = ParseHeader(raw);
        if (!h.Completed) return raw;
        int start = h.CreatedStart >= 0 ? h.CreatedStart : h.BodyStart;
        return raw[start..].TrimEnd();
    }

    /// <summary>
    /// Build the recurrence successor of an (uncompleted) task (Simpletask rules):
    /// the successor is the original text with due/threshold advanced and created date
    /// set to the completion date. Without '+': advance from completion date;
    /// with '+': advance from the original due/threshold date.
    /// </summary>
    public string? RecurrenceNextRaw(string completionDate)
    {
        var rec = Recurrence;
        if (rec == null) return null;
        bool fromOriginal = rec.StartsWith('+');
        string pattern = rec.TrimStart('+');
        string baseDue = fromOriginal ? (Due ?? Threshold ?? completionDate) : completionDate;
        string? newDue = AdvanceDate(baseDue, pattern);
        string next = Raw;
        if (Due != null) next = WithDue(next, newDue);
        else if (Threshold != null) next = WithThreshold(next, newDue);
        // creation date of successor = completion date (only if original had a created date)
        if (CreatedDate != null) next = WithCreatedDate(next, completionDate);
        return next;
    }

    /// <summary>Defer due (or threshold when none) by pattern ("1w", "2d", "1b") or absolute date.</summary>
    public string DeferRaw(string pattern, bool threshold)
    {
        bool useThreshold = threshold || (Due == null && Threshold != null);
        string? old = useThreshold ? Threshold : Due;
        string? newDate = Regex.IsMatch(pattern, @"^\d{4}-\d{2}-\d{2}$")
            ? pattern
            : AdvanceDate(old ?? TodayStr, pattern);
        return useThreshold ? WithThreshold(Raw, newDate) : WithDue(Raw, newDate);
    }

    // ---------- date math (port of Simpletask addInterval) ----------

    /// <summary>Add an interval like "2d","1w","3m","1y","1b" to a yyyy-MM-dd string.</summary>
    public static string? AdvanceDate(string? dateStr, string interval)
    {
        if (dateStr == null) return null;
        if (!TryParse(dateStr, out var d)) return dateStr;
        var m = Regex.Match(interval, @"(\d*)([dDwWmMyYbB])");
        if (!m.Success) return dateStr;
        int amount = m.Groups[1].Value.Length > 0 ? int.Parse(m.Groups[1].Value) : 1;
        switch (char.ToLowerInvariant(m.Groups[2].Value[0]))
        {
            case 'd': d = d.AddDays(amount); break;
            case 'w': d = d.AddDays(7 * amount); break;
            case 'm': d = d.AddMonths(amount); break;
            case 'y': d = d.AddYears(amount); break;
            case 'b': d = AddBusinessDays(d, amount); break;
        }
        return d.ToString("yyyy-MM-dd");
    }

    static DateTime AddBusinessDays(DateTime date, int days)
    {
        while (days-- > 0)
        {
            date = date.DayOfWeek switch
            {
                DayOfWeek.Friday => date.AddDays(3),
                DayOfWeek.Saturday => date.AddDays(2),
                _ => date.AddDays(1)
            };
        }
        return date;
    }

    public static bool TryParse(string s, out DateTime d) => DateTime.TryParseExact(s, "yyyy-MM-dd",
        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d);
}
