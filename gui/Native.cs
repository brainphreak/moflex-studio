// the processes a job starts: they die with the app, Pause freezes them, Stop kills them.
// Windows: a Job object (KILL_ON_JOB_CLOSE) + NtSuspend/ResumeProcess, and the Mobiclip encoder's window is hidden.
// macOS / Linux: the backend's process tree (plus the Mobiclip encoder and wine processes, which under Wine are not
// children of the backend) gets SIGSTOP / SIGCONT / SIGKILL.
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MoflexStudio;

static class Native
{
    // ------------------------------------------------------------------ Windows
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int cls, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, int len);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] struct IO_COUNTERS { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    { public JOBOBJECT_BASIC_LIMIT_INFORMATION Basic; public IO_COUNTERS Io; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }
    static IntPtr job = IntPtr.Zero;
    [DllImport("kernel32.dll")] static extern bool QueryInformationJobObject(IntPtr job, int cls, IntPtr info, int len, IntPtr ret);
    [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr h);
    [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr h);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h, bool invert);

    // ------------------------------------------------------------------ Unix
    [DllImport("libc", SetLastError = true, EntryPoint = "kill")] static extern int sys_kill(int pid, int sig);
    static int SIGKILL = 9, SIGSTOP = OperatingSystem.IsLinux() ? 19 : 17, SIGCONT = OperatingSystem.IsLinux() ? 18 : 19;

    static Process jobProc;                         // the running backend
    static readonly HashSet<int> seen = new();      // every process seen in the job's tree (Unix)

    // every process the backend starts (ffmpeg, RunAsDate, the encoder) dies with this app
    public static void KillWithApp(Process p)
    {
        jobProc = p;
        lock (seen) seen.Clear();
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            if (job == IntPtr.Zero)
            {
                job = CreateJobObject(IntPtr.Zero, null);
                var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                info.Basic.LimitFlags = 0x2000;   // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                SetInformationJobObject(job, 9, ref info, Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>());
            }
            AssignProcessToJobObject(job, p.Handle);
        }
        catch { }
    }

    static List<int> WinJobPids()
    {
        var pids = new List<int>();
        if (job == IntPtr.Zero) return pids;
        int size = 8 + IntPtr.Size * 512;
        IntPtr buf = Marshal.AllocHGlobal(size);
        try
        {
            if (QueryInformationJobObject(job, 3, buf, size, IntPtr.Zero))     // JobObjectBasicProcessIdList
            {
                int n = Marshal.ReadInt32(buf, 4);
                for (int i = 0; i < n; i++) pids.Add((int)Marshal.ReadIntPtr(buf, 8 + i * IntPtr.Size).ToInt64());
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
        return pids;
    }

    // ---- Unix process table: pid -> (ppid, command line)
    static Dictionary<int, (int ppid, string cmd)> ProcTable()
    {
        var t = new Dictionary<int, (int, string)>();
        try
        {
            if (OperatingSystem.IsLinux())
            {
                foreach (var dir in Directory.GetDirectories("/proc"))
                {
                    if (!int.TryParse(Path.GetFileName(dir), out int pid)) continue;
                    try
                    {
                        string stat = File.ReadAllText(Path.Combine(dir, "stat"));
                        int rp = stat.LastIndexOf(')');
                        var f = stat.Substring(rp + 2).Split(' ');
                        int ppid = int.Parse(f[1]);
                        string cmd = File.ReadAllText(Path.Combine(dir, "cmdline")).Replace('\0', ' ').Trim();
                        if (cmd == "") cmd = stat.Substring(stat.IndexOf('(') + 1, rp - stat.IndexOf('(') - 1);
                        t[pid] = (ppid, cmd);
                    }
                    catch { }
                }
            }
            else
            {
                var psi = new ProcessStartInfo("ps", "-axo pid=,ppid=,command=") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                using var p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(3000);
                foreach (var line in o.Split('\n'))
                {
                    var s = line.Trim(); if (s == "") continue;
                    var parts = s.Split((char[])null, 3, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 2 || !int.TryParse(parts[0], out int pid) || !int.TryParse(parts[1], out int ppid)) continue;
                    t[pid] = (ppid, parts.Length > 2 ? parts[2] : "");
                }
            }
        }
        catch { }
        return t;
    }

    static bool IsEncoderCmd(string cmd) => cmd.Contains("MobiclipMulticoreEncoder", StringComparison.OrdinalIgnoreCase);
    static bool IsWineCmd(string cmd)
    {
        string c = cmd.ToLowerInvariant();
        return c.Contains("wineserver") || c.Contains("wine-preloader") || c.Contains("wine64") || c.Contains("/wine ") || c.EndsWith("/wine") || c.Contains("winedevice") || c.Contains("services.exe") && c.Contains("wine");
    }

    // the job's processes now: the backend and its descendants, the Mobiclip encoder (found by name: under
    // Wine it isn't a child), and wine processes that were once in the tree
    static List<int> UnixJobPids()
    {
        var res = new List<int>();
        var p = jobProc;
        int root = -1;
        try { if (p != null && !p.HasExited) root = p.Id; } catch { }
        var t = ProcTable();
        var tree = new HashSet<int>();
        if (root > 0 && t.ContainsKey(root))
        {
            tree.Add(root);
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var kv in t) if (!tree.Contains(kv.Key) && tree.Contains(kv.Value.ppid)) { tree.Add(kv.Key); grew = true; }
            }
        }
        lock (seen)
        {
            foreach (var pid in tree) seen.Add(pid);
            foreach (var kv in t)
            {
                // the encoder by name; Studio's own Wine (macOS: <data>/wine/...) by its path
                if (IsEncoderCmd(kv.Value.cmd) || (Paths.DataDir != null && kv.Value.cmd.Contains(Path.Combine(Paths.DataDir, "wine") + "/")))
                { tree.Add(kv.Key); seen.Add(kv.Key); }
                else if (seen.Contains(kv.Key) && (IsWineCmd(kv.Value.cmd) || IsEncoderCmd(kv.Value.cmd))) tree.Add(kv.Key);
            }
            // forget pids that are gone (they may be reused)
            seen.RemoveWhere(x => !t.ContainsKey(x));
        }
        int me = Environment.ProcessId;
        foreach (var x in tree) if (x != me && x > 1) res.Add(x);
        return res;
    }

    // called now and then while a job runs: remembers the job's wine processes (they get reparented)
    public static void Track() { if (!OperatingSystem.IsWindows() && jobProc != null) UnixJobPids(); }

    // pause = freeze every process of the running job where it is; resume continues exactly there
    public static int SetJobSuspended(bool suspend)
    {
        int n = 0;
        if (OperatingSystem.IsWindows())
        {
            foreach (int pid in WinJobPids())
            {
                try { using var p = Process.GetProcessById(pid); if (suspend) NtSuspendProcess(p.Handle); else NtResumeProcess(p.Handle); n++; }
                catch { }
            }
            return n;
        }
        var pids = UnixJobPids();
        // stop parents first (they can't restart what is stopped); continue children first
        if (!suspend) pids.Reverse();
        foreach (int pid in pids) if (sys_kill(pid, suspend ? SIGSTOP : SIGCONT) == 0) n++;
        return n;
    }

    // Stop / closing the app: the backend's whole tree and the encoder
    public static void KillJob(Process p)
    {
        if (OperatingSystem.IsWindows())
        {
            try { if (p != null) Process.Start(new ProcessStartInfo("taskkill", "/F /T /PID " + p.Id) { CreateNoWindow = true, UseShellExecute = false }).WaitForExit(5000); } catch { }
            try { Process.Start(new ProcessStartInfo("taskkill", "/F /IM MobiclipMulticoreEncoder.exe") { CreateNoWindow = true, UseShellExecute = false }).WaitForExit(5000); } catch { }
            return;
        }
        List<int> pids = new();
        try { pids = UnixJobPids(); } catch { }
        foreach (int pid in pids) { sys_kill(pid, SIGCONT); sys_kill(pid, SIGKILL); }
        try { if (p != null && !p.HasExited) p.Kill(entireProcessTree: true); } catch { }
    }

    // the Mobiclip encoder pops up its own window even when started hidden: hide each window once when it
    // appears (it goes to the tray); if the user opens it from the tray it is left alone. Windows only.
    static readonly HashSet<IntPtr> hiddenOnce = new();
    public static void ResetHidden() { hiddenOnce.Clear(); }
    public static void HideEncoderWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        var pids = new HashSet<int>();
        foreach (var p in Process.GetProcessesByName("MobiclipMulticoreEncoder")) { pids.Add(p.Id); p.Dispose(); }
        if (pids.Count == 0) return;
        EnumWindows((h, l) => { GetWindowThreadProcessId(h, out int pid); if (pids.Contains(pid) && IsWindowVisible(h) && hiddenOnce.Add(h)) ShowWindow(h, 0); return true; }, IntPtr.Zero);
    }

    public static void Flash(IntPtr hwnd) { if (OperatingSystem.IsWindows() && hwnd != IntPtr.Zero) try { FlashWindow(hwnd, true); } catch { } }

    [DllImport("libc", EntryPoint = "chmod", SetLastError = true)] static extern int sys_chmod(string path, int mode);
    public static void MakeExecutable(string path)
    {
        if (OperatingSystem.IsWindows()) return;
        try { File.SetUnixFileMode(path, File.GetUnixFileMode(path) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute); }
        catch { sys_chmod(path, 0x1ED); }   // 0755
    }
}
