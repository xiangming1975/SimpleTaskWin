using System.Drawing.Drawing2D;

namespace SimpleTaskWin;

/// <summary>
/// Custom-drawn task list with headers, syntax coloring, thin scrollbar and keyboard support.
/// All text is GDI+ (alpha-correct on the acrylic glass surface).
/// </summary>
public class VScrollPanel : Panel
{
    public class Row
    {
        public TodoTask? Task;
        public bool Header;
        public bool DoneFile;      // row comes from done.txt
        public string Text = "";
        public int Top, Height;
        public List<string[]> Lines = new();   // tokenized, wrapped lines
    }

    readonly TodoStore _store;
    readonly List<Row> _rows = new();
    int _scroll;                  // content offset
    int _focus = -1;              // row index
    int _hoverRow = -1;
    const int Pad = 8;
    // GenericTypographic + trailing spaces so word gaps are measured and drawn
    static readonly StringFormat Sf = new(StringFormatFlags.NoWrap | StringFormatFlags.NoClip)
    {
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces,
        Alignment = StringAlignment.Near,
        LineAlignment = StringAlignment.Near
    };

    public Action<TodoTask>? TaskActivated;
    public Action<Point>? TaskMenuRequested;
    public Action<object?>? DragWindow;

    public VScrollPanel(TodoStore store)
    {
        _store = store;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Arrow;
    }

    public TodoTask? FocusedTask =>
        _focus >= 0 && _focus < _rows.Count && !_rows[_focus].Header ? _rows[_focus].Task : null;

    public void RefreshItems()
    {
        _rows.Clear();
        string? lastHeader = null;
        bool headerMode = Config.I.Sort is SortMode.Priority or SortMode.DueDate or SortMode.DueThenPriority;
        foreach (var t in _store.Visible())
        {
            if (headerMode && !t.IsCompleted)
            {
                string h = Config.I.Sort switch
                {
                    SortMode.Priority => t.Priority == "" ? "no priority" : $"priority {t.Priority}",
                    _ => t.Due ?? "no due date"
                };
                if (Config.I.UppercaseHeaders) h = h.ToUpperInvariant();
                if (h != lastHeader) { _rows.Add(new Row { Header = true, Text = h }); lastHeader = h; }
            }
            _rows.Add(MakeTaskRow(t));
        }
        if (Config.I.ShowCompleted && _store.DoneItems.Count > 0)
        {
            string doneHeader = $"completed — done.txt ({_store.DoneItems.Count})";
            if (Config.I.UppercaseHeaders) doneHeader = doneHeader.ToUpperInvariant();
            _rows.Add(new Row { Header = true, Text = doneHeader });
            int shown = 0;
            foreach (var d in _store.DoneItems)
            {
                if (shown++ >= 300)
                {
                    string more = "… more in done.txt";
                    _rows.Add(new Row { Header = true, Text = Config.I.UppercaseHeaders ? more.ToUpperInvariant() : more });
                    break;
                }
                _rows.Add(MakeTaskRow(d, done: true));
            }
        }
        LayoutRows();
        if (_focus >= _rows.Count) _focus = _rows.Count - 1;
        Invalidate();
    }

    Row MakeTaskRow(TodoTask t, bool done = false)
    {
        var row = new Row { Task = t, DoneFile = done };
        int textX = Pad + 20 + (t.Priority != "" && !t.IsCompleted ? 18 : 0);
        int maxW = Math.Max(60, ClientSize.Width - textX - 18);
        // uuid: tokens are stored but never shown
        var tokens = TodoTask.StripUuid(t.Body)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var lines = new List<string[]>();
        if (Config.I.SeparateDateLine)
        {
            // SimpleTask Slim extended task view: due/threshold dates on their own line
            var dates = tokens.Where(IsDateToken).ToList();
            var rest = tokens.Where(x => !IsDateToken(x)).ToList();
            if (rest.Count > 0) lines.AddRange(WrapTokenList(rest, maxW));
            if (dates.Count > 0) lines.AddRange(WrapTokenList(dates, maxW));
        }
        else
        {
            lines.AddRange(WrapTokenList(tokens, maxW));
        }
        if (lines.Count == 0) lines.Add(new[] { " " });
        row.Lines = lines;
        return row;
    }

