using System.Threading;

namespace SimpleTaskWin;

static class Program
{
    public static Mutex? InstanceMutex;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--test")) return RunTests();

        bool createdNew;
        InstanceMutex = new Mutex(true, "Local\\SimpleTaskWin.SingleInstance", out createdNew);
        if (!createdNew)
        {
            // activate existing window
            SingleInstance.Show?.Invoke();
            return 0;
        }

        Native.SetCurrentProcessExplicitAppUserModelID("SimpleTaskWin");
        ApplicationConfiguration.Initialize();
        AppConfig.DetectPortableDir();
        Application.Run(new MainForm(args.FirstOrDefault(a => !a.StartsWith("--"))));
        return 0;
    }

    // Hook the "activate existing" path without DI ceremony
    internal static class SingleInstance
    {
        public static Action? Show;
    }

    // ---------- logic self-test: SimpleTaskWin.exe --test ----------
    static int RunTests()
    {
        if (Native.AttachConsole(Native.ATTACH_PARENT_PROCESS))
        {
            var stdout = Console.OpenStandardOutput();
            Console.SetOut(new StreamWriter(stdout) { AutoFlush = true });
        }
        int fails = 0;
        void Check(bool ok, string name)
        {
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
            if (!ok) fails++;
        }

        // parse
        var t = new TodoTask("(A) 2025-01-02 Pay rent +home @bank due:2025-01-31 t:2025-01-10 rec:1m h:0");
        Check(t.Priority == "A", "priority");
        Check(t.CreatedDate == "2025-01-02", "created date");
        Check(t.Due == "2025-01-31", "due");
        Check(t.Threshold == "2025-01-10", "threshold");
        Check(t.Recurrence == "1m", "rec");
        Check(!t.IsHidden, "h:0 not hidden");
        Check(t.Contexts().SequenceEqual(new[] { "bank" }), "contexts");
        Check(t.Projects().SequenceEqual(new[] { "home" }), "projects");
        Check(t.Body == "Pay rent +home @bank due:2025-01-31 t:2025-01-10 rec:1m h:0", "body");

        // completed parse
        var d = new TodoTask("x 2025-02-01 2025-01-02 (B) done thing");
        Check(d.IsCompleted, "completed parse");
        Check(d.CompletionDate == "2025-02-01", "completion date");
        Check(d.CreatedDate == "2025-01-02", "completed created date");
        Check(d.Priority == "B", "completed priority");
        Check(TodoTask.UncompletedRaw(d.Raw) == "2025-01-02 (B) done thing", "uncomplete keeps created");

        // complete + recurrence from completion date
        var t2 = new TodoTask("(A) 2025-01-02 task due:2025-01-31 rec:1m");
        var c = t2.CompleteRaw("2025-02-05");
        Check(c == "x 2025-02-05 (A) 2025-01-02 task due:2025-01-31 rec:1m", "complete raw");
        var ct = new TodoTask(c!);
        Check(ct.CompletionDate == "2025-02-05" && ct.CreatedDate == "2025-01-02", "completed fields");

        // recurrence successor: original text, created = completion date, due advanced
        var next = t2.RecurrenceNextRaw("2025-02-05");
        Check(next == "(A) 2025-02-05 task due:2025-03-05 rec:1m", "rec 1m from completion");

        // recurrence '+' from original due
        var t3 = new TodoTask("2025-01-01 bill pay +bills due:2025-01-15 rec:+1m");
        var n3 = t3.RecurrenceNextRaw("2025-01-20");
        Check(n3 == "2025-01-20 bill pay +bills due:2025-02-15 rec:+1m", "rec +1m from original due");

        // rec weekday
        var t4 = new TodoTask("standup due:2025-01-06 rec:1b"); // Monday
        var n4 = t4.RecurrenceNextRaw("2025-01-06");
        Check(n4 == "standup due:2025-01-07 rec:1b", "rec 1b from Monday");

        // no created date -> successor keeps none
        var t6 = new TodoTask("plain due:2025-01-06 rec:1d");
        var n6 = t6.RecurrenceNextRaw("2025-01-06");
        Check(n6 == "plain due:2025-01-07 rec:1d", "rec keeps no created");

        // priority edit
        Check(TodoTask.WithPriority("task x", "C") == "(C) task x", "set priority");
        Check(TodoTask.WithPriority("(A) task", "D") == "(D) task", "replace priority");
        Check(TodoTask.WithPriority("(A) task", "") == "task", "strip priority");
        Check(TodoTask.WithPriority("x 2025-02-05 (A) 2025-01-02 task", "") == "x 2025-02-05 2025-01-02 task",
            "strip priority from completed");

        // due upsert
        Check(TodoTask.WithDue("task due:2025-01-01 x", "2025-02-02") == "task due:2025-02-02 x", "replace due");
        Check(TodoTask.WithDue("task", "2025-02-02") == "task due:2025-02-02", "append due");
        Check(TodoTask.WithDue("task due:2025-01-01", null) == "task", "remove due");

        // defer
        var t5 = new TodoTask("thing due:2025-01-31");
        Check(t5.DeferRaw("1w", false) == "thing due:2025-02-07", "defer 1w");

        // created-date insert keeps priority
        Check(TodoTask.WithCreatedDate("(A) hello", "2025-03-04") == "(A) 2025-03-04 hello", "created after prio");
        Check(TodoTask.WithCreatedDate("hello", "2025-03-04") == "2025-03-04 hello", "created plain");
        Check(TodoTask.WithCreatedDate("2025-01-01 hello", "2025-03-04") == "2025-03-04 hello", "created replace");

        // ext replace case-insensitive
        Check(TodoTask.UpsertExt("t DUE:2025-01-01", "due", "2025-05-05") == "t due:2025-05-05", "case-insensitive ext");

        // uuid: stored at end, stripped for display
        var rawU = TodoTask.WithUuid("(A) hello @work", "12345678-1234-1234-1234-1234567890ab");
        Check(rawU == "(A) hello @work uuid:12345678-1234-1234-1234-1234567890ab", "uuid append");
        var tU = new TodoTask(rawU);
        Check(tU.Uuid == "12345678-1234-1234-1234-1234567890ab", "uuid read");
        Check(TodoTask.StripUuid(tU.Body) == "hello @work", "uuid stripped from body");
        Check(TodoTask.StripUuid("no token here") == "no token here", "strip no-op");

        Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILURES");
        return fails == 0 ? 0 : 1;
    }
}
