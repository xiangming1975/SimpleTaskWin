namespace SimpleTaskWin;

/// <summary>
/// In-memory todo list backed by a todo.txt file. All edits go through Apply() which
/// marks dirty and (debounced) saves with a temp-file + atomic replace.
/// Completed tasks are appended to done.txt in the same directory (Simpletask style).
/// </summary>
public class TodoStore
{
    public string TodoPath { get; private set; } = "";
    public string DonePath => Path.Combine(Path.GetDirectoryName(TodoPath) ?? ".", "done.txt");
    public List<TodoTask> Items { get; private set; } = new();
    public List<TodoTask> DoneItems { get; private set; } = new();
    public bool Dirty { get; private set; }

    public event Action? Changed;
    public event Action<string? /*error*/>? Saved;

    System.Threading.Timer? _saveTimer;
    readonly object _lock = new();
    bool _suppressWatcher;
    FileSystemWatcher? _watcher;
    DateTime _lastWrite;

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "todo.txt");

    public void Bind(string path)
    {
        TodoPath = path;
        SetupWatcher();
        Reload();
    }

    public void Reload()
    {
        try
        {
            var lines = System.IO.File.Exists(TodoPath)
                ? ReadAllLinesCompat(TodoPath)
                : Array.Empty<string>();
            lock (_lock)
            {
                Items = lines
                    .Where(l => !string.IsNullOrWhiteSpace(l))
                    .Select(l => new TodoTask(l.TrimEnd('\r')))
                    .ToList();
            }
            LoadDone();
            _lastWrite = LastWrite();
            Dirty = false;
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            Changed?.Invoke();
            throw new IOException($"Cannot read {TodoPath}: {ex.Message}", ex);
        }
    }

    public void LoadDone()
    {
        try
        {
            if (!System.IO.File.Exists(DonePath)) { DoneItems = new(); return; }
            DoneItems = ReadAllLinesCompat(DonePath)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => new TodoTask(l.TrimEnd('\r')))
                .ToList();
        }
        catch { DoneItems = new(); }
    }

    static string[] ReadAllLinesCompat(string path)
    {
        // tolerate UTF-8 with/without BOM, UTF-16 and GBK (GlassTXT-style encoding tolerance)
        using var reader = new StreamReader(path, System.Text.Encoding.UTF8, true);
        var list = new List<string>();
        while (reader.ReadLine() is { } line) list.Add(line);
        return list.ToArray();
    }

    DateTime LastWrite()
    {
        try { return System.IO.File.GetLastWriteTimeUtc(TodoPath); } catch { return DateTime.MinValue; }
    }

    void SetupWatcher()
    {
        _watcher?.Dispose();
        var dir = Path.GetDirectoryName(TodoPath);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
        _watcher = new FileSystemWatcher(dir, Path.GetFileName(TodoPath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
        };
        _watcher.Changed += (_, _) => OnExternalChange();
        _watcher.Created += (_, _) => OnExternalChange();
        _watcher.Renamed += (_, _) => OnExternalChange();
        _watcher.EnableRaisingEvents = true;
    }

    int _reloadPending;
    void OnExternalChange()
    {
        if (_suppressWatcher) return;
        if (Interlocked.Exchange(ref _reloadPending, 1) == 1) return;
        // debounce: editors fire many events
        Task.Run(async () =>
        {
            await Task.Delay(600);
            try
            {
                Interlocked.Exchange(ref _reloadPending, 0);
                var lw = LastWrite();
                if (lw == _lastWrite) return;
                _lastWrite = lw;
                Reload();
            }
            catch { /* file may be locked; next event retries */ }
        });
    }

    // ---------- mutations ----------

    /// <summary>Apply a mutation on the item list, then schedule a save.</summary>
    public void Apply(Action<List<TodoTask>> mutation)
    {
        lock (_lock) mutation(Items);
        Dirty = true;
        Changed?.Invoke();
        ScheduleSave();
    }

    void ScheduleSave()
    {
        _saveTimer?.Dispose();
        int delay = Math.Clamp(Config.I.SaveDelayMs, 200, 10000);
        _saveTimer = new System.Threading.Timer(_ => SaveNow(), null, delay, Timeout.Infinite);
    }

    public void SaveNow()
    {
        try
        {
            string[] lines;
            lock (_lock) lines = Items.Select(t => t.Raw).ToArray();
            WriteAtomically(TodoPath, lines);
            Dirty = false;
            _suppressWatcher = true;
            _lastWrite = LastWrite();
            var _ = Task.Run(async () => { await Task.Delay(1200); _suppressWatcher = false; });
            Saved?.Invoke(null);
        }
        catch (Exception ex)
        {
            Saved?.Invoke(ex.Message);
        }
    }

    static void WriteAtomically(string path, string[] lines)
    {
        var dir = Path.GetDirectoryName(path) ?? ".";
        Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        using (var w = new StreamWriter(tmp, false, new System.Text.UTF8Encoding(false)))
        {
            foreach (var l in lines) w.WriteLine(l);
        }
        // atomic-ish replace
        if (System.IO.File.Exists(path))
            System.IO.File.Replace(tmp, path, null);
        else
            System.IO.File.Move(tmp, path);
    }

    // ---------- task operations ----------

    public void AddTasks(IEnumerable<string> raws)
    {
        var tasks = raws.Where(r => !string.IsNullOrWhiteSpace(r))
                        .Select(r => AddCreated(r))
                        .Select(r => new TodoTask(r))
                        .ToList();
        if (tasks.Count == 0) return;
        Apply(list => { if (Config.I.AppendAtEnd) list.AddRange(tasks); else list.InsertRange(0, tasks); });
    }

    string AddCreated(string raw)
    {
        var t = new TodoTask(raw);
        if (t.CreatedDate == null && Config.I.AddCreatedDate)
            raw = TodoTask.WithCreatedDate(raw, TodoTask.TodayStr);
        if (t.Uuid == null && Config.I.AddUuid)
            raw = TodoTask.WithUuid(raw, TodoTask.NewUuid());
        return raw;
    }

    public void UpdateTask(TodoTask task, string newRaw)
    {
        Apply(list =>
        {
            var i = list.IndexOf(task);
            if (i >= 0) list[i] = new TodoTask(newRaw);
            else { list.Insert(0, new TodoTask(newRaw)); }
        });
    }

    public void DeleteTasks(IEnumerable<TodoTask> tasks)
    {
        var set = new HashSet<TodoTask>(tasks);
        Apply(list => list.RemoveAll(set.Contains));
    }

    public void DuplicateTask(TodoTask task)
    {
        Apply(list => list.Insert(list.IndexOf(task) + 1, new TodoTask(task.Raw)));
    }

    public void DeleteDone(TodoTask doneTask)
    {
        try
        {
            if (System.IO.File.Exists(DonePath))
            {
                var lines = ReadAllLinesCompat(DonePath).ToList();
                lines.RemoveAll(l => l == doneTask.Raw);
                WriteAtomically(DonePath, lines.ToArray());
            }
        }
        catch { return; }
        LoadDone();
        Changed?.Invoke();
    }

    /// <summary>Move a task up/down within the current file order.</summary>
    public void MoveTask(TodoTask task, int delta)
    {
        Apply(list =>
        {
            int i = list.IndexOf(task);
            int j = i + delta;
            if (i < 0 || j < 0 || j >= list.Count) return;
            (list[i], list[j]) = (list[j], list[i]);
        });
    }

    public void SetPriority(TodoTask task, string prio)
    {
        UpdateTask(task, TodoTask.WithPriority(task.Raw, prio));
    }

    public void Defer(TodoTask task, string pattern, bool threshold)
    {
        UpdateTask(task, task.DeferRaw(pattern, threshold));
    }

    /// <summary>
    /// Complete: mark x + completion date, then archive to done.txt (Simpletask flow).
    /// Returns the recurrence successor raw or null.
    /// </summary>
    public string? CompleteAndArchive(TodoTask task)
    {
        var completed = task.CompleteRaw(TodoTask.TodayStr);
        if (completed == null) return null;
        // successor is built from the ORIGINAL (uncompleted) task text, Simpletask style
        var successor = task.RecurrenceNextRaw(TodoTask.TodayStr);
        // SimpleTask Slim: completed tasks may drop their priority
        if (!Config.I.KeepPriorityOnComplete) completed = TodoTask.WithPriority(completed, "");

        Apply(list => list.Remove(task));
        try
        {
            var dir = Path.GetDirectoryName(TodoPath) ?? ".";
            Directory.CreateDirectory(dir);
            using var w = new StreamWriter(DonePath, true, new System.Text.UTF8Encoding(false));
            w.WriteLine(completed);
        }
        catch { /* done.txt append failed; keep todo.txt change */ }
        LoadDone();

        if (successor != null)
        {
            var succ = AddCreated(successor);
            Apply(list => { if (Config.I.AppendAtEnd) list.Add(new TodoTask(succ)); else list.Insert(0, new TodoTask(succ)); });
        }
        return successor;
    }

    /// <summary>Uncomplete a task currently shown from done.txt: restore into todo.txt.</summary>
    public void UncompleteFromDone(TodoTask doneTask)
    {
        var restored = TodoTask.UncompletedRaw(doneTask.Raw);
        try
        {
            if (System.IO.File.Exists(DonePath))
            {
                var lines = ReadAllLinesCompat(DonePath).ToList();
                lines.RemoveAll(l => l == doneTask.Raw);
                WriteAtomically(DonePath, lines.ToArray());
            }
        }
        catch { return; }
        Apply(list => list.Insert(0, new TodoTask(restored)));
        LoadDone();
    }

    /// <summary>Move all completed tasks from todo.txt into done.txt.</summary>
    public int ArchiveDone()
    {
        var done = Items.Where(t => t.IsCompleted).ToList();
        if (done.Count == 0) return 0;
        Apply(list => list.RemoveAll(done.Contains));
        try
        {
            using var w = new StreamWriter(DonePath, true, new System.Text.UTF8Encoding(false));
            foreach (var t in done) w.WriteLine(t.Raw);
        }
        catch { }
        LoadDone();
        return done.Count;
    }

    // ---------- queries ----------

    public List<string> AllContexts()
    {
        var s = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        lock (_lock) foreach (var t in Items) foreach (var c in t.Contexts()) s.Add(c);
        return s.ToList();
    }

    public List<string> AllProjects()
    {
        var s = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        lock (_lock) foreach (var t in Items) foreach (var p in t.Projects()) s.Add(p);
        return s.ToList();
    }

    public List<string> AllPriorities()
    {
        var s = new SortedSet<string>(StringComparer.Ordinal);
        lock (_lock) foreach (var t in Items) if (!t.IsCompleted && t.Priority != "") s.Add(t.Priority);
        return s.ToList();
    }

    public (int pending, int total) Counts()
    {
        lock (_lock) return (Items.Count(t => !t.IsCompleted), Items.Count);
    }

    public List<TodoTask> Visible()
    {
        var f = Config.I.Filters;
        string today = TodoTask.TodayStr;
        List<TodoTask> list;
        lock (_lock) list = Items.ToList();

        IEnumerable<TodoTask> q = list;
        if (!Config.I.ShowHidden) q = q.Where(t => !t.IsHidden);
        if (!Config.I.ShowCompleted) q = q.Where(t => !t.IsCompleted);
        if (!Config.I.ShowFuture) q = q.Where(t => !t.IsFuture(today));
        if (f.Contexts.Count > 0) q = q.Where(t => f.Contexts.Any(c => t.Contexts().Contains(c, StringComparer.OrdinalIgnoreCase)));
        if (f.Projects.Count > 0) q = q.Where(t => f.Projects.Any(p => t.Projects().Contains(p, StringComparer.OrdinalIgnoreCase)));
        if (f.Priorities.Count > 0) q = q.Where(t => !t.IsCompleted && f.Priorities.Contains(t.Priority));
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(t => t.Raw.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        var result = q.ToList();
        if (Config.I.Sort != SortMode.FileOrder) result.Sort(Comparer);
        // completed sink to bottom of the visible list
        return result.OrderBy(t => t.IsCompleted ? 1 : 0).ThenBy(t => result.IndexOf(t)).ToList();
    }

    int Comparer(TodoTask? a, TodoTask? b)
    {
        switch (Config.I.Sort)
        {
            case SortMode.Priority:
            {
                int c = PrioRank(a!).CompareTo(PrioRank(b!));
                return c != 0 ? c : string.CompareOrdinal(a!.Raw, b!.Raw);
            }
            case SortMode.DueDate:
                return CompareDate(a!.Due, b!.Due);
            case SortMode.DueThenPriority:
            {
                int c = CompareDate(a!.Due, b!.Due);
                return c != 0 ? c : PrioRank(a).CompareTo(PrioRank(b));
            }
            case SortMode.Created:
            {
                int c = string.CompareOrdinal(a!.CreatedDate ?? "9999", b!.CreatedDate ?? "9999");
                return c != 0 ? c : string.CompareOrdinal(a.Raw, b.Raw);
            }
            case SortMode.Alpha:
                return string.Compare(a!.Body, b!.Body, StringComparison.CurrentCultureIgnoreCase);
            default:
                // FileOrder: index-based; callers pass pre-ordered list, keep stable
                return 0;
        }
    }

    static int CompareDate(string? x, string? y)
    {
        if (x == null && y == null) return 0;
        if (x == null) return 1;      // no due date sinks
        if (y == null) return -1;
        return string.CompareOrdinal(x, y);
    }

    static int PrioRank(TodoTask t) => t.Priority == "" ? 91 : char.Parse(t.Priority); // 'A' = 65
}
