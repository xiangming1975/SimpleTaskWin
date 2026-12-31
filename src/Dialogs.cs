using System.Text;

namespace SimpleTaskWin;

/// <summary>Task edit / add dialog. Shows live todo.txt syntax hints under the text box.</summary>
public class EditDialog : GlassForm
{
    public string TaskText => _txt.Text;
    readonly TextBox _txt;
    readonly Label _hint;

    public EditDialog(string initial, bool multi = true)
    {
        Text = "Edit task";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 160);
        MinimizeBox = MaximizeBox = false;

        _txt = new TextBox
        {
            Multiline = true,
            Dock = DockStyle.Fill,
            Font = Theme.UiFont(10.5f),
            BorderStyle = BorderStyle.None,
            AcceptsReturn = true,
            Text = initial
        };
        _hint = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = Padding = new Padding(8, 4, 8, 2),
            ForeColor = Theme.TextDim,
            Font = Theme.UiFont(8.25f),
            Text = "(A) prio · 2025-01-01 created · @context +project · due: t: rec:1w h:1 · Enter adds, Shift+Enter newline" +
                   (multi ? "" : "")
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(8),
            BackColor = Color.Transparent
        };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 88 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 88 };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.Add(_txt);
        Controls.Add(_hint);
        Controls.Add(buttons);

        _txt.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                ok.PerformClick();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };
        _txt.Select(initial.Length, 0);
    }
}

/// <summary>Simple date picker for defer/pick-date.</summary>
public class PickDateDialog : GlassForm
{
    public string? SelectedDate;

    public PickDateDialog()
    {
        Text = "Pick date";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(300, 340);
        StartPosition = FormStartPosition.CenterParent;

        DateTime shown = DateTime.Today;
        var lbl = new Label
        {
            Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.UiFont(11f, bold: true)
        };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 7, RowCount = 7 };
        for (int i = 0; i < 7; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7f));

        void Rebuild()
        {
            lbl.Text = shown.ToString("yyyy MMMM");
            grid.Controls.Clear();
            grid.RowStyles.Clear();
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            for (int i = 0; i < 6; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));
            string[] dow = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };
            for (int i = 0; i < 7; i++)
                grid.Controls.Add(new Label
                {
                    Text = dow[i], Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Theme.TextDim, Font = Theme.UiFont(8.5f)
                }, i, 0);

            var first = new DateTime(shown.Year, shown.Month, 1);
            int lead = ((int)first.DayOfWeek + 6) % 7;
            int days = DateTime.DaysInMonth(shown.Year, shown.Month);
            var today = DateTime.Today;
            for (int i = 0; i < lead; i++) grid.Controls.Add(new Panel(), i, 1);
            int cell = lead;
            int row = 1;
            for (int day = 1; day <= days; day++)
            {
                var d = new DateTime(shown.Year, shown.Month, day);
                var b = new Button
                {
                    Text = day.ToString(),
                    Dock = DockStyle.Fill,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Theme.PanelBg,
                    ForeColor = d == today ? Theme.Accent : Theme.Text,
                    Font = Theme.UiFont(9.5f, bold: d == today)
                };
                b.FlatAppearance.BorderColor = Theme.HoverBg;
                var dd = d;
                b.Click += (_, _) => { SelectedDate = dd.ToString("yyyy-MM-dd"); DialogResult = DialogResult.OK; Close(); };
                grid.Controls.Add(b, cell, row);
                cell++;
                if (cell == 7) { cell = 0; row++; }
            }
        }

        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 36, FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(6), BackColor = Color.Transparent
        };
        var prev = new Button { Text = "◀", Width = 34, FlatStyle = FlatStyle.Flat, BackColor = Theme.PanelBg };
        var next = new Button { Text = "▶", Width = 34, FlatStyle = FlatStyle.Flat, BackColor = Theme.PanelBg };
        var todayBtn = new Button { Text = "Today", Width = 64, FlatStyle = FlatStyle.Flat, BackColor = Theme.PanelBg };
        prev.BackColor = Theme.PanelBg;
        prev.Click += (_, _) => { shown = shown.AddMonths(-1); Rebuild(); };
        next.Click += (_, _) => { shown = shown.AddMonths(1); Rebuild(); };
        todayBtn.Click += (_, _) => { SelectedDate = TodoTask.TodayStr; DialogResult = DialogResult.OK; Close(); };
        nav.Controls.AddRange(new Control[] { prev, next, todayBtn });

        Controls.Add(grid);
        Controls.Add(nav);
        Controls.Add(lbl);
        Rebuild();
    }
}

