using System.Drawing.Drawing2D;

namespace SimpleTaskWin;

/// <summary>
/// The floating glass widget. Borderless, top-most, acrylic; header and list are
/// custom painted with grayscale AA so text stays crisp on the composited glass.
/// </summary>
public class MainForm : Form
{
    readonly AppConfig _cfg;
    readonly TodoStore _store = new();

    readonly HeaderBar _headerBar;
    readonly TextBox _txtSearch;
    readonly VScrollPanel _list;
    readonly Panel _bottomHost;
    readonly Panel _inlineHost;
    readonly Panel _inlineEditWrap;
    readonly TextBox _inlineText;
    readonly Label _inlineHint;
    readonly RoundedBox _addBox;
    NotifyIcon _tray = null!;
    readonly System.Windows.Forms.Timer _saveUiTimer;
    ContextMenuStrip? _ctxTask;
    bool _allowClose;
    bool _clickThrough;

    public MainForm(string? fileArg)
    {
        _cfg = Config.I;
        _store.Changed += () => BeginInvoke(() => { RefreshList(); _headerBar.Invalidate(); });
        _store.Saved += err => BeginInvoke(() =>
        {
            if (err != null) _headerBar.StatusText = "save failed!";
        });

        Text = "SimpleTaskWin";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;      // tray icon is the home; keep the taskbar clean
        Padding = new Padding(1);   // 1px frame ring, painted with the border color
        Icon = LoadAppIcon();   // colored icon for titlebar, taskbar and tray
        Font = Theme.UiFont(_cfg.FontPt);
        MinimumSize = new Size(220, 120);
        Size = new Size(_cfg.W, _cfg.H);
        Location = _cfg.L >= 0 ? new Point(_cfg.L, _cfg.T) : new Point(80, 80);
        DoubleBuffered = true;
        KeyPreview = true;
        AllowDrop = true;

        Native.EnableDarkMode(Handle);
        Native.RoundCorners(Handle);
        ApplyEffect();
        TopMost = _cfg.TopMost;
        Opacity = _cfg.Opacity;
        BackColor = Theme.Border;   // visible through the 1px padding ring only

        _headerBar = new HeaderBar(_store) { Dock = DockStyle.Top, Height = ScaleH(62), TopMost = _cfg.TopMost };
        _headerBar.DragRequested += HeaderMouseDown;
        _headerBar.CloseClicked += (_, _) => { _allowClose = true; Close(); };
        _headerBar.MinClicked += (_, _) => Hide();          // close button = hide to tray
        _headerBar.SearchClicked += (_, _) => ToggleSearch();
        _headerBar.PinClicked += (_, _) => ToggleTopMost();
        _headerBar.MenuClicked += (_, _) => ShowAppMenu();

        _list = new VScrollPanel(_store) { Dock = DockStyle.Fill };
        _list.TaskActivated = t => EditTask(t);
        _list.TaskMenuRequested = pt => ShowTaskMenu(pt);
        _list.DragWindow = _ => HeaderMouseDown(this,
            new MouseEventArgs(MouseButtons.Left, 0, 0, 0, 0));

        // dock order: Fill first, then Top/Bottom carve
        Controls.Add(_list);
        Controls.Add(_headerBar);

        BuildTaskMenu();
        // Bottom host: add bar on top, inline add input appears directly below it.
        _bottomHost = new Panel { Dock = DockStyle.Bottom, Height = ScaleH(32), BackColor = Color.Transparent };
        _inlineHost = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.Transparent };
        _inlineEditWrap = new Panel { BackColor = Theme.BoxBg };
        _inlineText = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Multiline = true,
            AcceptsReturn = false,
            WordWrap = true,
            AutoSize = false,
            BackColor = Theme.BoxBg,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(_cfg.FontPt + 1f),
            Dock = DockStyle.Fill
        };
        _inlineHint = new Label
        {
            AutoSize = false,
            ForeColor = Theme.TextDim,
            Font = Theme.UiFont(_cfg.FontPt - 1.75f),
            Text = "Enter = add · Esc = close · (A) @ctx +proj due:2026-01-01 rec:1w",
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent
        };
        _inlineEditWrap.Controls.Add(_inlineText);
        _inlineHost.Controls.Add(_inlineEditWrap);
        _inlineHost.Controls.Add(_inlineHint);
        _inlineHost.Resize += (_, _) => LayoutInline();
        _inlineText.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                SubmitInlineAdd();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                CloseInlineAdd(clear: true);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };
        _addBox = new RoundedBox("＋  add task…", () => ShowInlineAdd(""))
        {
            Dock = DockStyle.Top,
            Height = ScaleH(32)
        };
        _bottomHost.Controls.Add(_inlineHost);
        _bottomHost.Controls.Add(_addBox);
        Controls.Add(_bottomHost);

        // hidden search box; Ctrl+F toggles it over the header's right side
        _txtSearch = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.BoxBg,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(_cfg.FontPt - 1f),
            PlaceholderText = "search…",
            Visible = false
        };
        Controls.Add(_txtSearch);
        _txtSearch.BringToFront();
        _txtSearch.TextChanged += (_, _) => { _cfg.Filters.Search = _txtSearch.Text; RefreshList(); };
        _txtSearch.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) { ToggleSearch(); }
            if (e.KeyCode == Keys.Enter) { _list.Focus(); e.Handled = true; }
        };
        _headerBar.SizeChanged += (_, _) => LayoutSearch();

        BuildTray();
        Program.SingleInstance.Show = () => BeginInvoke(ShowFromTray);

        _saveUiTimer = new System.Windows.Forms.Timer { Interval = 300 };
        _saveUiTimer.Tick += (_, _) => { _saveUiTimer.Stop(); _cfg.Save(); };
        var mid = new System.Windows.Forms.Timer { Interval = 30_000 };
        mid.Tick += (_, _) => RefreshList();
        mid.Start();

        DragDrop += OnDrop;
        DragEnter += (s, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };

        Shown += (_, _) => BindFile(fileArg);
        FormClosing += OnFormClosing;
        ResizeEnd += (_, _) => { SaveUiSoon(); _list.RefreshItems(); };
        Move += (_, _) => SaveUiSoon();
    }

    int ScaleH(int v) => (int)(v * (_cfg.FontPt / 10f));
    int InlineHeight => ScaleH(58);

    void LayoutInline()
    {
        int w = _inlineHost.ClientSize.Width;
        if (w <= 0) return;
        int pad = 8;
        int editH = ScaleH(30);
        int hintH = ScaleH(18);
        _inlineEditWrap.SetBounds(pad, 4, Math.Max(40, w - pad * 2), editH);
        _inlineHint.SetBounds(pad + 2, _inlineEditWrap.Bottom + 1,
            Math.Max(40, w - pad * 2 - 4), hintH);
    }

    void LayoutSearch()
    {
        _txtSearch.SetBounds(_headerBar.Width - 176, 8, 166, ScaleH(18));
    }

    void ToggleSearch()
    {
        _txtSearch.Visible = !_txtSearch.Visible;
        if (_txtSearch.Visible) { _txtSearch.Focus(); }
        else { _cfg.Filters.Search = ""; _txtSearch.Clear(); RefreshList(); _list.Focus(); }
    }

    void ToggleTopMost()
    {
        _cfg.TopMost = !_cfg.TopMost;
        TopMost = _cfg.TopMost;
        _headerBar.TopMost = _cfg.TopMost;
        _headerBar.Invalidate();
        SaveUiSoon();
        // re-assert after modal dialogs and focus churn, Windows sometimes drops the style
        if (_cfg.TopMost) BeginInvoke(new Action(() => TopMost = true));
    }

    void HeaderMouseDown(object? s, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            Native.ReleaseCapture();
            Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
        }
    }

    void ApplyEffect()
    {
        var mode = _cfg.Effect switch
        {
            EffectMode.Acrylic => Native.ACCENT_ENABLE_ACRYLICBLURBEHIND,
            EffectMode.Blur => Native.ACCENT_ENABLE_BLURBEHIND,
            EffectMode.None => Native.ACCENT_DISABLED,
            _ => Native.ACCENT_ENABLE_ACRYLICBLURBEHIND
        };
        Theme.GlassActive = mode != Native.ACCENT_DISABLED;
        Native.SetAccent(Handle, mode, Theme.GlassTint);
        Invalidate(true);   // repaint children with either glass or opaque colors
    }

    bool _effectSuspended;

    /// <summary>
    /// Win10 acrylic recomputes the blur every frame while the window moves,
    /// which lags dragging. Switch to plain blur for the duration of the drag.
    /// </summary>
    void SuspendHeavyEffect()
    {
        if (_effectSuspended || _cfg.Effect == EffectMode.Blur || _cfg.Effect == EffectMode.None) return;
        _effectSuspended = true;
        Native.SetAccent(Handle, Native.ACCENT_ENABLE_BLURBEHIND, Theme.GlassTint);
    }

    void ResumeEffect()
    {
        if (!_effectSuspended) return;
        _effectSuspended = false;
        ApplyEffect();
    }

    // ---------- file binding ----------

    void BindFile(string? fileArg)
    {
        // 1) command line path, 2) remembered path, 3) file picker
        var path = fileArg;
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
            path = _cfg.TodoPath;
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
        {
            path = AskTodoFile();
            if (path == null) { _headerBar.StatusText = "no file selected"; return; }
        }
        LoadPath(path);
    }

    void LoadPath(string path)
    {
        try
        {
            _store.Bind(path);
            _cfg.TodoPath = path;
            _cfg.RememberFile(path);
            _cfg.Save();
            Text = "SimpleTaskWin — " + Path.GetFileName(path);
            _headerBar.FileName = Path.GetFileName(path);
            RefreshList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "SimpleTaskWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    string? AskTodoFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select todo.txt (any folder)",
            Filter = "todo.txt|todo.txt|Text files|*.txt|All files|*.*",
            InitialDirectory = string.IsNullOrEmpty(_cfg.LastDir)
                ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                : _cfg.LastDir
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        _cfg.LastDir = Path.GetDirectoryName(dlg.FileName) ?? "";
        return dlg.FileName;
    }

    void OnDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            LoadPath(files[0]);
    }

    void ReloadFile()
    {
        try { _store.Reload(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "SimpleTaskWin"); }
    }

    void OpenInEditor()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_store.TodoPath) { UseShellExecute = true }); }
        catch { }
    }

    void Recenter()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
        SaveUiSoon();
    }

    // ---------- tray + window menu ----------

    ContextMenuStrip _appMenu = null!;
    ToolStripMenuItem _recentItem = null!;
    ToolStripMenuItem _clickThroughItem = null!;

    void BuildTray()
    {
        _tray = new NotifyIcon
        {
            Icon = Icon,
            Text = "SimpleTaskWin",
            Visible = true
        };
        _appMenu = new ContextMenuStrip();

        _recentItem = new ToolStripMenuItem("Recent files");
        RebuildRecent(_recentItem);
        _appMenu.Items.Add(_recentItem);
        _appMenu.Items.Add("Open todo.txt…", null, (_, _) => { var p = AskTodoFile(); if (p != null) LoadPath(p); });
        _appMenu.Items.Add(new ToolStripSeparator());
        _appMenu.Items.Add("Show / hide", null, (_, _) =>
        {
            if (Visible) Hide(); else ShowFromTray();
        });
        _clickThroughItem = new ToolStripMenuItem("Click-through  Ctrl+Alt+G");
        _clickThroughItem.Click += (_, _) => ToggleClickThrough();
        _appMenu.Items.Add(_clickThroughItem);
        _appMenu.Items.Add("Recenter", null, (_, _) => Recenter());
        _appMenu.Items.Add(new ToolStripSeparator());
        _appMenu.Items.Add("Settings…", null, (_, _) => ShowSettings());
        _appMenu.Items.Add("Exit", null, (_, _) => { _allowClose = true; Close(); });
        _tray.ContextMenuStrip = _appMenu;
        _tray.DoubleClick += (_, _) => ShowFromTray();
    }

    /// <summary>Open the shared app menu over the window header ☰ button.</summary>
    void ShowAppMenu()
    {
        RebuildRecent(_recentItem);
        _clickThroughItem.Checked = _clickThrough;
        _appMenu.Show(_headerBar, new Point(_headerBar._btnMenu.X, _headerBar._btnMenu.Bottom + 4));
    }

    void RebuildRecent(ToolStripMenuItem recent)
    {
        recent.DropDownItems.Clear();
        foreach (var f in _cfg.RecentFiles.Take(8))
        {
            var path = f;
            recent.DropDownItems.Add(path, null, (_, _) => LoadPath(path));
        }
        if (_cfg.RecentFiles.Count == 0)
            recent.DropDownItems.Add("(none)", null, (_, _) => { }).Enabled = false;
    }

    void ToggleClickThrough()
    {
        _clickThrough = !_clickThrough;
        var ex = (int)Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
        if (_clickThrough)
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, (IntPtr)(ex | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED));
        else
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, (IntPtr)(ex & ~Native.WS_EX_TRANSPARENT));
        _headerBar.StatusText = _clickThrough ? "click-through" : "";
        _headerBar.Invalidate();
    }

    // ---------- list ----------

    void RefreshList() => _list.RefreshItems();

    // ---------- task menu ----------

    void ShowTaskMenu(Point pt) => _ctxTask?.Show(_list, pt);

    void BuildTaskMenu()
    {
        _ctxTask = new ContextMenuStrip();
        _ctxTask.Items.Add("Toggle done", null, (_, _) => WithSel(t =>
        {
            if (t.IsCompleted) _store.UpdateTask(t, TodoTask.UncompletedRaw(t.Raw));
            else _store.CompleteAndArchive(t);
        }));
        _ctxTask.Items.Add("Edit", null, (_, _) => WithSel(EditTask));
        _ctxTask.Items.Add(new ToolStripSeparator());

        var pri = new ToolStripMenuItem("Priority");
        foreach (var p in new[] { "A", "B", "C", "D", "E", "F", "-" })
        {
            var pp = p;
            pri.DropDownItems.Add(p == "-" ? "(none)" : p, null, (_, _) =>
                WithSel(t => _store.SetPriority(t, pp == "-" ? "" : pp)));
        }
        _ctxTask.Items.Add(pri);

        var defer = new ToolStripMenuItem("Defer due");
        foreach (var (label, pat) in new[] { ("1 day", "1d"), ("1 week", "1w"), ("1 month", "1m"),
                                             ("1 year", "1y"), ("1 business day", "1b") })
        {
            var p2 = pat;
            defer.DropDownItems.Add(label, null, (_, _) => WithSel(t => _store.Defer(t, p2, false)));
        }
        defer.DropDownItems.Add("Pick date…", null, (_, _) => WithSel(t => DeferPick(t)));
        _ctxTask.Items.Add(defer);

        var deferT = new ToolStripMenuItem("Defer threshold");
        foreach (var (label, pat) in new[] { ("1 day", "1d"), ("1 week", "1w"), ("1 month", "1m") })
        {
            var p3 = pat;
            deferT.DropDownItems.Add(label, null, (_, _) => WithSel(t => _store.Defer(t, p3, true)));
        }
        _ctxTask.Items.Add(deferT);

        _ctxTask.Items.Add(new ToolStripSeparator());
        _ctxTask.Items.Add("Duplicate", null, (_, _) => WithSel(t => _store.DuplicateTask(t)));
        _ctxTask.Items.Add("Copy raw line", null, (_, _) => WithSel(t => TryCopy(t.Raw)));
        _ctxTask.Items.Add("Delete", null, (_, _) => WithSel(t => _store.DeleteTasks(new[] { t })));
    }

    void WithSel(Action<TodoTask> act)
    {
        var t = _list.FocusedTask;
        if (t != null) act(t);
    }

    void DeferPick(TodoTask t)
    {
        using var dlg = new PickDateDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedDate != null)
            _store.Defer(t, dlg.SelectedDate, false);
    }

    void EditTask(TodoTask t)
    {
        // uuid token is hidden inside the editor too
        using var dlg = new EditDialog(TodoTask.StripUuid(t.Raw));
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            var raw = dlg.TaskText.Trim();
            if (raw.Length == 0) { _store.DeleteTasks(new[] { t }); return; }
            var oldUuid = t.Uuid;
            if (!string.IsNullOrEmpty(oldUuid)) raw = TodoTask.WithUuid(raw, oldUuid);
            _store.UpdateTask(t, raw);
        }
    }

    void TryCopy(string s)
    {
        try { Clipboard.SetText(s); } catch { }
    }

    // ---------- quick add (inline, inside the floating window) ----------

    void ShowInlineAdd(string prefill)
    {
        if (!Visible) ShowFromTray();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (!string.IsNullOrEmpty(prefill)) _inlineText.Text = prefill;
        if (!_inlineHost.Visible)
        {
            _inlineHost.Visible = true;
            _bottomHost.Height = _addBox.Height + InlineHeight;
            LayoutInline();
        }
        Activate();
        _inlineText.Focus();
        _inlineText.SelectionStart = _inlineText.TextLength;
        _inlineText.ScrollToCaret();
    }

    void CloseInlineAdd(bool clear)
    {
        if (_inlineHost.Visible)
        {
            _inlineHost.Visible = false;
            _bottomHost.Height = _addBox.Height;
            if (clear) _inlineText.Clear();
        }
        _list.Focus();
    }

    void SubmitInlineAdd()
    {
        var lines = _inlineText.Text
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();
        _inlineText.Clear();
        CloseInlineAdd(clear: false);
        if (lines.Count > 0) _store.AddTasks(lines);
    }

    void ShowQuickAdd(string prefill) => ShowInlineAdd(prefill);

    void ShowFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        _list.Focus();
    }

    // ---------- global keys ----------

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.N:
                ShowQuickAdd("");
                return true;
            case Keys.Control | Keys.F:
                ToggleSearch();
                return true;
            case Keys.Control | Keys.R:
                ReloadFile();
                return true;
            case Keys.Control | Keys.Oemcomma:
                ShowSettings();
                return true;
            case Keys.Control | Keys.Shift | Keys.T:
                ToggleTopMost();
                return true;
            case Keys.Control | Keys.Alt | Keys.G:
                ToggleClickThrough();
                return true;
            case Keys.Escape when _txtSearch.Visible:
                ToggleSearch();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (ModifierKeys == Keys.Control)
        {
            float delta = e.Delta > 0 ? 0.5f : -0.5f;
            _cfg.FontPt = Math.Clamp(_cfg.FontPt + delta, 8f, 18f);
            ApplyFont();
            _headerBar.ZoomBadge = $"{_cfg.FontPt:0.#}pt";
            return;
        }
        base.OnMouseWheel(e);
    }

    void ApplyFont()
    {
        Font = Theme.UiFont(_cfg.FontPt);
        _list.Font = Font;
        _headerBar.Height = ScaleH(62);
        _addBox.Height = ScaleH(32);
        _inlineText.Font = Theme.UiFont(_cfg.FontPt + 1f);
        _inlineHint.Font = Theme.UiFont(_cfg.FontPt - 1.75f);
        _bottomHost.Height = _addBox.Height + (_inlineHost.Visible ? InlineHeight : 0);
        LayoutInline();
        _txtSearch.Font = Theme.UiFont(_cfg.FontPt - 1f);
        LayoutSearch();
        _list.RefreshItems();
        _headerBar.Invalidate();
    }

    void ShowSettings()
    {
        using var dlg = new SettingsDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            ApplyFont();
            ApplyEffect();
            TopMost = _cfg.TopMost;
            _headerBar.TopMost = _cfg.TopMost;
            _headerBar.Invalidate();
            Opacity = _cfg.Opacity;
            _list.RefreshItems();
            _cfg.Save();
        }
    }

    // ---------- lifecycle ----------

    void SaveUiSoon()
    {
        if (WindowState != FormWindowState.Normal) return;
        _cfg.L = Location.X; _cfg.T = Location.Y; _cfg.W = Width; _cfg.H = Height;
        _saveUiTimer.Stop();
        _saveUiTimer.Start();
    }

    void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();          // floating widget: close = hide to tray
            return;
        }
        _store.SaveNow();
        _cfg.Save();
        _tray.Visible = false;
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
        if (m.Msg == WM_ENTERSIZEMOVE) SuspendHeavyEffect();
        if (m.Msg == WM_EXITSIZEMOVE) ResumeEffect();
        if (DragResizeHelper.Handle(this, ref m)) return;
        base.WndProc(ref m);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // glass off: paint the normal opaque background (alpha=0 would composite black)
        if (!Theme.GlassActive)
        {
            e.Graphics.Clear(Theme.PanelBg);
            return;
        }
        // glass on: the 1px padding ring shows BackColor; the rest stays transparent
        e.Graphics.Clear(Theme.Border);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.RoundCorners(Handle);
        ApplyEffect();
    }

    /// <summary>Load the embedded colored app icon (from icons/SimpleTask-HD-v3-violet).</summary>
    static Icon LoadAppIcon()
    {
        try
        {
            var asm = typeof(MainForm).Assembly;
            using var s = asm.GetManifestResourceStream("SimpleTaskWin.app.ico");
            if (s != null) return new Icon(s);
        }
        catch { }
        return SystemIcons.Application;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
            return cp;
        }
    }

    /// <summary>Custom-painted header with close/min buttons and optional search icon.</summary>
    class HeaderBar : Panel
    {
        readonly TodoStore _store;
        public string FileName = "SimpleTaskWin";
        public string StatusText = "";
        public string ZoomBadge = "";
        public bool TopMost = true;
        Rectangle _btnClose, _btnMin, _btnPin, _btnSearch;
        internal Rectangle _btnMenu;
        int _hoverBtn; // 0 none, 1 close, 2 min, 3 search, 4 pin, 5 menu

        public event EventHandler? CloseClicked;
        public event EventHandler? MinClicked;
        public event EventHandler? SearchClicked;
        public event EventHandler? PinClicked;
        public event EventHandler? MenuClicked;
        public event Action<object?, MouseEventArgs>? DragRequested;

        public HeaderBar(TodoStore store)
        {
            _store = store;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.SizeAll;
            MouseDown += (s, e) => { if (_hoverBtn == 0) DragRequested?.Invoke(s, e); };
            MouseMove += OnMove;
            MouseLeave += (_, _) => { _hoverBtn = 0; Cursor = Cursors.SizeAll; Invalidate(); };
            MouseUp += (s, e) =>
            {
                if (_btnClose.Contains(e.Location)) CloseClicked?.Invoke(this, e);
                else if (_btnMin.Contains(e.Location)) MinClicked?.Invoke(this, e);
                else if (_btnPin.Contains(e.Location)) PinClicked?.Invoke(this, e);
                else if (_btnSearch.Contains(e.Location)) SearchClicked?.Invoke(this, e);
                else if (_btnMenu.Contains(e.Location)) MenuClicked?.Invoke(this, e);
            };
        }

        void OnMove(object? s, MouseEventArgs e)
        {
            int prev = _hoverBtn;
            _hoverBtn = _btnClose.Contains(e.Location) ? 1
                      : _btnMin.Contains(e.Location) ? 2
                      : _btnPin.Contains(e.Location) ? 4
                      : _btnSearch.Contains(e.Location) ? 3
                      : _btnMenu.Contains(e.Location) ? 5 : 0;
            Cursor = _hoverBtn == 0 ? Cursors.SizeAll : Cursors.Hand;
            if (prev != _hoverBtn) Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int d = 16, pad = 8;
            _btnClose = new Rectangle(Width - d - pad, 5, d, d);
            _btnMin = new Rectangle(_btnClose.X - d - 4, 5, d, d);
            _btnPin = new Rectangle(_btnMin.X - d - 4, 5, d, d);
            _btnSearch = new Rectangle(_btnPin.X - d - 4, 5, d, d);
            _btnMenu = new Rectangle(_btnSearch.X - d - 4, 5, d, d);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!Theme.GlassActive) e.Graphics.Clear(Theme.PanelBg);
            /* else keep alpha for the glass */
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            // grayscale AA: ClearType cannot composite onto per-pixel-alpha glass
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip)
            {
                FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces
            };
            using var fTitle = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Point);
            using var fSub = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

            int textR = _btnSearch.X - 6;
            using (var b = new SolidBrush(Theme.TextAlpha(Theme.Text)))
                g.DrawString(FileName, fTitle, b, 10, 4, sf);

            var (pending, total) = _store.Counts();
            int overdue = 0;
            var today = TodoTask.TodayStr;
            foreach (var t in _store.Items)
                if (!t.IsCompleted && t.Due is { } d && TodoTask.TryParse(d, out _) && string.CompareOrdinal(d, today) < 0)
                    overdue++;

            string counts = $"{pending} pending · {overdue} overdue" +
                            (StatusText.Length > 0 ? "   " + StatusText : "") +
                            (ZoomBadge.Length > 0 ? "   " + ZoomBadge : "");
            using (var b = new SolidBrush(Theme.TextAlpha(overdue > 0 ? Theme.Overdue : Theme.TextDim)))
                g.DrawString(counts, fSub, b, 10, 26, sf);

            // window buttons: minimal glyphs
            DrawButton(g, _btnClose, _hoverBtn == 1, gc =>
            {
                using var p = new Pen(Theme.TextAlpha(Theme.Text), 1.5f);
                gc.DrawLine(p, 4, 4, 11, 11);
                gc.DrawLine(p, 11, 4, 4, 11);
            });
            DrawButton(g, _btnMin, _hoverBtn == 2, gc =>
            {
                using var p = new Pen(Theme.TextAlpha(Theme.Text), 1.5f);
                gc.DrawLine(p, 4, 8, 11, 8);
            });
            DrawButton(g, _btnPin, _hoverBtn == 4, gc => DrawPin(gc));
            DrawButton(g, _btnSearch, _hoverBtn == 3, gc =>
            {
                using var p = new Pen(Theme.TextAlpha(Theme.TextDim), 1.4f);
                gc.DrawEllipse(p, 3, 3, 6, 6);
                gc.DrawLine(p, 9, 9, 12, 12);
            });
            DrawButton(g, _btnMenu, _hoverBtn == 5, gc =>
            {
                using var p = new Pen(Theme.TextAlpha(Theme.Text), 1.6f);
                gc.DrawLine(p, 3, 4, 13, 4);
                gc.DrawLine(p, 3, 8, 13, 8);
                gc.DrawLine(p, 3, 12, 13, 12);
            });

            using var pen = new Pen(Color.FromArgb(30, Theme.TextDim));
            g.DrawLine(pen, 8, Height - 1, Width - 8, Height - 1);
        }

        static Bitmap? _pinTemplate;

        /// <summary>White pin PNG (MDL2 E718, rendered at build time) tinted per state.
        /// Pre-rendered so we never depend on the user's font fallback tables.</summary>
        void DrawPin(Graphics gc)
        {
            try
            {
                _pinTemplate ??= LoadPinTemplate();
                if (_pinTemplate != null)
                {
                    var col = TopMost ? Theme.Accent : Theme.TextDim;
                    using var attrs = new System.Drawing.Imaging.ImageAttributes();
                    var m = new System.Drawing.Imaging.ColorMatrix
                    {
                        Matrix00 = col.R / 255f,
                        Matrix11 = col.G / 255f,
                        Matrix22 = col.B / 255f,
                        Matrix33 = col.A / 255f,
                    };
                    attrs.SetColorMatrix(m);
                    // glyph is centered in the 96px template with padding; scale into the 20px button
                    var dst = new Rectangle(0, 0, 16, 16);
                    gc.DrawImage(_pinTemplate, dst, 8, 8, 80, 80, GraphicsUnit.Pixel, attrs);
                    return;
                }
            }
            catch { }
            // vector fallback
            var pc = TopMost ? Theme.TextAlpha(Theme.Accent) : Theme.TextAlpha(Theme.TextDim);
            using var p = new Pen(pc, 1.4f);
            gc.DrawLine(p, 4, 4, 12, 4);
            gc.DrawLine(p, 5, 4, 8, 8);
            gc.DrawLine(p, 11, 4, 8, 8);
            gc.DrawLine(p, 8, 8, 8, 13);
            if (TopMost) using (var b = new SolidBrush(pc)) gc.FillRectangle(b, 4, 3, 9, 3);
        }

        static Bitmap? LoadPinTemplate()
        {
            var asm = typeof(HeaderBar).Assembly;
            using var s = asm.GetManifestResourceStream("SimpleTaskWin.icons.pin-e718.png");
            return s == null ? null : new Bitmap(s);
        }

        void DrawButton(Graphics g, Rectangle r, bool hover, Action<Graphics> draw)
        {
            if (hover)
                using (var b = new SolidBrush(Color.FromArgb(70, Theme.TextDim)))
                    g.FillEllipse(b, r);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var state = g.Save();
            g.TranslateTransform(r.X, r.Y);
            draw(g);
            g.Restore(state);
            g.SmoothingMode = SmoothingMode.None;
        }
    }
}
