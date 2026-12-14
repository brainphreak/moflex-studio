// where things live, and running the Python backend (app/moflex_studio.py)
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MoflexStudio;

static class Paths
{
    public static readonly bool IsWin = OperatingSystem.IsWindows(), IsMac = OperatingSystem.IsMacOS(), IsLinux = OperatingSystem.IsLinux();
    public static string Exe;       // the running executable
    public static string ExeDir;    // its folder
    public static string CodeDir;   // the backend: moflex_studio.py, templates, encoder, tools
    public static string DataDir;   // writable: python, bin, settings.json, queue.json, cia_art, logs (Windows: = CodeDir)

    public static void Init()
    {
        Exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Moflex Studio");
        ExeDir = Path.GetDirectoryName(Exe) ?? AppContext.BaseDirectory;
        if (IsWin)
        {
            // unchanged from the WinForms build: everything in <exe folder>\app
            CodeDir = DataDir = Path.Combine(ExeDir, "app");
        }
        else
        {
            CodeDir = FindCodeDir();
            string over = Environment.GetEnvironmentVariable("MOFLEX_STUDIO_DATA");
            if (!string.IsNullOrWhiteSpace(over)) DataDir = over;
            else if (IsMac) DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Moflex Studio");
            else
            {
                string xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                if (string.IsNullOrWhiteSpace(xdg)) xdg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
                DataDir = Path.Combine(xdg, "moflex-studio");
            }
        }
        try { Directory.CreateDirectory(DataDir); } catch { }
    }

    // the backend next to the executable: <exe dir>/app (Windows zip, macOS bundle's Contents/MacOS/app,
    // the AppImage's usr/bin/app), or, while developing, the first folder above the exe that has app/moflex_studio.py (~/moflex-studio/app)
    static string FindCodeDir()
    {
        var cands = new List<string> { Path.Combine(ExeDir, "app") };
        foreach (var c in cands) if (File.Exists(Path.Combine(c, "moflex_studio.py"))) return Path.GetFullPath(c);
        for (var d = new DirectoryInfo(ExeDir); d != null; d = d.Parent)
        {
            string c = Path.Combine(d.FullName, "app");
            if (File.Exists(Path.Combine(c, "moflex_studio.py"))) return c;
        }
        return Path.Combine(ExeDir, "app");
    }

    public static string ExeName(string n) => IsWin ? n + ".exe" : n;

    // the .app bundle the exe runs from (macOS), or null
    public static string MacBundle()
    {
        if (!IsMac) return null;
        var d = new DirectoryInfo(ExeDir);   // .../Moflex Studio.app/Contents/MacOS
        if (d.Name == "MacOS" && d.Parent?.Name == "Contents" && d.Parent.Parent != null && d.Parent.Parent.Name.EndsWith(".app")) return d.Parent.Parent.FullName;
        return null;
    }

    // open a folder (or show a file in it) in the system's file manager
    public static void Reveal(string path, bool select)
    {
        try
        {
            if (IsWin)
                Process.Start(new ProcessStartInfo("explorer.exe", select ? "/select," + Backend.Quote(path) : Backend.Quote(path)) { UseShellExecute = false });
            else if (IsMac)
            {
                var psi = new ProcessStartInfo("open") { UseShellExecute = false };
                if (select) psi.ArgumentList.Add("-R");
                psi.ArgumentList.Add(path);
                Process.Start(psi);
            }
            else
            {
                var psi = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
                psi.ArgumentList.Add(select ? Path.GetDirectoryName(path) : path);
                Process.Start(psi);
            }
        }
        catch { }
    }
}

static class Backend
{
    public static string AppDir, Python, Script;

    public static string Quote(string a)
    {
        if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
        var sb = new StringBuilder("\"");
        int bs = 0;
        foreach (char c in a)
        {
            if (c == '\\') { bs++; continue; }
            if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
            sb.Append('\\', bs); bs = 0; sb.Append(c);
        }
        sb.Append('\\', bs * 2); sb.Append('"');
        return sb.ToString();
    }

    public static ProcessStartInfo Psi(params string[] args)
    {
        var psi = new ProcessStartInfo(Python) { UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("-u"); psi.ArgumentList.Add(Script);
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
        psi.WorkingDirectory = AppDir;
        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["MOFLEX_STUDIO_DATA"] = Paths.DataDir;
        return psi;
    }

    // run a command that prints one JSON document; throws with the backend's message on failure
    public static Task<object> Call(params string[] args)
    {
        return Task.Run(() =>
        {
            using var p = Process.Start(Psi(args));
            var errTask = p.StandardError.ReadToEndAsync();
            string o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            string e = errTask.Result;
            if (p.ExitCode != 0)
            {
                string msg = null;
                foreach (var line in o.Split('\n').Reverse())
                {
                    try { var d = J.Parse(line.Trim()); if (J.S(J.G(d, "type")) == "error") { msg = J.S(J.G(d, "message")); break; } }
                    catch { }
                }
                throw new Exception(msg ?? (e.Trim().Length > 0 ? e.Trim().Split('\n').Last() : "backend failed"));
            }
            return J.Parse(o);
        });
    }
}