/// <summary>Settings dialog: effect, theme, opacity, font, sort, toggles, file info.</summary>
public class SettingsDialog : GlassForm
{
    public SettingsDialog()
    {
        Text = "Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(380, 530);
        StartPosition = FormStartPosition.CenterParent;
        var cfg = Config.I;

        int y = 14;
        Label Head(string t) { var l = new Label { Text = t, Location = new Point(14, y), AutoSize = true,
            ForeColor = Theme.TextDim, Font = Theme.UiFont(9f, bold: true) }; y += 24; return l; }

        ComboBox Combo(string[] items, int selected, Action<int> onChange)
        {
            var c = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(160, y - 2),
                Width = 190,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.BoxBg,
                ForeColor = Theme.Text
            };
            c.Items.AddRange(items);
            c.SelectedIndex = selected;
            c.SelectedIndexChanged += (_, _) => onChange(c.SelectedIndex);
            Controls.Add(c);
            return c;
        }

        CheckBox Check(string label, bool val, Action<bool> onChange)
        {
            var c = new CheckBox
            {
                Text = label, Location = new Point(14, y), AutoSize = true,
                ForeColor = Theme.Text
            };
            c.Checked = val;
            c.CheckedChanged += (_, _) => onChange(c.Checked);
            Controls.Add(c);
            y += 26;
            return c;
        }

        Controls.Add(Head("Window"));
        Combo(new[] { "Auto (acrylic)", "Acrylic", "Blur", "None" }, (int)cfg.Effect,
            i => cfg.Effect = (EffectMode)i); y += 30;
        Combo(new[] { "Follow system", "Dark", "Light" }, (int)cfg.Theme, i => cfg.Theme = (ThemeMode)i); y += 30;

        // glass opacity slider (GlassTXT style: background and text are independent)
        var lblGlass = new Label { Text = $"Glass {cfg.GlassOpacity}%", Location = new Point(14, y + 3),
            AutoSize = true, ForeColor = Theme.Text };
        var slideGlass = new TrackBar { Location = new Point(160, y - 6), Width = 190, Height = 24,
            Minimum = 0, Maximum = 100, TickStyle = TickStyle.None,
            Value = Math.Clamp(cfg.GlassOpacity, 0, 100) };
        slideGlass.ValueChanged += (_, _) =>
        { cfg.GlassOpacity = slideGlass.Value; lblGlass.Text = $"Glass {slideGlass.Value}%"; };
        Controls.Add(lblGlass); Controls.Add(slideGlass); y += 30;

        var lblText = new Label { Text = $"Text {cfg.TextOpacity}%", Location = new Point(14, y + 3),
            AutoSize = true, ForeColor = Theme.Text };
        var slideText = new TrackBar { Location = new Point(160, y - 6), Width = 190, Height = 24,
            Minimum = 20, Maximum = 100, TickStyle = TickStyle.None,
            Value = Math.Clamp(cfg.TextOpacity, 20, 100) };
        slideText.ValueChanged += (_, _) =>
        { cfg.TextOpacity = slideText.Value; lblText.Text = $"Text {slideText.Value}%"; };
        Controls.Add(lblText); Controls.Add(slideText); y += 30;

        Combo(new[] { "100%", "85%", "70%", "55%" }, cfg.Opacity switch
        {
            >= 0.95f => 0, >= 0.8f => 1, >= 0.65f => 2, _ => 3
        }, i => cfg.Opacity = i switch { 0 => 1.0f, 1 => 0.85f, 2 => 0.7f, _ => 0.55f }); y += 30;
        Combo(new[] { "9", "10", "11", "12" }, cfg.FontPt switch { <= 9.5f => 0, <= 10.5f => 1, <= 11.5f => 2, _ => 3 },
            i => cfg.FontPt = (i + 9)); y += 8;
        Check("Always on top", cfg.TopMost, v => cfg.TopMost = v);