    static bool IsDateToken(string tok) =>
        tok.StartsWith("due:", StringComparison.OrdinalIgnoreCase) ||
        tok.StartsWith("t:", StringComparison.OrdinalIgnoreCase);

    void LayoutRows()
    {
        int lineH = Font.Height;
        int y = 2;
        foreach (var r in _rows)
        {
            r.Top = y;
            r.Height = r.Header ? lineH + 8 : lineH * r.Lines.Count + 8;
            y += r.Height;
        }
        _contentH = y + 4;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _contentH - ClientSize.Height));
    }

    int _contentH;

    // ---------- text layout ----------

    List<string[]> WrapTokens(string text, int maxW) =>
        WrapTokenList(text.Split(' ', StringSplitOptions.RemoveEmptyEntries), maxW);

    List<string[]> WrapTokenList(IEnumerable<string> tokens, int maxW)
    {
        var result = new List<string[]>();
        var tokenList = tokens as IList<string> ?? tokens.ToList();
        if (tokenList.Count == 0) return result;
        if (maxW < 40) { result.Add(tokenList.ToArray()); return result; }
        using var g = CreateGraphics();
        float spaceW = g.MeasureString(" ", Font, PointF.Empty, Sf).Width;
        var cur = new List<string>();
        float curW = 0;
        foreach (var tok in tokenList)
        {
            if (tok.Length == 0) continue;
            float w = g.MeasureString(tok, Font, PointF.Empty, Sf).Width;
            if (cur.Count > 0 && curW + spaceW + w > maxW)
            {
                result.Add(cur.ToArray());
                cur.Clear(); curW = 0;
            }
            cur.Add(tok);
            curW += (cur.Count > 1 ? spaceW : 0) + w;
        }
        if (cur.Count > 0) result.Add(cur.ToArray());
        return result;
    }

    // ---------- scrolling ----------

    void EnsureVisible(int row)
    {
        if (row < 0 || row >= _rows.Count) return;
        var r = _rows[row];
        int viewH = ClientSize.Height;
        if (r.Top - _scroll < 0) _scroll = r.Top;
        else if (r.Top + r.Height - _scroll > viewH) _scroll = r.Top + r.Height - viewH;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _contentH - viewH));
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int line = Font.Height;
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * line * 3, 0, Math.Max(0, _contentH - ClientSize.Height));
        Invalidate();
        base.OnMouseWheel(e);
    }

    // ---------- hit test / mouse ----------

    int RowAt(int y)
    {
        int cy = y + _scroll;
        for (int i = 0; i < _rows.Count; i++)
            if (cy >= _rows[i].Top && cy < _rows[i].Top + _rows[i].Height) return i;
        return -1;
    }

    Rectangle CheckRect(Row r)
    {
        int cy = r.Top - _scroll + r.Height / 2;
        return new Rectangle(Pad, cy - 7, 14, 14);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        // Alt+left drag anywhere (GlassTXT style)
        if (e.Button == MouseButtons.Left && ModifierKeys.HasFlag(Keys.Alt))
        {
            DragWindow?.Invoke(null);
            return;
        }
        int row = RowAt(e.Y);
        if (row >= 0 && !_rows[row].Header)
        {
            _focus = row;
            var r = _rows[row];
            if (e.Button == MouseButtons.Left && CheckRect(r).Contains(e.Location))
            {
                ToggleDone(r);
                Invalidate();
                return;
            }
            Invalidate();
        }
        else if (row < 0 && e.Button == MouseButtons.Left)
        {
            DragWindow?.Invoke(null);  // drag the widget from empty space
            return;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int row = RowAt(e.Y);
        if (row >= 0 && !_rows[row].Header && e.Button == MouseButtons.Right)
            TaskMenuRequested?.Invoke(new Point(e.X, e.Y));
        base.OnMouseUp(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int row = RowAt(e.Y);
        if (row >= 0 && !_rows[row].Header && e.Button == MouseButtons.Left
            && !CheckRect(_rows[row]).Contains(e.Location))
        {
            if (e.Clicks >= 2) TaskActivated?.Invoke(_rows[row].Task!);
        }
        base.OnMouseClick(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int row = RowAt(e.Y);
        if (row != _hoverRow) { _hoverRow = row; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverRow = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    void ToggleDone(Row r)
    {
        var t = r.Task!;
        if (r.DoneFile) _store.UncompleteFromDone(t);
        else if (t.IsCompleted) { /* completed row still in todo.txt: uncomplete via menu */ }
        else _store.CompleteAndArchive(t);
    }

    // ---------- keyboard ----------

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Space or Keys.Delete or Keys.F2
            or Keys.Home or Keys.End
            || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Down:
                if (e.Control) MoveTask(1); else MoveFocus(1);
                break;
            case Keys.Up:
                if (e.Control) MoveTask(-1); else MoveFocus(-1);
                break;
            case Keys.Home: MoveFocus(-_rows.Count); break;
            case Keys.End: MoveFocus(_rows.Count); break;
            case Keys.Space:
                var f = FocusedTask;
                if (f != null)
                {
                    var row = _rows[_focus];
                    if (row.DoneFile) _store.UncompleteFromDone(f);
                    else if (!f.IsCompleted) _store.CompleteAndArchive(f);
                    e.Handled = true;
                }
                break;
            case Keys.Enter:
                var f2 = FocusedTask;
                if (f2 != null) { TaskActivated?.Invoke(f2); e.Handled = true; }
                break;
            case Keys.Delete:
                var f3 = FocusedTask;
                if (f3 != null)
                {
                    if (_rows[_focus].DoneFile) _store.DeleteDone(f3);
                    else _store.DeleteTasks(new[] { f3 });
                    e.Handled = true;
                }
                break;
            case Keys.F2:
                var f4 = FocusedTask;
                if (f4 != null) { TaskActivated?.Invoke(f4); e.Handled = true; }
                break;
        }
        base.OnKeyDown(e);
    }

    void MoveFocus(int delta)
    {
        if (_rows.Count == 0) return;
        int i = _focus;
        do { i += delta; } while (i > 0 && i < _rows.Count && _rows[i].Header);
        i = Math.Clamp(i, 0, _rows.Count - 1);
        if (_rows[i].Header) return;
        _focus = i;
        EnsureVisible(i);
        Invalidate();
    }

    void MoveTask(int delta)
    {
        var f = FocusedTask;
        if (f == null || _rows[_focus].DoneFile) return;
        _store.MoveTask(f, delta);
    }

    // ---------- painting ----------

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // glass on: leave alpha=0 so the acrylic blur shows through;
        // glass off: normal opaque panel color (alpha=0 would composite black)
        if (!Theme.GlassActive) e.Graphics.Clear(Theme.PanelBg);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var viewH = ClientSize.Height;
        int lineH = Font.Height;

        for (int i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            int y = r.Top - _scroll;
            if (y + r.Height < 0 || y > viewH) continue;

            if (r.Header)
            {
                using var f = new Font(Font, FontStyle.Bold);
                using var b = new SolidBrush(Theme.TextDim);
                g.DrawString(r.Text, f, b, Pad, y + 3, Sf);
                continue;
            }

            var t = r.Task!;
            bool done = r.DoneFile || t.IsCompleted;

            // row background
            if (i == _focus)
                using (var b = new SolidBrush(Theme.Selection)) g.FillRectangle(b, 2, y, Width - 12, r.Height);
            else if (i == _hoverRow)
                using (var b = new SolidBrush(Theme.HoverBg)) g.FillRectangle(b, 2, y, Width - 12, r.Height);

            // checkbox
            var cb = CheckRect(r);
            using (var path = RoundedBox.Rounded(cb, 4))
            {
                if (done)
                {
                    using var b = new SolidBrush(Theme.Accent);
                    g.FillPath(b, path);
                }
                else
                {
                    using var pen = new Pen(Theme.TextDim, 1.4f);
                    g.DrawPath(pen, path);
                }
            }
            if (done)
            {
                using var pen2 = new Pen(Color.White, 1.6f);
                g.DrawLine(pen2, cb.Left + 3, cb.Top + 7, cb.Left + 6, cb.Top + 10);
                g.DrawLine(pen2, cb.Left + 6, cb.Top + 10, cb.Left + 11, cb.Top + 4);
            }

            // priority chip
            int textX = Pad + 20;
            string prio = t.Priority;
            if (prio != "" && !t.IsCompleted)
            {
                var chip = new Rectangle(textX, y + r.Height / 2 - 7, 14, 14);
                using (var path = RoundedBox.Rounded(chip, 4))
                using (var b = new SolidBrush(PrioColor(prio)))
                    g.FillPath(b, path);
                using var fS = new Font(Font, FontStyle.Bold);
                var sz = g.MeasureString(prio, fS, PointF.Empty, Sf);
                using var tb = new SolidBrush(Color.White);
                g.DrawString(prio, fS, tb, chip.Left + (chip.Width - sz.Width) / 2f,
                    chip.Top + (chip.Height - sz.Height) / 2f, Sf);
                textX += 18;
            }

            // token lines
            int ty = y + 4;
            foreach (var line in r.Lines)
            {
                float tx = textX;
                foreach (var tok in line)
                {
                    if (tok.Length == 0) continue;
                    var color = TokenColor(tok, done);
                    using var b = new SolidBrush(color);
                    g.DrawString(tok, Font, b, tx, ty, Sf);
                    // advance by token+space measured as one unit: keeps gaps even
                    float w = g.MeasureString(tok + " ", Font, PointF.Empty, Sf).Width;
                    if (!done && tok.Contains("://"))
                        using (var pen = new Pen(color, 0.8f))
                            g.DrawLine(pen, tx, ty + lineH - 2, tx + w, ty + lineH - 2);
                    tx += w;
                }
                ty += lineH;
            }
        }

        DrawScrollbar(g);
    }

    static Color PrioColor(string p) => p switch
    {
        "A" => Color.FromArgb(226, 90, 90),
        "B" => Color.FromArgb(232, 150, 60),
        "C" => Color.FromArgb(70, 140, 230),
        "D" => Color.FromArgb(80, 180, 150),
        _ => Color.FromArgb(140, 140, 148)
    };

    static Color TokenColor(string tok, bool done)
    {
        if (done) return Theme.TextDone;
        if (tok.StartsWith('@') || tok.StartsWith('+')) return Theme.Accent;
        if (tok.Contains("://")) return Theme.Accent;
        if (tok.StartsWith("due:", StringComparison.OrdinalIgnoreCase))
        {
            if (!Config.I.ColorDueDates) return Theme.TextDim;
            var d = tok[4..];
            var today = TodoTask.TodayStr;
            if (TodoTask.TryParse(d, out _))
            {
                if (string.CompareOrdinal(d, today) < 0) return Theme.Overdue;
                if (string.CompareOrdinal(d, TodoExt.AddDaysStr(today, 2)) <= 0) return Theme.DueSoon;
            }
            return Theme.TextDim;
        }
        if (tok.Contains(':') && char.IsAsciiLetter(tok[0])) return Theme.TextDim;
        return Theme.Text;
    }

    void DrawScrollbar(Graphics g)
    {
        int contentMax = Math.Max(0, _contentH - ClientSize.Height);
        if (contentMax <= 0) return;
        int trackW = 6, trackX = Width - trackW - 2;
        int thumbH = Math.Max(24, ClientSize.Height * ClientSize.Height / _contentH);
        int thumbY = 2 + (ClientSize.Height - thumbH - 4) * _scroll / contentMax;
        using var b = new SolidBrush(Color.FromArgb(120, Theme.TextDim));
        g.FillRectangle(b, trackX, thumbY, trackW, thumbH);
    }
}

public static partial class TodoExt
{
    public static string AddDaysStr(string date, int days)
    {
        return TodoTask.TryParse(date, out var d) ? d.AddDays(days).ToString("yyyy-MM-dd") : date;
    }
}
