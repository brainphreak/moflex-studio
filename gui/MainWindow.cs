// Moflex Studio -- the all-in-one SUPER MOFLEX builder (the front end for app/moflex_studio.py).
// Avalonia port of the WinForms src/MoflexStudio.cs: the same tabs, controls, rules and job JSON on Windows, macOS and Linux.
using System.Diagnostics;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using SkiaSharp;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow : Window
{
    static readonly string[] VideoExt = { ".mkv", ".mp4", ".m4v", ".avi", ".mov", ".ts", ".m2ts", ".mts", ".webm", ".wmv", ".mpg", ".mpeg", ".flv", ".moflex" };
    public const string AppVersion = "2.6.4";
    // the staff-only update channel: the full bundle, unlinked on clownsec.com (latest.txt = version, md5 of the zip)
    const string UpdateBase = "https://www.clownsec.com/studio/";

    string appDir, dataDir, settingsPath, queuePath;
    Dict settings = new();
    Dict probe;                         // the source loaded in the editor
    QItem editing;                      // queue item being edited (null = new)
    readonly List<QItem> queue = new();
    QItem running; Process proc; bool stopRequested, queueActive, paused;
    string currentWork = "";
    double jobDuration; DateTime stageStart;
    string currentArtMode = "none", artUrl = "", artFile = "";
    SKBitmap artImage;                  // what picArt shows (the CIA art is drawn from it)
    string origShowDesc = "";
    string curTmdbId = "";              // TMDB id of the show/movie picked in the editor
    Dict showCarry;                     // the last queued TV episode's show info + poster, reused for the next episodes
    bool toolsReady;

    public static MainWindow Instance;

    public MainWindow()
    {
        Instance = this;
        appDir = Paths.CodeDir; dataDir = Paths.DataDir;
        settingsPath = Path.Combine(dataDir, "settings.json");
        queuePath = Path.Combine(dataDir, "queue.json");
        Backend.AppDir = appDir;
        Backend.Script = Path.Combine(appDir, "moflex_studio.py");
        Title = "Moflex Studio";
        FontSize = 12;
        Width = 984; Height = 600;
        MinWidth = 936; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try { using var s = typeof(MainWindow).Assembly.GetManifestResourceStream("icon.ico"); if (s != null) Icon = new WindowIcon(s); } catch { }
        BuildUi();
        LoadSettings();
        ClearEditor();
        LoadQueue();
        Opened += async (s, e) =>
        {
            CleanStaleWork();
            try { string ud = Path.Combine(dataDir, "update"); if (Directory.Exists(ud)) Directory.Delete(ud, true); } catch { }   // a finished update's leftovers
            await CheckTools(true);
            await RefreshIw3(null);
            await CheckUpdate(false);         // quiet: a status-bar note when there is a newer build
            if (string.IsNullOrEmpty(SnapDir)) _ = OfferIntelTorch();   // Intel Arc PC, iw3 with NVIDIA's PyTorch: offer the switch
            // files dropped on the exe: one -> editor, several -> queue; --queue forces queueing, --start runs the queue
            var args = Environment.GetCommandLineArgs().Skip(1).Where(a => !a.StartsWith("-psn_")).ToList();
            bool start = args.Remove("--start"), toQ = args.Remove("--queue");
            if (args.Count > 0 && toolsReady) await OnDrop(args.ToArray(), toQ);
            if (start && toolsReady) StartQueue();
            if (!string.IsNullOrEmpty(SnapDir)) await Snapshot();
        };
        Closing += (s, e) => OnClosing();
        HookDrop();
        trackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        trackTimer.Tick += (s, e) => { if (proc != null && !paused) Task.Run(Native.Track); };
    }
    readonly DispatcherTimer trackTimer;

    void SetStatus(string s) { lblStatus.Text = s ?? ""; }

    void UI(Action a) { try { Dispatcher.UIThread.Post(a); } catch { } }

    // work folders left behind by a crash or power cut (only when no other copy of the app is running)
    void CleanStaleWork()
    {
        try
        {
            if (Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Length > 1) return;
            long freed = 0;
            foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "moflex_studio_*"))
            {
                try
                {
                    freed += new DirectoryInfo(d).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
                    Directory.Delete(d, true);
                }
                catch { }
            }
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), "moflex_studio_*")) try { File.Delete(f); } catch { }
            if (freed > 0) Log(string.Format("Removed {0:0.0} GB of leftover work files from an earlier run.", freed / 1073741824.0));
        }
        catch { }
    }

    // files dropped anywhere on the window: one -> the editor, several (or on the queue list) -> the queue
    void HookDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (object s, DragEventArgs e) =>
        {
            e.DragEffects = e.DataTransfer.TryGetFiles() != null ? DragDropEffects.Copy : DragDropEffects.None;
        });
        AddHandler(DragDrop.DropEvent, async (object s, DragEventArgs e) =>
        {
            var files = e.DataTransfer.TryGetFiles();
            if (files == null) return;
            var paths = files.Select(f => f.TryGetLocalPath()).Where(p => !string.IsNullOrEmpty(p)).ToArray();
            if (paths.Length == 0) return;
            bool onQueue = e.Source is Visual v && (v == lvQueue || lvQueue.IsVisualAncestorOf(v));
            if (e.Source is Visual v2 && txtLog.IsVisualAncestorOf(v2)) return;
            await OnDrop(paths, onQueue);
        });
    }

    async Task<string> PickFolder(string start) => await Dialogs.PickFolder(this, start);

    // ============================================================ logging
    void Log(string s)
    {
        string t = txtLog.Text ?? "";
        if (t.Length > 200000) t = t.Substring(100000);
        txtLog.Text = t + s + Environment.NewLine;
        txtLog.CaretIndex = txtLog.Text.Length;
        if (jobLog != null)
            try { File.AppendAllText(jobLog, s + Environment.NewLine, new UTF8Encoding(false)); } catch { jobLog = null; }
    }

    // each job's log also goes to <data>/logs/<date time> <name>.log (the window keeps only the last part)
    string jobLog;
    // a tool's error output repeated over and over (FFmpeg on a damaged track prints a line per
    // packet): the first few times shown, the rest counted and summed up when the job ends
    readonly Dictionary<string, int> logRepeats = new();
    static readonly System.Text.RegularExpressions.Regex LogAddr = new(@" @ (0x)?[0-9a-fA-F]{6,}");
    void LogTool(string s)
    {
        string key = LogAddr.Replace(s, "").Trim();
        logRepeats.TryGetValue(key, out int n); logRepeats[key] = ++n;
        if (n <= 3) Log(s);
        else if (n == 4) Log("  (this line keeps repeating: the rest are counted and listed when the job ends)");
    }
    void LogRepeatsSummary()
    {
        foreach (var kv in logRepeats.Where(kv => kv.Value > 3))
            Log(string.Format("repeated: {0}  -- {1:N0} times in all", kv.Key, kv.Value));
        logRepeats.Clear();
    }
    void OpenJobLog(string name)
    {
        jobLog = null; logRepeats.Clear();
        try
        {
            string dir = Path.Combine(dataDir, "logs");
            Directory.CreateDirectory(dir);
            var bad = Path.GetInvalidFileNameChars().Concat(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }).ToHashSet();
            string safe = new string((name ?? "job").Select(c => bad.Contains(c) ? '_' : c).ToArray());
            if (safe.Length > 80) safe = safe.Substring(0, 80);
            jobLog = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd HHmmss") + " " + safe + ".log");
            // keep the newest 100
            foreach (var old in new DirectoryInfo(dir).GetFiles("*.log").OrderByDescending(f => f.Name).Skip(99))
                try { old.Delete(); } catch { }
        }
        catch { jobLog = null; }
    }

    // ============================================================ closing
    bool closed;
    public void OnClosing()
    {
        if (closed) return;
        closed = true;
        if (queueActive)
        {
            // closing stops the running job (nothing half-written is left at the output)
            stopRequested = true;
            if (proc != null) Native.KillJob(proc);
            if (running != null) running.Status = "Pending";
        }
        running = null;
        SaveQueue();
        try { if (txtToken.Tx().Trim() != J.S(J.G(settings, "tmdb_token"))) SaveSettings(); } catch { }
        try { RememberOutDir(txtOutDir.Tx().Trim()); } catch { }
    }

    void FlashWindow()
    {
        try { if (!IsActive) Native.Flash(TryGetPlatformHandle()?.Handle ?? IntPtr.Zero); } catch { }
    }

    public static void Report(Exception ex, bool fatal)
    {
        try
        {
            string log = Path.Combine(Paths.DataDir ?? AppContext.BaseDirectory, "error.log");
            File.AppendAllText(log, string.Format("==== {0:yyyy-MM-dd HH:mm:ss}{1}\n{2}\n", DateTime.Now, fatal ? "  (fatal)" : "", ex), new UTF8Encoding(false));
        }
        catch { }
        try
        {
            var f = Instance;
            string where = Paths.IsWin ? "app\\error.log" : Path.Combine(Paths.DataDir, "error.log");
            if (f != null) Dispatcher.UIThread.Post(() => f.SetStatus("Something went wrong (" + ex.GetType().Name + ": " + ex.Message + "). Details are in " + where + ". The queue keeps running."));
        }
        catch { }
    }
}