        Controls.Add(Head("Task list"));
        Combo(new[] { "File order", "Priority", "Due date", "Due + priority", "Created", "A→Z" }, (int)cfg.Sort,
            i => cfg.Sort = (SortMode)i); y += 30;
        Check("Show completed tasks (from done.txt)", cfg.ShowCompleted, v => cfg.ShowCompleted = v);
        Check("Hide future tasks (t: after today)", !cfg.ShowFuture, v => cfg.ShowFuture = !v);
        Check("Show hidden tasks (h:1)", cfg.ShowHidden, v => cfg.ShowHidden = v);
        Check("Append new tasks at end", cfg.AppendAtEnd, v => cfg.AppendAtEnd = v);
        Check("Add created date to new tasks", cfg.AddCreatedDate, v => cfg.AddCreatedDate = v);
        Check("Add hidden uuid to new tasks", cfg.AddUuid, v => cfg.AddUuid = v);

        Controls.Add(Head("File"));
        var lblFile = new Label
        {
            Text = cfg.TodoPath ?? "(not set)",
            Location = new Point(14, y), AutoSize = false,
            Size = new Size(340, 34),
            ForeColor = Theme.TextDim,
            Font = Theme.UiFont(8.5f)
        };
        Controls.Add(lblFile); y += 38;
        var browse = new Button
        {
            Text = "Open another todo.txt…", Location = new Point(14, y), Width = 180,
            FlatStyle = FlatStyle.Flat, BackColor = Theme.BoxBg, ForeColor = Theme.Text
        };
        browse.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select todo.txt",
                Filter = "todo.txt|todo.txt|All files|*.*",
                InitialDirectory = string.IsNullOrEmpty(cfg.LastDir)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                    : cfg.LastDir
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                cfg.TodoPath = dlg.FileName;
                cfg.LastDir = Path.GetDirectoryName(dlg.FileName) ?? "";
                lblFile.Text = dlg.FileName;
            }
        };
        Controls.Add(browse);

        var ok = new Button
        {
            Text = "OK", DialogResult = DialogResult.OK,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 190, ClientSize.Height - 34), Width = 84,
            FlatStyle = FlatStyle.Flat, BackColor = Theme.BoxBg, ForeColor = Theme.Text
        };
        var cancel = new Button
        {
            Text = "Cancel", DialogResult = DialogResult.Cancel,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 98, ClientSize.Height - 34), Width = 84,
            FlatStyle = FlatStyle.Flat, BackColor = Theme.BoxBg, ForeColor = Theme.Text
        };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

/// <summary>Compact bottom-right quick add window (also used from tray).</summary>
public class TrayWindow : GlassForm
{
    readonly TodoStore _store;
    readonly TextBox _txt;
    readonly Label _hint;

    public TrayWindow(TodoStore store, string prefill)
    {
        _store = store;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        ClientSize = new Size(360, 84);
        StartPosition = FormStartPosition.Manual;

        _txt = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = Theme.UiFont(11f),
            Dock = DockStyle.Fill,
            Text = prefill
        };
        _hint = new Label
        {
            Dock = DockStyle.Bottom, Height = 24,
            Text = "Enter = add · Esc = close · (A) @ctx +proj due:2026-01-01 rec:1w",
            ForeColor = Theme.TextDim, Font = Theme.UiFont(8.25f),
            TextAlign = ContentAlignment.MiddleCenter
        };
        var topPad = new Panel { Dock = DockStyle.Top, Height = 8 };

        // Enter also works via UIA/automation Invoke (keyboard focus independent)
        var okBtn = new Button { Text = "", Size = new Size(0, 0), Location = new Point(-100, -100) };
        okBtn.Click += (_, _) => SubmitAndClose();
        AcceptButton = okBtn;
        Controls.Add(okBtn);

        Controls.Add(_txt);
        Controls.Add(_hint);
        Controls.Add(topPad);

        _txt.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { SubmitAndClose(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };
        Shown += (_, _) => _txt.Focus();
        Native.RoundCorners(Handle);
    }

    void SubmitAndClose()
    {
        var text = _txt.Text;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length > 0) _store.AddTasks(new[] { line });
        }
        Close();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetAccent(Handle, Native.ACCENT_ENABLE_ACRYLICBLURBEHIND, Theme.GlassTint);
    }
}
