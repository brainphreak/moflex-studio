// settings.json, the tools Studio needs (its own Python + ffmpeg + the open encoder, downloaded the first time),
// and the self-update
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    // ---- downloads, per system (Windows: as before)
    static readonly bool Arm = RuntimeInformation.OSArchitecture == Architecture.Arm64;
    const string PyUrlWin = "https://www.python.org/ftp/python/3.11.9/python-3.11.9-embed-amd64.zip";
    const string FfUrlWin = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
    const string PyStandalone = "https://github.com/astral-sh/python-build-standalone/releases/download/20261211/cpython-3.11.18+20261211-{0}-install_only.tar.gz";
    static string PyUrl => Paths.IsWin ? PyUrlWin
        : string.Format(PyStandalone, Paths.IsMac ? (Arm ? "aarch64-apple-darwin" : "x86_64-apple-darwin") : "x86_64-unknown-linux-gnu");
    // ffmpeg + ffprobe for macOS / Linux: two zips of one binary each (martin-riedl.de, pinned builds of 9.1)
    static string FfBase => Paths.IsMac
        ? (Arm ? "https://ffmpeg.martin-riedl.de/download/macos/arm64/1795207104_9.1/" : "https://ffmpeg.martin-riedl.de/download/macos/amd64/1795212433_9.1/")
        : "https://ffmpeg.martin-riedl.de/download/linux/amd64/1795205506_9.1/";
    // the open moflex encoder (Mobipeg-MOFLEX + clownsec patches, GPL-2.0; source: github.com/brainphreak/clownsec-moflex-encoder)
    static string OpenEncUrl => "https://www.clownsec.com/studio/tools/moflex-ffmpeg-" +
        (Paths.IsWin ? "windows-x64" : Paths.IsMac ? (Arm ? "macos-arm64" : "macos-x64") : "linux-x64") + ".zip";
    // its version: a copy older than this (no or another moflex-ffmpeg.version beside it) is replaced
    // 2 = 3D pairs share a timestamp, seek points only on a left picture (eyes a frame apart after a seek)
    const string OpenEncVer = "2";

    static readonly HttpClient http = MakeHttp();
    static HttpClient MakeHttp()
    {
        var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromMinutes(30) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("MoflexStudio/" + AppVersion);
        return h;
    }

    // ============================================================ settings
    bool loadingSettings;
    void LoadSettings()
    {
        try { if (File.Exists(settingsPath)) settings = (Dict)J.Parse(File.ReadAllText(settingsPath, Encoding.UTF8)); }
        catch (Exception ex) { SetStatus("settings.json could not be read: " + ex.Message); }
        settings ??= new Dict();
        txtToken.Text = J.S(J.G(settings, "tmdb_token"));
        int br = J.I(J.G(settings, "default_bitrate")); if (br >= 200) numDefBitrate.Value = Math.Min(8000, br);
        txtDefOut.Text = J.S(J.G(settings, "default_output"));
        chkRememberOut.IsChecked = !J.Has(settings, "remember_output") || J.B(J.G(settings, "remember_output"));
        loadingSettings = true;
        try { SelectItem(cmbEncoder, J.S(J.G(settings, "encoder")) == "open" ? "open" : "mobiclip"); }
        finally { loadingSettings = false; }
    }

    string EncoderChoice() => cmbEncoder?.SelectedItem is Item it ? (string)it.Tag : "mobiclip";
    string OpenEncVersion() { try { return File.ReadAllText(OpenEncPath() + ".version").Trim(); } catch { return ""; } }
    string BinDir() => ToolPath("ffmpeg_dir", Path.Combine(dataDir, "bin"));
    string OpenEncPath() => Path.Combine(BinDir(), Paths.ExeName("moflex-ffmpeg"));

    // where a new job's output goes: the last folder used (if remembered), else the default from Settings
    string DefaultOutDir()
    {
        if (chkRememberOut != null && chkRememberOut.On() && J.Has(settings, "last_output")) return J.S(J.G(settings, "last_output"));
        return txtDefOut.Tx().Trim();
    }

    void RememberOutDir(string dir)
    {
        if (!chkRememberOut.On() || (J.Has(settings, "last_output") && J.S(J.G(settings, "last_output")) == dir)) return;
        settings["last_output"] = dir;
        try { SaveSettings(); } catch { }
    }

    void SaveSettings()
    {
        settings["tmdb_token"] = txtToken.Tx().Trim();
        settings["default_bitrate"] = (int)numDefBitrate.V();
        settings["default_output"] = txtDefOut.Tx().Trim();
        settings["remember_output"] = chkRememberOut.On();
        settings["encoder"] = EncoderChoice();
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(settingsPath, J.Dump(settings), new UTF8Encoding(false));
    }

    string ToolPath(string key, string def)
    {
        string v = J.S(J.G(settings, key));
        return v != "" ? v : def;
    }

    void FindPython()
    {
        string emb = Paths.IsWin ? Path.Combine(dataDir, "python", "python.exe") : Path.Combine(dataDir, "python", "bin", "python3");
        string cfg = J.S(J.G(settings, "python"));
        Backend.Python = cfg != "" ? cfg : emb;
    }

    // ============================================================ tools
    bool downloadAll;   // the Download button: optional tools too (the open encoder)
    async Task CheckTools(bool download)
    {
        FindPython();
        string bin = BinDir();
        bool py = File.Exists(Backend.Python);
        bool ff = File.Exists(Path.Combine(bin, Paths.ExeName("ffmpeg"))) && File.Exists(Path.Combine(bin, Paths.ExeName("ffprobe")));
        bool oeAny = File.Exists(OpenEncPath());
        bool oe = oeAny && OpenEncVersion() == OpenEncVer;   // an older one counts as missing: it's replaced
        bool wantOe = EncoderChoice() == "open" || downloadAll;
        if (download && (!py || !ff || (!oe && (wantOe || oeAny))))
        {
            btnDownload.IsEnabled = false;
            try
            {
                if (!py)
                {
                    if (Paths.IsWin) await Fetch(PyUrl, "Python 3.11 (embeddable)", Path.Combine(dataDir, "python"), null);
                    else await FetchTarGz(PyUrl, "Python 3.11 (python-build-standalone)", dataDir);    // its top folder is python/
                }
                if (!ff)
                {
                    if (Paths.IsWin) await Fetch(FfUrlWin, "ffmpeg (gyan.dev release essentials)", Path.Combine(dataDir, "bin"), new[] { "ffmpeg.exe", "ffprobe.exe" });
                    else
                    {
                        await Fetch(FfBase + "ffmpeg.zip", "ffmpeg (martin-riedl.de)", Path.Combine(dataDir, "bin"), new[] { "ffmpeg" });
                        await Fetch(FfBase + "ffprobe.zip", "ffprobe (martin-riedl.de)", Path.Combine(dataDir, "bin"), new[] { "ffprobe" });
                    }
                }
                if (!oe && (wantOe || oeAny))
                {
                    await Fetch(OpenEncUrl, oeAny ? "the open moflex encoder (update)" : "the open moflex encoder", Path.GetDirectoryName(OpenEncPath()), new[] { Paths.ExeName("moflex-ffmpeg") });
                    File.WriteAllText(OpenEncPath() + ".version", OpenEncVer);
                }
                SetStatus("Tools downloaded.");
            }
            catch (Exception ex) { SetStatus("Download failed: " + ex.Message + "  (Settings > Download missing tools to retry)"); }
            finally { btnDownload.IsEnabled = true; pbTools.IsVisible = false; }
            await CheckTools(false);
            return;
        }
        string enc = Path.Combine(ToolPath("encoder_dir", Path.Combine(appDir, "encoder")), "MobiclipMulticoreEncoder.exe");
        string rad = ToolPath("runasdate", Path.Combine(appDir, "RunAsDate.exe"));
        string lic = ToolPath("license", Path.Combine(appDir, "User_CTR.lic"));
        static string ok(bool b) => b ? "OK     " : "MISSING";
        bool mc = File.Exists(enc) && File.Exists(rad) && File.Exists(lic);
        toolsText = string.Format("{0}  Python        {1}\n{2}  ffmpeg        {3}\n{4}  Mobiclip      {5}\n{6}  open encoder  {7}",
            ok(py), RelApp(Backend.Python), ok(ff), RelApp(bin),
            ok(mc), mc ? RelApp(Path.GetDirectoryName(enc)) + "  (+ RunAsDate, licence)"
                : (File.Exists(enc) ? "" : "encoder ") + (File.Exists(rad) ? "" : "RunAsDate ") + (File.Exists(lic) ? "" : "licence ") + "missing",
            oe ? "OK     " : "-      ", oe ? RelApp(OpenEncPath())
                : oeAny ? "an older version: Download missing tools updates it" : "not installed (optional: Download missing tools)");
        toolsNote = mc || oe ? "" : "No moflex encoder: video files can't be converted (moflex editing still works). Download missing tools gets the open one.";
        UpdateToolsLabel();
        toolsReady = py && ff;
        btnAdd.IsEnabled = btnOpen.IsEnabled = toolsReady;       // adding files is fine while the queue runs
        btnStart.IsEnabled = toolsReady && !queueActive;
        if (!toolsReady) { SetStatus("Python / ffmpeg missing: Settings > Download missing tools."); tabs.SelectedIndex = TabSettings; }
        else if ((lblStatus.Text ?? "") == "" || (lblStatus.Text ?? "").StartsWith("Tools")) SetStatus("Ready. " + (File.Exists(enc) ? "" : "(Mobiclip encoder missing: only moflex editing works.)"));
    }

    string toolsText = "", toolsNote = "";
    void UpdateToolsLabel()
    {
        string iw3 = iw3Status == null ? "...      iw3 (2D->3D) checking"
            : J.B(J.G(iw3Status, "installed"))
                ? "OK       iw3 2D->3D    " + RelApp(J.S(J.G(iw3Status, "dir"))) + "  (" + J.A(J.G(iw3Status, "catalog")).Count(m => J.B(J.G(m, "have"))) + " depth models)"
                : "-        iw3 2D->3D    not installed (optional)";
        lblTools.Text = toolsText + "\n" + iw3 + (toolsNote != "" ? "\n" + toolsNote : "");
    }

    // a path shown short: "app..." inside the app folder (Windows: also the data), "data..." in the data folder
    string RelApp(string x)
    {
        var cmp = Paths.IsWin ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (x.StartsWith(appDir, cmp)) return "app" + x.Substring(appDir.Length);
        if (x.StartsWith(dataDir, cmp)) return "data" + x.Substring(dataDir.Length);
        return x;
    }

    // ---- downloading with progress
    async Task Download(string url, string file, string what)
    {
        pbTools.IsVisible = true; pbTools.Value = 0;
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? -1, got = 0;
        using var src = await resp.Content.ReadAsStreamAsync();
        using var dst = File.Create(file);
        var buf = new byte[1 << 16];
        var last = DateTime.MinValue;
        int n;
        while ((n = await src.ReadAsync(buf)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, n));
            got += n;
            if ((DateTime.Now - last).TotalMilliseconds > 150)
            {
                last = DateTime.Now;
                pbTools.Value = total > 0 ? Math.Max(0, Math.Min(100, got * 100.0 / total)) : 0;
                SetStatus(string.Format(J.CI, "Downloading {0}... {1:0.0} / {2:0.0} MB", what, got / 1048576.0, Math.Max(0, total) / 1048576.0));
            }
        }
    }

    async Task Fetch(string url, string what, string destDir, string[] only)
    {
        string tmp = Path.Combine(Path.GetTempPath(), "moflex_studio_dl_" + Guid.NewGuid().ToString("N") + ".zip");
        SetStatus("Downloading " + what + "...");
        try
        {
            await Download(url, tmp, what);
            SetStatus("Unpacking " + what + "...");
            await Task.Run(() =>
            {
                Directory.CreateDirectory(destDir);
                using (var z = ZipFile.OpenRead(tmp))
                    foreach (var e in z.Entries)
                    {
                        if (e.Name == "") continue;
                        if (only != null)
                        {
                            if (only.Contains(e.Name, StringComparer.OrdinalIgnoreCase))
                            {
                                string p = Path.Combine(destDir, e.Name);
                                e.ExtractToFile(p, true);
                                Native.MakeExecutable(p);
                            }
                        }
                        else
                        {
                            string p = Path.GetFullPath(Path.Combine(destDir, e.FullName.Replace('\\', '/')));
                            if (!p.StartsWith(Path.GetFullPath(destDir))) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(p));
                            e.ExtractToFile(p, true);
                        }
                    }
            });
        }
        finally { try { File.Delete(tmp); } catch { } }
    }

    // python-build-standalone: a .tar.gz whose top folder is python/ (unpacked into destDir: destDir/python/bin/python3)
    async Task FetchTarGz(string url, string what, string destDir)
    {
        string tmp = Path.Combine(Path.GetTempPath(), "moflex_studio_dl_" + Guid.NewGuid().ToString("N") + ".tar.gz");
        SetStatus("Downloading " + what + "...");
        try
        {
            await Download(url, tmp, what);
            SetStatus("Unpacking " + what + "...");
            await Task.Run(() =>
            {
                Directory.CreateDirectory(destDir);
                string part = Path.Combine(destDir, "python.partial");
                if (Directory.Exists(part)) Directory.Delete(part, true);
                Directory.CreateDirectory(part);
                using (var fs = File.OpenRead(tmp))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                    TarFile.ExtractToDirectory(gz, part, true);
                string top = Path.Combine(part, "python"), dest = Path.Combine(destDir, "python");
                if (!File.Exists(Path.Combine(top, "bin", "python3"))) throw new Exception("the Python download has no python/bin/python3 in it");
                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                Directory.Move(top, dest);
                Directory.Delete(part, true);
            });
        }
        finally { try { File.Delete(tmp); } catch { } }
    }

    // ============================================================ self-update
    static async Task<string> HttpText(string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url + "?t=" + DateTime.UtcNow.Ticks);   // never a cached latest.txt
        req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
        using var resp = await http.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync();
    }

    static bool Newer(string a, string b)   // a > b, "1.10" > "1.9"
    {
        if (!Version.TryParse(a, out var va) || !Version.TryParse(b, out var vb)) return false;
        return va > vb;
    }

    // per system: the file that says what's newest, and the download it describes
    static string UpdateInfo => Paths.IsWin ? "latest.txt" : Paths.IsMac ? "latest-macos.txt" : "latest-linux.txt";
    // macOS: two builds; latest-macos.txt = version, md5 of the arm64 zip, md5 of the x64 zip
    static string UpdateFile => Paths.IsWin ? "Moflex.Studio.zip" : Paths.IsMac ? (Arm ? "Moflex.Studio-macos-arm64.zip" : "Moflex.Studio-macos-x64.zip") : "Moflex.Studio-x86_64.AppImage";
    static int UpdateMd5Line => Paths.IsMac && !Arm ? 2 : 1;

    async Task CheckUpdate(bool interactive)
    {
        string txt;
        try { txt = await HttpText(UpdateBase + UpdateInfo); }
        catch (Exception ex) { if (interactive) SetStatus("Couldn't check for updates: " + ex.Message); return; }
        var lines = txt.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l != "").ToArray();
        int ml = UpdateMd5Line;
        if (lines.Length <= ml || !Regex.IsMatch(lines[ml], "^[0-9a-fA-F]{32}$")) { if (interactive) SetStatus("The update information on the server is unreadable."); return; }
        updateVer = lines[0]; updateMd5 = lines[ml].ToLowerInvariant();
        if (!Newer(updateVer, AppVersion))
        {
            lblVersion.Text = "Version " + AppVersion;
            if (interactive) SetStatus("Moflex Studio " + AppVersion + " is the newest version.");
            return;
        }
        lblVersion.Text = AppVersion + " -> " + updateVer;
        btnUpdate.SetText("Update to " + updateVer);
        if (!interactive) { SetStatus("Moflex Studio " + updateVer + " is available: Settings > Update to " + updateVer + "."); return; }
        if (queueActive) { SetStatus("Finish or stop the queue first: updating restarts the app."); return; }
        if (Paths.IsLinux && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPIMAGE")))
        {
            await MsgBox.Show(this, "Moflex Studio " + updateVer + " is available (you have " + AppVersion + ").\n\n" +
                "This copy isn't running from an AppImage, so it can't update itself. Download the new version from:\n" + UpdateBase + UpdateFile,
                "Update Moflex Studio", "OK");
            return;
        }
        if (Paths.IsMac && Paths.MacBundle() == null)
        {
            await MsgBox.Show(this, "Moflex Studio " + updateVer + " is available (you have " + AppVersion + ").\n\n" +
                "This copy isn't running from Moflex Studio.app, so it can't update itself. Download the new version from:\n" + UpdateBase + UpdateFile,
                "Update Moflex Studio", "OK");
            return;
        }
        if (await MsgBox.Show(this, "Moflex Studio " + updateVer + " is available (you have " + AppVersion + ").\n\n" +
            "Update now? It downloads the new version (about 10 MB) and restarts the app. Your settings, queue and tools are kept.",
            "Update Moflex Studio", "Yes", "No") != "Yes") return;
        await InstallUpdate();
    }

    static async Task<string> Md5Of(string file) => await Task.Run(() =>
    {
        using var md5 = MD5.Create(); using var fs = File.OpenRead(file);
        return Convert.ToHexString(md5.ComputeHash(fs)).ToLowerInvariant();
    });

    async Task InstallUpdate()
    {
        string ud = Path.Combine(dataDir, "update");
        btnUpdate.IsEnabled = false;
        try
        {
            if (Directory.Exists(ud)) Directory.Delete(ud, true);
            Directory.CreateDirectory(ud);
            int pid = Environment.ProcessId;
            if (Paths.IsWin)
            {
                string root = Paths.ExeDir;
                string zip = Path.Combine(ud, "Moflex.Studio.zip"), staged = Path.Combine(ud, "staged");
                await Download(UpdateBase + "Moflex.Studio.zip?v=" + Uri.EscapeDataString(updateVer), zip, "Moflex Studio " + updateVer);
                SetStatus("Checking the download...");
                if (await Md5Of(zip) != updateMd5) throw new Exception("the download was damaged (checksum mismatch); try again");
                SetStatus("Unpacking...");
                await Task.Run(() => ZipFile.ExtractToDirectory(zip, staged));
                string top = Path.Combine(staged, "Moflex Studio");
                if (!File.Exists(Path.Combine(top, "Moflex Studio.exe"))) throw new Exception("the update has no Moflex Studio.exe in it");
                File.Delete(zip);
                // the running exe can't overwrite itself: a script waits for this process to end, copies the
                // new files over the install (settings, queue, python and ffmpeg aren't in the bundle, so they stay),
                // starts the new version and removes the staging folder
                string cmd = Path.Combine(ud, "update.cmd");
                File.WriteAllText(cmd, string.Join("\r\n", new[] {
                    "@echo off",
                    ":wait",
                    "tasklist /FI \"PID eq " + pid + "\" 2>nul | find \"" + pid + "\" >nul && (timeout /t 1 /nobreak >nul & goto wait)",
                    "robocopy \"" + top + "\" \"" + root + "\" /E /R:5 /W:1 /NFL /NDL /NJH /NJS /NP >nul",
                    "start \"\" \"" + Path.Combine(root, "Moflex Studio.exe") + "\"",
                    "cd /d \"" + root + "\"",
                    "rd /s /q \"" + ud + "\"" }) + "\r\n", Encoding.ASCII);
                Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = root });
            }
            else if (Paths.IsMac)
            {
                // the zip holds Moflex Studio.app: unpacked with ditto (keeps the bundle's links and modes), then a script
                // waits for this process to end, swaps the bundle and opens the new one
                string bundle = Paths.MacBundle();
                string zip = Path.Combine(ud, UpdateFile), staged = Path.Combine(ud, "staged");
                await Download(UpdateBase + UpdateFile + "?v=" + Uri.EscapeDataString(updateVer), zip, "Moflex Studio " + updateVer);
                SetStatus("Checking the download...");
                if (await Md5Of(zip) != updateMd5) throw new Exception("the download was damaged (checksum mismatch); try again");
                SetStatus("Unpacking...");
                Directory.CreateDirectory(staged);
                var dp = Process.Start(new ProcessStartInfo("/usr/bin/ditto", "-x -k " + Sh(zip) + " " + Sh(staged)) { UseShellExecute = false });
                await dp.WaitForExitAsync();
                if (dp.ExitCode != 0) throw new Exception("the update could not be unpacked");
                string app = Path.Combine(staged, "Moflex Studio.app");
                if (!Directory.Exists(app)) app = Directory.GetDirectories(staged, "*.app").FirstOrDefault();
                if (app == null || !Directory.Exists(Path.Combine(app, "Contents", "MacOS"))) throw new Exception("the update has no Moflex Studio.app in it");
                File.Delete(zip);
                string sh = Path.Combine(ud, "update.sh");
                File.WriteAllText(sh, string.Join("\n", new[] {
                    "#!/bin/sh",
                    "while kill -0 " + pid + " 2>/dev/null; do sleep 1; done",
                    "rm -rf " + Sh(bundle + ".old"),
                    "mv " + Sh(bundle) + " " + Sh(bundle + ".old") + " && mv " + Sh(app) + " " + Sh(bundle) + " && rm -rf " + Sh(bundle + ".old"),
                    "xattr -dr com.apple.quarantine " + Sh(bundle) + " 2>/dev/null",
                    "open " + Sh(bundle),
                    "rm -rf " + Sh(ud) }) + "\n");
                StartDetached(sh);
            }
            else
            {
                // the AppImage: downloaded beside $APPIMAGE, checked, then a script swaps it in and starts it
                string img = Environment.GetEnvironmentVariable("APPIMAGE");
                string tmp = img + ".new";
                await Download(UpdateBase + "Moflex.Studio-x86_64.AppImage?v=" + Uri.EscapeDataString(updateVer), tmp, "Moflex Studio " + updateVer);
                SetStatus("Checking the download...");
                if (await Md5Of(tmp) != updateMd5) { try { File.Delete(tmp); } catch { } throw new Exception("the download was damaged (checksum mismatch); try again"); }
                Native.MakeExecutable(tmp);
                string sh = Path.Combine(ud, "update.sh");
                File.WriteAllText(sh, string.Join("\n", new[] {
                    "#!/bin/sh",
                    "while kill -0 " + pid + " 2>/dev/null; do sleep 1; done",
                    "mv -f " + Sh(tmp) + " " + Sh(img),
                    "chmod +x " + Sh(img),
                    "nohup " + Sh(img) + " >/dev/null 2>&1 &",
                    "rm -rf " + Sh(ud) }) + "\n");
                StartDetached(sh);
            }
            SetStatus("Restarting into Moflex Studio " + updateVer + "...");
            SaveQueue();
            OnClosing();
            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lt) lt.Shutdown();
            else Close();
        }
        catch (Exception ex)
        {
            SetStatus("Update failed: " + ex.Message);
            try { if (Directory.Exists(ud)) Directory.Delete(ud, true); } catch { }
        }
        finally { btnUpdate.IsEnabled = true; pbTools.IsVisible = false; }
    }

    static string Sh(string s) => "'" + s.Replace("'", "'\\''") + "'";

    static void StartDetached(string script)
    {
        Native.MakeExecutable(script);
        var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("nohup /bin/sh " + Sh(script) + " >/dev/null 2>&1 &");
        Process.Start(psi)?.WaitForExit(3000);
    }
}
