// 2D -> 3D (iw3): templates, install / use mine, the depth models, every setting
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    string TplName() => cmbTpl.SelectedItem is Item it ? (string)it.Tag : "best";

    // a template's settings with this job's changes on top
    Dict Iw3Current()
    {
        var d = new Dict();
        var def = J.D(J.G(iw3Status, "defaults")); if (def != null) foreach (var kv in def) d[kv.Key] = kv.Value;
        var tpl = J.D(J.G(J.G(iw3Status, "templates"), TplName()));
        if (tpl != null) foreach (var kv in tpl) if (def != null && def.ContainsKey(kv.Key)) d[kv.Key] = kv.Value;
        foreach (var kv in conv3dOver) d[kv.Key] = kv.Value;
        return d;
    }

    string Iw3Summary()
    {
        if (iw3Status == null) return "iw3";
        var c = Iw3Current();
        return J.S(J.G(c, "model")) + ", depth " + J.S(J.G(c, "resolution")) + ", " + J.S(J.G(c, "method")) + (conv3dOver.Count > 0 ? ", changed" : "");
    }

    async Task RefreshIw3(string select)
    {
        try { iw3Status = J.D(await Backend.Call("iw3-status")); }
        catch (Exception ex) { lblIw3.Text = "iw3: " + ex.Message; return; }
        string keep = select ?? TplName();
        tplRefilling = true;
        try
        {
            cmbTpl.Items.Clear();
            foreach (var kv in J.D(J.G(iw3Status, "templates")) ?? new Dict())
                cmbTpl.Items.Add(new Item(J.S(J.G(kv.Value, "label")) + (J.B(J.G(kv.Value, "builtin")) ? "" : "  (yours)"), kv.Key));
            SelectItem(cmbTpl, keep); if (cmbTpl.SelectedIndex < 0 && cmbTpl.Items.Count > 0) cmbTpl.SelectedIndex = 0;
        }
        finally { tplRefilling = false; }
        bool ok = J.B(J.G(iw3Status, "installed"));
        string torch = J.S(J.G(iw3Status, "torch"));
        lblIw3.Text = !ok ? "iw3 not installed" : torch == "cuda" ? "iw3: NVIDIA GPU" : torch == "xpu" ? "iw3: Intel GPU" :
            torch == "mps" ? "iw3: Apple GPU" : torch == "cpu" ? "iw3: processor only" : "iw3 found";
        ToolTip.SetTip(lblIw3, ok ? "iw3 in " + J.S(J.G(iw3Status, "dir")) + (torch == "" ? "" : "\nPyTorch built for: " +
            (torch == "cuda" ? "NVIDIA graphics cards" : torch == "xpu" ? "Intel Arc graphics" : torch == "mps" ? "the Apple GPU" :
             "the processor only (no graphics card: very slow)")) : null);
        if (ok && iw3Gpu != null) ShowIw3Gpu();
        btnIw3Install.SetText("Install iw3...");
        btnIw3Install.IsVisible = !ok;
        UpdateToolsLabel();
        UpdateVideoNote();
    }

    // a backend command that prints events (stage/log/error/done), shown in the log and status bar;
    // returns the error, or null
    async Task<string> RunEvents(params string[] args)
    {
        var tcs = new TaskCompletionSource<bool>();
        string err = null;
        var p = new Process { StartInfo = Backend.Psi(args), EnableRaisingEvents = true };
        p.OutputDataReceived += (s2, e) =>
        {
            if (e.Data == null) return;
            object ev; try { ev = J.Parse(e.Data); } catch { return; }
            string t = J.S(J.G(ev, "type"));
            UI(() =>
            {
                if (t == "stage") { SetStatus(J.S(J.G(ev, "text"))); Log(J.S(J.G(ev, "text"))); lblIw3.Text = "working..."; }
                else if (t == "progress") SetStatus(J.S(J.G(ev, "text")) + string.Format(" {0:0}%", J.F(J.G(ev, "pct"))));
                else if (t == "log") Log("  " + J.S(J.G(ev, "text")));
                else if (t == "error") err = J.S(J.G(ev, "message"));
            });
        };
        p.ErrorDataReceived += (s2, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) UI(() => Log(e.Data)); };
        p.Exited += (s2, e) => { try { p.WaitForExit(); } catch { } UI(() => tcs.TrySetResult(true)); };
        p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
        await tcs.Task;
        return err;
    }

    static string MbText(double mb) => mb >= 1000 ? (mb / 1024).ToString("0.0", J.CI) + " GB" : mb.ToString("0", J.CI) + " MB";

    // which models to download now: a checklist with sizes (Distill Large ticked)
    bool pickUseMine;
    async Task<List<string>> PickModels(Window owner, string title, string text, Dict offer, IEnumerable<string> have, bool tickBest, bool offerMine = false)
    {
        pickUseMine = false;
        var f = new Window { Title = title, Width = 460, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = Icon, FontSize = FontSize };
        var boxes = new List<CheckBox>();
        var list = new StackPanel { Spacing = 2 };
        foreach (var kv in offer ?? new Dict())
        {
            if (have != null && have.Contains(kv.Key)) continue;
            var cb = new CheckBox { Content = J.S(J.G(kv.Value, "label")) + "  -  " + MbText(J.F(J.G(kv.Value, "mb"))), Tag = kv.Key,
                IsChecked = tickBest && kv.Key == "Distill_Any_L" };
            boxes.Add(cb); list.Children.Add(cb);
        }
        string result = null;
        var ok = U.B(offerMine ? "Install" : "OK", 75); ok.IsDefault = true; ok.Click += (s, e) => { result = "ok"; f.Close(); };
        var cn = U.B("Cancel", 75); cn.IsCancel = true; cn.Click += (s, e) => f.Close();
        var btns = U.G("Auto,*,Auto,Auto", "Auto"); btns.ColumnSpacing = 6;
        if (offerMine) { var mine = U.B("Use my iw3...", 110); mine.Click += (s, e) => { result = "mine"; f.Close(); }; btns.Children.Add(mine.At(0, 0)); }
        btns.Children.Add(ok.At(0, 2)); btns.Children.Add(cn.At(0, 3));
        f.Content = U.V(8, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            Table.Framed(new ScrollViewer { Content = list, Height = 120, Padding = new Thickness(6, 4) }),
            U.Note("Unticked models download by themselves the first time a job uses one."), btns).M(12, 10, 12, 12);
        await f.ShowDialog(owner);
        if (result == "mine") { pickUseMine = true; return null; }
        if (result != "ok") return null;
        return boxes.Where(b => b.On()).Select(b => (string)b.Tag).ToList();
    }

    async Task InstallIw3()
    {
        if (iw3Installing) return;
        Dict info = null;
        try { info = J.D(await Backend.Call("iw3-models")); } catch { }
        var models = await PickModels(this, "Install iw3", "Install iw3 (nunif, MIT licence) for 2D → 3D?\n\n" +
            "It goes inside Moflex Studio's folder (" + (Paths.IsWin ? "app\\iw3" : "app/iw3") + "), with only what Studio uses: its own Python and PyTorch with " +
            "graphics-card support (about 3 GB), plus the depth models you tick below. A fast graphics card is strongly " +
            "recommended: NVIDIA, Intel Arc or a Core Ultra's Arc graphics (on a Mac, the Apple GPU). Studio picks the right PyTorch for it.\n\nAlready have iw3? Use my iw3... uses it as it is, with every model it has (nothing is downloaded).",
            J.D(J.G(info, "offer")), null, true, true);
        if (pickUseMine) { await UseMyIw3(); return; }
        if (models == null) return;
        iw3Installing = true; btnIw3Install.IsEnabled = false; lblIw3.Text = "installing...";
        var args = new List<string> { "iw3-install" };
        if (models.Count == 0) args.Add("none"); else args.AddRange(models);
        string err = await RunEvents(args.ToArray());
        iw3Installing = false; btnIw3Install.IsEnabled = true;
        await RefreshIw3(null);
        if (err != null) { SetStatus("iw3 install failed: " + err); await MsgBox.Show(this, err, "iw3 install failed"); }
        else if (J.B(J.G(iw3Status, "installed"))) { SetStatus("iw3 is installed."); iw3Gpu = null; await CheckIw3Gpu(true); }
    }

    // what iw3 really runs on (iw3-gpu-check: PyTorch asked for the card), shown on the panel's label;
    // a card PyTorch can't reach (an old driver, typically) gets a warning, once unless told not to
    Dict iw3Gpu;
    void ShowIw3Gpu()
    {
        string dev = J.S(J.G(iw3Gpu, "dev")), name = J.S(J.G(iw3Gpu, "name")), hint = J.S(J.G(iw3Gpu, "hint"));
        lblIw3.Text = dev == "cuda" ? "iw3: NVIDIA GPU" : dev == "xpu" ? "iw3: Intel GPU" : dev == "mps" ? "iw3: Apple GPU" :
            hint != "" ? "iw3: processor (driver!)" : "iw3: processor only";
        ToolTip.SetTip(lblIw3, "iw3 in " + J.S(J.G(iw3Status, "dir")) + "\n" +
            (dev == "cpu" ? (hint != "" ? hint : "No graphics card PyTorch can use: 2D → 3D runs on the processor (very slow).")
                          : "Runs on " + name + " (PyTorch " + J.S(J.G(iw3Gpu, "version")) + ")"));
    }

    async Task CheckIw3Gpu(bool loud)
    {
        if (!J.B(J.G(iw3Status, "installed"))) return;
        Dict r;
        try { r = J.D(await Backend.Call("iw3-gpu-check")); }
        catch (Exception ex) { Log("iw3 graphics check failed: " + ex.Message); return; }
        iw3Gpu = r; ShowIw3Gpu();
        string dev = J.S(J.G(r, "dev")), hint = J.S(J.G(r, "hint")), err = J.S(J.G(r, "err"));
        Log("iw3 runs on: " + (dev == "cpu" ? "the processor" : J.S(J.G(r, "name"))) + " (PyTorch " + J.S(J.G(r, "version")) + ")" +
            (err != "" ? " -- " + err : ""));
        if (hint == "") return;
        SetStatus(hint);
        if (!loud && J.S(J.G(settings, "iw3_gpu_warn")) == "no") return;
        var a = loud ? await MsgBox.Show(this, hint, "2D → 3D: graphics driver")
                     : await MsgBox.Show(this, hint, "2D → 3D: graphics driver", "OK", "Don't show again");
        if (a == "Don't show again") { settings["iw3_gpu_warn"] = "no"; try { SaveSettings(); } catch { } }
    }

    // Studio's own iw3 was installed with NVIDIA's PyTorch, but this PC has Intel Arc graphics (and no NVIDIA):
    // offer Intel's PyTorch once at startup, so 2D -> 3D runs on the graphics card instead of the processor
    async Task OfferIntelTorch()
    {
        if (iw3Installing) return;
        if (Paths.IsMac) { await CheckIw3Gpu(false); return; }
        Dict r;
        try { r = J.D(await Backend.Call("iw3-torch-check")); }
        catch (Exception ex) { Log("iw3 PyTorch check failed: " + ex.Message); return; }
        Log("Graphics: " + string.Join("; ", J.A(J.G(r, "gpus")).Select(x => J.S(x))) + " -> iw3 wants " + J.S(J.G(r, "want")) +
            " PyTorch, has " + (J.S(J.G(r, "have")) is var h && h != "" ? h : "none") + (J.B(J.G(r, "own")) ? "" : " (not Studio's own iw3)"));
        bool own = J.B(J.G(r, "suggest")), other = J.B(J.G(r, "suggest_own"));
        if ((!own && !other) || J.S(J.G(settings, "iw3_torch_offer")) == "no") { await CheckIw3Gpu(false); return; }
        string gpu = J.S(J.G(r, "gpu")); if (string.IsNullOrEmpty(gpu)) gpu = "Intel Arc graphics";
        string a = own
            ? await MsgBox.Show(this, "This PC has " + gpu + ", but iw3 was installed with PyTorch for NVIDIA cards, " +
                "so 2D → 3D runs on the processor (many times slower).\n\nSwitch iw3 to Intel's PyTorch? It downloads about 3 GB; " +
                "your depth models are kept. You need Intel's current graphics driver.", "2D → 3D on your Intel graphics",
                "Switch now", "Later", "Don't ask again")
            : await MsgBox.Show(this, "This PC has " + gpu + ", but the iw3 Studio is using (" + J.S(J.G(r, "dir")) + ") has PyTorch " +
                "for NVIDIA cards, so 2D → 3D runs on the processor (many times slower).\n\nInstall Studio's own iw3 with Intel's PyTorch? " +
                "It downloads about 3 GB into Studio's folder and uses the depth models your iw3 already has; your iw3 itself is left " +
                "as it is. You need Intel's current graphics driver.", "2D → 3D on your Intel graphics",
                "Install", "Later", "Don't ask again");
        if (a == "Don't ask again") { settings["iw3_torch_offer"] = "no"; try { SaveSettings(); } catch { } return; }
        if (a != "Switch now" && a != "Install") return;
        if (queueActive) { await MsgBox.Show(this, "The queue is running: do this after it finishes (Studio asks again at its next start).", "2D → 3D"); return; }
        iw3Installing = true; btnIw3Install.IsEnabled = false; lblIw3.Text = "installing...";
        string err;
        if (own) err = await RunEvents("iw3-torch-switch");
        else
        {
            string old = J.S(J.G(r, "dir"));
            if (J.S(J.G(settings, "iw3_dir")) != "") { settings["iw3_dir"] = ""; try { SaveSettings(); } catch { } }   // Studio's own comes next
            err = await RunEvents("iw3-install", "none");
            if (err == null && Directory.Exists(old)) err = await RunEvents("iw3-import-models", old);
        }
        iw3Installing = false; btnIw3Install.IsEnabled = true;
        await RefreshIw3(null);
        if (err != null) { SetStatus("Setting up iw3 for Intel graphics failed: " + err); await MsgBox.Show(this, err, "iw3"); }
        else { SetStatus("iw3 now uses Intel's PyTorch."); iw3Gpu = null; await CheckIw3Gpu(true); }
    }

    // an iw3 the user already has: checked, then remembered (Settings' iw3 folder)
    async Task UseMyIw3()
    {
        string dir = await PickFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "iw3"));
        if (dir == null) return;
        SetStatus("Checking iw3 in " + dir + "...");
        Dict r;
        try { r = J.D(await Backend.Call("iw3-check", dir)); }
        catch (Exception ex) { await MsgBox.Show(this, ex.Message, "iw3"); return; }
        if (!J.B(J.G(r, "ok"))) { SetStatus(""); await MsgBox.Show(this, J.S(J.G(r, "message")), "Not a usable iw3"); return; }
        settings["iw3_dir"] = dir; try { SaveSettings(); } catch { }
        await RefreshIw3(null);
        var ms = J.A(J.G(r, "models"));
        await MsgBox.Show(this, "Using your iw3:\n" + J.S(J.G(r, "nunif")) + "\n\nPyTorch " + J.S(J.G(r, "torch")) +
            (J.B(J.G(r, "gpu")) ? " with your graphics card." : " -- it does NOT see a graphics card, so 2D → 3D will be very slow.") +
            "\n" + ms.Length + " depth model" + (ms.Length == 1 ? "" : "s") + " found.", "iw3");
        SetStatus("Using your iw3.");
    }

    // the downloaded depth models: sizes, delete, download more
    async Task ManageModels(Window owner)
    {
        Dict info;
        try { info = J.D(await Backend.Call("iw3-models")); }
        catch (Exception ex) { await MsgBox.Show(owner, ex.Message, "Moflex Studio"); return; }
        var f = new Window { Title = "2D → 3D depth models", Width = 520, Height = 360, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = Icon, FontSize = FontSize };
        var lv = new Table(("Model", 0), ("Size", 90));
        void fill()
        {
            lv.Clear(); double tot = 0;
            foreach (var m in J.A(J.G(info, "models")))
            {
                double mb = J.F(J.G(m, "mb")); tot += mb;
                if (J.S(J.G(m, "file")).StartsWith("iw3_")) continue;   // iw3's own small ones
                lv.Add(new Row(J.S(J.G(m, "label")), MbText(mb)) { Tag = J.S(J.G(m, "file")) });
            }
            f.Title = "2D → 3D depth models  (" + (tot / 1024).ToString("0.0", J.CI) + " GB)";
        }
        fill();
        var bDel = U.B("Delete", 90, 28); var bGet = U.B("Download...", 100, 28); var bImp = U.B("Import...", 90, 28);
        var bClose = U.B("Close", 90, 28); bClose.IsCancel = true; bClose.Click += (s, e) => f.Close();
        var btns = U.G("Auto,Auto,Auto,*,Auto", "Auto"); btns.ColumnSpacing = 6;
        btns.Children.Add(bDel.At(0, 0)); btns.Children.Add(bGet.At(0, 1)); btns.Children.Add(bImp.At(0, 2)); btns.Children.Add(bClose.At(0, 4));
        var main = U.G("*", "*,Auto,Auto"); main.RowSpacing = 8; main.Margin = new Thickness(12);
        main.Children.Add(Table.Framed(lv).At(0, 0)); main.Children.Add(btns.At(1, 0));
        main.Children.Add(U.Note("Import: models you already have elsewhere (another iw3, a download folder), linked in without copying where possible. A deleted model downloads again if a job uses it.").At(2, 0));
        f.Content = main;
        bImp.Click += async (s, e) =>
        {
            string dir = await Dialogs.PickFolder(f, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            if (dir == null) return;
            bImp.IsEnabled = bGet.IsEnabled = bDel.IsEnabled = false;
            string err = await RunEvents("iw3-import-models", dir);
            bImp.IsEnabled = bGet.IsEnabled = bDel.IsEnabled = true;
            if (err != null) await MsgBox.Show(f, err, "Import");
            try { info = J.D(await Backend.Call("iw3-models")); fill(); } catch { }
            SetStatus(err == null ? "Models imported (linked, no extra space, where on the same drive)." : "Import failed.");
        };
        bDel.Click += async (s, e) =>
        {
            var sel = lv.Selected; if (sel == null) return;
            string file = (string)sel.Tag;
            if (await MsgBox.Show(f, "Delete " + sel.Text + "?", "Delete model", "OK", "Cancel") != "OK") return;
            try { await Backend.Call("iw3-delete-model", file); info = J.D(await Backend.Call("iw3-models")); fill(); }
            catch (Exception ex) { await MsgBox.Show(f, ex.Message, "Delete model"); }
        };
        bGet.Click += async (s, e) =>
        {
            var have = J.A(J.G(info, "models")).Select(m => J.S(J.G(m, "model"))).Where(x => x != "").ToList();
            var pick = await PickModels(f, "Download depth models", "Which models should be downloaded now?", J.D(J.G(info, "offer")), have, false);
            if (pick == null || pick.Count == 0) return;
            bGet.IsEnabled = bDel.IsEnabled = false;
            var args = new List<string> { "iw3-fetch" }; args.AddRange(pick);
            string err = await RunEvents(args.ToArray());
            bGet.IsEnabled = bDel.IsEnabled = true;
            if (err != null) await MsgBox.Show(f, err, "Download failed");
            try { info = J.D(await Backend.Call("iw3-models")); fill(); } catch { }
            SetStatus(err == null ? "Models downloaded." : "Model download failed.");
        };
        await f.ShowDialog(owner);
    }

    // every iw3 setting: use for this job, save as a template of your own, or delete one of yours
    async Task EditIw3Settings()
    {
        if (iw3Status == null) { SetStatus("Still checking for iw3..."); return; }
        var c = Iw3Current();
        string tplText = (cmbTpl.SelectedItem as Item)?.Text ?? "";
        var f = new Window { Title = "2D → 3D settings  (" + tplText + ")", Width = 880, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = Icon, FontSize = FontSize };
        var col1 = U.G("176,*", ""); col1.RowSpacing = 3;
        var col2 = U.G("150,*", ""); col2.RowSpacing = 3;
        Control row(Grid g, string label, Control ctl)
        {
            int r = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            if (label != "") g.Children.Add(U.L(label).At(r, 0));
            ctl.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(ctl.At(r, label == "" ? 1 : 1));
            return ctl;
        }
        void head(Grid g, string text)
        {
            int r = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            g.Children.Add(new TextBlock { Text = text, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 6, 0, 2) }.At(r, 0, 2));
        }
        NumericUpDown num(object v, decimal min, decimal max, decimal inc, int dec) => U.N(110, min, max, inc, dec, (decimal)J.F(v));
        ComboBox combo(double w, string[] items, string cur)
        {
            var cb = U.C(w); foreach (var it in items) cb.Items.Add(it);
            int ix = Array.IndexOf(items, cur); cb.SelectedIndex = ix >= 0 ? ix : 0; return cb;
        }
        // the same models Models... offers, each with its size and whether it's downloaded
        var cModel = U.C(500);
        string curModel = J.S(J.G(c, "model"));
        foreach (var m in J.A(J.G(iw3Status, "catalog")))
            cModel.Items.Add(new Item(J.S(J.G(m, "label")) + "  -  " + (J.B(J.G(m, "have")) ? "downloaded" : MbText(J.F(J.G(m, "mb"))) + ", downloads when used"), J.S(J.G(m, "model"))));
        if (curModel != "" && !cModel.Items.Cast<Item>().Any(it => (string)it.Tag == curModel)) cModel.Items.Add(new Item(curModel, curModel));
        SelectItem(cModel, curModel); if (cModel.SelectedIndex < 0 && cModel.Items.Count > 0) cModel.SelectedIndex = 0;
        // its own full-width row above the two columns: the model names with their sizes are long
        var modelRow = U.G("176,*", "Auto");
        modelRow.Children.Add(U.L("Depth model").At(0, 0)); modelRow.Children.Add(cModel.At(0, 1));
        var nDiv = (NumericUpDown)row(col1, "3D strength", num(J.G(c, "divergence"), 0, 10, 0.1m, 2));
        var nConv = (NumericUpDown)row(col1, "Convergence plane", num(J.G(c, "convergence"), -2, 2, 0.05m, 2));
        var cCm = (ComboBox)row(col1, "Convergence (auto: sod_v1)", combo(140, new[] { "sod_v1", "constant" }, J.S(J.G(c, "convergence_mode"))));
        var nIpd = (NumericUpDown)row(col1, "Your own size (IPD offset)", num(J.G(c, "ipd_offset"), -10, 20, 1, 0));
        var cSyn = (ComboBox)row(col1, "Synthetic view", combo(140, new[] { "both", "right", "left" }, J.S(J.G(c, "synthetic_view"))));
        var cMeth = (ComboBox)row(col1, "Method", combo(170, new[] { "mlbw_l2s", "mlbw_l4s", "mlbw_l2", "mlbw_l4", "row_flow_v3", "row_flow_v3_sym", "row_flow_v2", "row_flow", "forward_fill", "backward" }, J.S(J.G(c, "method"))));
        var nSw = (NumericUpDown)row(col1, "Stereo width (0 = default)", num(J.G(c, "stereo_width"), 0, 4096, 64, 0));
        var nRes = (NumericUpDown)row(col1, "Depth resolution (0 = default)", num(J.G(c, "resolution"), 0, 2048, 8, 0));
        var kLim = (CheckBox)row(col1, "", new CheckBox { Content = "Limit to the source size", IsChecked = J.B(J.G(c, "limit_resolution")) });
        var nFg = (NumericUpDown)row(col1, "Foreground scale", num(J.G(c, "foreground_scale"), -3, 3, 0.25m, 2));
        var ed = J.A(J.G(c, "edge_dilation"));
        var nEdX = U.N(70, 0, 20, 1, 0, (decimal)J.F(ed.Length > 0 ? ed[0] : 0));
        var nEdY = U.N(70, 0, 20, 1, 0, (decimal)J.F(ed.Length > 1 ? ed[1] : (ed.Length > 0 ? ed[0] : 0)));
        row(col1, "Edge fix  (x, y)", U.H(nEdX, nEdY));
        var kAa = (CheckBox)row(col1, "", new CheckBox { Content = "Depth antialiasing (smoother hair and outlines)", IsChecked = J.B(J.G(c, "depth_aa")) });
        var kEma = (CheckBox)row(col1, "", new CheckBox { Content = "Flicker reduction (EMA)", IsChecked = J.B(J.G(c, "ema")) });
        var nEmaD = (NumericUpDown)row(col1, "  EMA decay", num(J.G(c, "ema_decay"), 0, 1, 0.01m, 2));
        var nEmaB = (NumericUpDown)row(col1, "  EMA buffer (frames)", num(J.G(c, "ema_buffer"), 1, 300, 1, 0));
        var kScene = (CheckBox)row(col1, "", new CheckBox { Content = "Scene boundary detection", IsChecked = J.B(J.G(c, "scene_detect")) });
        var kBorder = (CheckBox)row(col1, "", new CheckBox { Content = "Preserve the screen border", IsChecked = J.B(J.G(c, "preserve_border")) });
        // second column: the intermediate video's encoding and the processing (speed; not the depth)
        ComboBox pick(string[] items, object v)
        {
            var cb = U.C(150);
            foreach (var it in items) cb.Items.Add(it == "" ? "(none)" : it);
            int ix = Array.IndexOf(items, J.S(v)); cb.SelectedIndex = ix >= 0 ? ix : 0;
            return cb;
        }
        static string val(ComboBox cb) => cb.SelectedItem == null || cb.SelectedItem.ToString() == "(none)" ? "" : cb.SelectedItem.ToString();
        head(col2, "Output video (the 3D side-by-side file)");
        var nCrf = (NumericUpDown)row(col2, "CRF (quality)", num(J.G(c, "crf"), 0, 51, 1, 0));
        var cPreset = (ComboBox)row(col2, "Preset", pick(new[] { "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow", "placebo" }, J.G(c, "preset")));
        var cTune = (ComboBox)row(col2, "Tune", pick(new[] { "", "film", "animation", "grain", "stillimage", "psnr", "fastdecode", "zerolatency" }, J.G(c, "tune")));
        var cPix = (ComboBox)row(col2, "Pixel format", pick(new[] { "yuv420p", "yuv444p", "yuv420p10le" }, J.G(c, "pix_fmt")));
        var cCs = (ComboBox)row(col2, "Colorspace", pick(new[] { "auto", "unspecified", "bt709", "bt709-tv", "bt709-pc", "bt601", "bt601-tv", "bt601-pc", "bt2020-tv", "bt2020-pq-tv" }, J.G(c, "colorspace")));
        head(col2, "Processing");
        var cHw = (ComboBox)row(col2, "Decode on graphics card", pick(new[] { "", "cuda", "d3d11va", "d3d12va", "dxva2", "amf" }, J.G(c, "hwaccel")));
        var nBatch = (NumericUpDown)row(col2, "Depth batch size", num(J.G(c, "batch_size"), 1, 64, 1, 0));
        var cWork = (ComboBox)row(col2, "Worker threads", pick(new[] { "0", "1", "2", "3", "4", "8", "16" }, J.G(c, "max_workers")));
        var kFp16 = (CheckBox)row(col2, "", new CheckBox { Content = "FP16 (half precision)", IsChecked = !J.Has(c, "fp16") || J.B(J.G(c, "fp16")) });
        var kTta = (CheckBox)row(col2, "", new CheckBox { Content = "TTA (flip; slower, steadier)", IsChecked = J.B(J.G(c, "tta")) });
        var kLow = (CheckBox)row(col2, "", new CheckBox { Content = "Low VRAM", IsChecked = J.B(J.G(c, "low_vram")) });
        var kComp = (CheckBox)row(col2, "", new CheckBox { Content = "torch.compile", IsChecked = J.B(J.G(c, "compile")) });
        var kStream = (CheckBox)row(col2, "", new CheckBox { Content = "CUDA stream", IsChecked = J.B(J.G(c, "cuda_stream")) });
        var bModels = U.B("Models...", 100, 26); bModels.IsEnabled = J.B(J.G(iw3Status, "installed"));
        bModels.Click += async (s, e) => await ManageModels(f);
        string result = null;
        var bOk = U.B("Use for this video", 130, 28); bOk.IsDefault = true; bOk.Click += (s, e) => { result = "ok"; f.Close(); };
        var bSave = U.B("Save as template...", 130, 28);
        var bDel = U.B("Delete template", 110, 28); bDel.IsEnabled = !J.B(J.G(J.G(J.G(iw3Status, "templates"), TplName()), "builtin"));
        var bCancel = U.B("Cancel", 70, 28); bCancel.IsCancel = true; bCancel.Click += (s, e) => f.Close();
        var cols = U.G("*,Auto", "Auto"); cols.ColumnSpacing = 20;
        cols.Children.Add(col1.At(0, 0)); cols.Children.Add(col2.At(0, 1));
        f.Content = new ScrollViewer
        {
            MaxHeight = 760,
            Content = U.V(8, modelRow, cols,
                U.H(bModels, U.Note("download or delete depth models (which iw3 is used: Settings tab)")),
                U.H(bOk, bSave, bDel, bCancel)).M(12, 10, 12, 12)
        };
        Dict collect() => new Dict {
            { "model", cModel.SelectedItem is Item mi ? (string)mi.Tag : curModel }, { "divergence", (double)nDiv.V() }, { "convergence", (double)nConv.V() },
            { "convergence_mode", cCm.SelectedItem as string ?? "" }, { "ipd_offset", (int)nIpd.V() }, { "synthetic_view", cSyn.SelectedItem as string ?? "" }, { "method", cMeth.SelectedItem as string ?? "" },
            { "stereo_width", (int)nSw.V() }, { "resolution", (int)nRes.V() }, { "limit_resolution", kLim.On() },
            { "foreground_scale", (double)nFg.V() }, { "edge_dilation", new object[] { (int)nEdX.V(), (int)nEdY.V() } }, { "depth_aa", kAa.On() },
            { "ema", kEma.On() }, { "ema_decay", (double)nEmaD.V() }, { "ema_buffer", (int)nEmaB.V() },
            { "scene_detect", kScene.On() }, { "preserve_border", kBorder.On() }, { "crf", (int)nCrf.V() },
            { "preset", val(cPreset) }, { "tune", val(cTune) }, { "pix_fmt", val(cPix) }, { "colorspace", val(cCs) },
            { "hwaccel", val(cHw) }, { "batch_size", (int)nBatch.V() }, { "max_workers", int.Parse(val(cWork) == "" ? "0" : val(cWork)) },
            { "fp16", kFp16.On() }, { "tta", kTta.On() }, { "low_vram", kLow.On() }, { "compile", kComp.On() },
            { "cuda_stream", kStream.On() } };
        string saved = null; bool deleted = false;
        bSave.Click += async (s, e) =>
        {
            string name = await Dialogs.Prompt(f, "Save as template", "A name for these settings (letters, digits, spaces):", "");
            if (string.IsNullOrWhiteSpace(name)) return;
            var t = collect(); t["label"] = name.Trim();
            try { saved = J.S(J.G(await Backend.Call("iw3-save-template", name.Trim(), J.Dump(t)), "name")); result = "ok"; f.Close(); }
            catch (Exception ex) { await MsgBox.Show(f, ex.Message, "Save template"); }
        };
        bDel.Click += async (s, e) =>
        {
            if (await MsgBox.Show(f, "Delete the template \"" + TplName() + "\"?", "Delete template", "OK", "Cancel") != "OK") return;
            try { await Backend.Call("iw3-delete-template", TplName()); deleted = true; f.Close(); }
            catch (Exception ex) { await MsgBox.Show(f, ex.Message, "Delete template"); }
        };
        await f.ShowDialog(this);
        if (saved != null) { conv3dOver.Clear(); _ = RefreshIw3(saved); return; }
        if (deleted) { conv3dOver.Clear(); _ = RefreshIw3("best"); return; }
        if (result == "ok")
        {
            // only what differs from the template is kept as this video's change
            conv3dOver = new Dict(); var basec = Iw3Current();
            foreach (var kv in collect()) if (!J.Same(kv.Value, J.G(basec, kv.Key))) conv3dOver[kv.Key] = kv.Value;
        }
        _ = RefreshIw3(null);
    }
}
