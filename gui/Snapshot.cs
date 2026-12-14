// testing aid: MOFLEX_STUDIO_SNAP=<folder> renders every tab and the dialogs to PNGs there, then quits.
// (A file given on the command line is loaded first.) Not used otherwise.
// MOFLEX_STUDIO_SNAP_README=<demo folder> instead sets up real-looking states for the README's screenshots
// (see ReadmeShots: the demo files it expects are listed there).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    static readonly string SnapDir = Environment.GetEnvironmentVariable("MOFLEX_STUDIO_SNAP");

    static void Render(TopLevel w, string file)
    {
        var size = w.ClientSize;
        double scale = w.RenderScaling;
        using var bmp = new RenderTargetBitmap(new PixelSize((int)(size.Width * scale), (int)(size.Height * scale)), new Vector(96 * scale, 96 * scale));
        bmp.Render(w);
#pragma warning disable CS0618
        bmp.Save(file);
#pragma warning restore CS0618
    }

    async Task Snapshot()
    {
        Directory.CreateDirectory(SnapDir);
        string demo = Environment.GetEnvironmentVariable("MOFLEX_STUDIO_SNAP_README");
        if (!string.IsNullOrEmpty(demo))
        {
            try { await ReadmeShots(demo); }
            catch (Exception ex) { File.WriteAllText(Path.Combine(SnapDir, "readme_error.txt"), ex.ToString()); }
            Close();
            return;
        }
        string[] names = { "video", "audio", "subtitles", "info", "output", "cia", "settings" };
        for (int i = 0; i < names.Length; i++)
        {
            tabs.SelectedIndex = i;
            await Task.Delay(700);
            Render(this, Path.Combine(SnapDir, "tab" + i + "_" + names[i] + ".png"));
        }
        Window shown = null;
        // the dialogs: each one rendered once it is open, then closed
        async Task dialog(Func<Task> open, string name)
        {
            var before = (Avalonia.Application.Current.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Windows.ToList() ?? new List<Window>();
            var t = open();
            await Task.Delay(1200);
            var now = (Avalonia.Application.Current.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Windows.ToList() ?? new List<Window>();
            shown = now.FirstOrDefault(x => !before.Contains(x));
            if (shown != null) { Render(shown, Path.Combine(SnapDir, name + ".png")); shown.Close(); }
            try { await t; } catch { }
        }
        // the Info tab with an Anime kind picked, and the genres checklist
        tabs.SelectedIndex = 3;
        cmbKind.SelectedIndex = 2;
        await Task.Delay(700);
        Render(this, Path.Combine(SnapDir, "tab3_info_anime.png"));
        File.WriteAllText(Path.Combine(SnapDir, "anime.txt"), "kind=" + KindValue() + " category=" + CatText() + " tv=" + IsEpisodeKind() + " S enabled=" + numS.IsEnabled + "\n");
        string g0 = txtGenres.Tx();
        txtGenres.Text = (g0 == "" ? "" : g0 + ", ") + "comedy, Mecha";
        await dialog(PickGenres, "dlg_genres");
        txtGenres.Text = g0;
        cmbKind.SelectedIndex = 0;
        File.AppendAllText(Path.Combine(SnapDir, "anime.txt"), "back to Movie: kind=" + KindValue() + " category=" + CatText() + "\n");
        // MOFLEX_STUDIO_SNAP_WEBP=<file.webp>: the poster, the CIA icon and banner from a WebP, through the real code
        string webp = Environment.GetEnvironmentVariable("MOFLEX_STUDIO_SNAP_WEBP");
        if (!string.IsNullOrEmpty(webp) && File.Exists(webp))
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                SetArt("file", webp); tabs.SelectedIndex = 3; await Task.Delay(700);
                Render(this, Path.Combine(SnapDir, "webp_info_poster.png"));
                sb.AppendLine("poster preview: " + (picArt.Source != null) + " artImage " + (artImage == null ? "null" : artImage.Width + "x" + artImage.Height));
                ciaIconFile = webp; ciaBannerFile = webp; UpdateCiaPreview(); tabs.SelectedIndex = TabCia; await Task.Delay(700);
                Render(this, Path.Combine(SnapDir, "webp_cia.png"));
                var cj = CiaJob();
                sb.AppendLine("cia job icon=" + J.S(cj["icon"]) + " banner=" + J.S(cj["banner"]));
                using (var chk = Img.Load(J.S(cj["icon"]))) sb.AppendLine("converted icon PNG decodes: " + chk.Width + "x" + chk.Height);
                ciaIconFile = ciaBannerFile = ""; UpdateCiaPreview();
            }
            catch (Exception ex) { sb.AppendLine("ERROR " + ex); }
            File.WriteAllText(Path.Combine(SnapDir, "webp.txt"), sb.ToString());
        }
        tabs.SelectedIndex = TabCia;
        await dialog(MultiCiaDialog, "dlg_multicia");
        if (iw3Status != null) await dialog(EditIw3Settings, "dlg_iw3settings");
        await dialog(async () => await MsgBox.Show(this, "The video in the editor (x.mkv) isn't in the queue yet.\n\nAdd it to the queue and start?\n\nNo: start the queue without it.", "Start", "Yes", "No", "Cancel"), "dlg_msgbox");
        // the CIA art itself, full size
        try
        {
            using (var b = CiaArt.AutoIcon(null, "The Nightmare Before Christmas")) Img.SavePng(b, Path.Combine(SnapDir, "art_icon.png"));
            using (var b = CiaArt.AutoBanner(null, "The Nightmare Before Christmas", "1993")) Img.SavePng(b, Path.Combine(SnapDir, "art_banner.png"));
            using (var b = CiaArt.AutoPoster("The Nightmare Before Christmas", "1993")) Img.SavePng(b, Path.Combine(SnapDir, "art_poster.png"));
            if (artImage != null) using (var b = CiaArt.AutoBanner(artImage, "The Nightmare Before Christmas", "1993")) Img.SavePng(b, Path.Combine(SnapDir, "art_banner_poster.png"));
        }
        catch (Exception ex) { File.WriteAllText(Path.Combine(SnapDir, "art_error.txt"), ex.ToString()); }
        // MOFLEX_STUDIO_SNAP_RUN=1: queue the loaded file into the snapshot folder and run it (a moflex: no re-encode)
        if (Environment.GetEnvironmentVariable("MOFLEX_STUDIO_SNAP_RUN") == "1" && probe != null)
        {
            txtOutDir.Text = SnapDir;
            File.WriteAllText(Path.Combine(SnapDir, "job_editor.json"), J.Dump(BuildJob(out string jerr) ?? new Dictionary<string, object> { { "error", jerr } }));
            AddToQueue();
            var q = queue.LastOrDefault();
            StartQueue();
            await Task.Delay(1500);
            if (proc != null) { TogglePause(); File.AppendAllText(Path.Combine(SnapDir, "pause.txt"), "paused: " + paused + " " + lblStage.Text + "\n"); await Task.Delay(2000); Render(this, Path.Combine(SnapDir, "queue_paused.png")); TogglePause(); }
            for (int i = 0; i < 240 && queueActive; i++) await Task.Delay(500);
            Render(this, Path.Combine(SnapDir, "queue_done.png"));
            File.Copy(queuePath, Path.Combine(SnapDir, "queue.json"), true);
            if (q != null) { queue.Remove(q); lvQueue.Remove(q.Lvi); SaveQueue(); }
        }
        File.WriteAllText(Path.Combine(SnapDir, "status.txt"), (lblStatus.Text ?? "") + "\n" + (lblTools.Text ?? "") + "\n" + (lblInfo.Text ?? "") + "\nlog:\n" + txtLog.Text);
        Close();
    }

    // ---------------------------------------------------------------- README screenshots
    // The demo folder holds:  Big Buck Bunny (2008) Full OU.mkv (full over-under, 2 audio, 2 text subtitles)
    //   + Big Buck Bunny (2008) Full OU.fre.srt,  Big Buck Bunny (2008) Full OU B&W.mkv (a second version),
    //   The Simpsons Movie (2007) (3D) (S).moflex, The Nightmare Before Christmas (1993) (3D) (S).moflex,
    //   The Ennis House (Frank Lloyd Wright) 3D.moflex (a plain moflex)
    // Run it with its own MOFLEX_STUDIO_DATA: it fills the queue (and empties it again at the end).
    async Task ReadmeShots(string demo)
    {
        string F(string n) => Path.Combine(demo, n);
        string bbb = F("Big Buck Bunny (2008) Full OU.mkv"), bw = F("Big Buck Bunny (2008) Full OU B&W.mkv");
        string simpsons = F("The Simpsons Movie (2007) (3D) (S).moflex"), nightmare = F("The Nightmare Before Christmas (1993) (3D) (S).moflex");
        string ennis = F("The Ennis House (Frank Lloyd Wright) 3D.moflex");
        var notes = new System.Text.StringBuilder();
        async Task shot(int tab, string name, int wait = 900)
        {
            if (tab >= 0) tabs.SelectedIndex = tab;
            await Task.Delay(wait);
            Render(this, Path.Combine(SnapDir, name + ".png"));
        }
        async Task<Window> newWindow(Func<Task> open, Action<Task> keep)
        {
            var lt = Avalonia.Application.Current.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
            var before = lt.Windows.ToList();
            keep(open());
            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(100);
                var w = lt.Windows.FirstOrDefault(x => !before.Contains(x));
                if (w != null) { await Task.Delay(800); return w; }
            }
            return null;
        }
        while (!toolsReady) await Task.Delay(200);
        for (int i = 0; i < 50 && iw3Status == null; i++) await Task.Delay(200);

        // Settings, before anything is loaded
        await shot(TabSettings, "tab-settings");

        // a real 3D film: Video (with a B&W version), Audio, Subtitles
        await LoadSource(bbb, null);
        txtVerLabel.Text = "B&W"; SelectItem(cmbVerLayout, "auto");
        string vl = VerLabelCheck(txtVerLabel.Tx(), "V2");
        AddVerRow(new Dict { { "source", bw }, { "label", vl }, { "source_type", "auto" }, { "desc", Path.GetFileName(bw) + "  (encoded like the main one)" } });
        RenumberVer(); txtVerLabel.Text = "";
        await OfferVersionStreams(bw, lvVer.Count, true);
        lvVer.SelectedIndex = 0; await Task.Delay(200);
        txtVerLabel.Text = "COLOR"; UpdateSelectedVersion(); SetStatus("");
        lvVer.SelectedIndex = 1; await Task.Delay(200);
        await shot(0, "tab-video");
        if (lvAud.Count > 0) lvAud.SelectedIndex = 0;
        await shot(1, "tab-audio");
        if (lvSubs.Count > 0) lvSubs.SelectedIndex = 0;
        await shot(2, "tab-subtitles");
        // queued later, after the two that are shown as done
        var bbbJob = BuildJob(out string bbbErr); var bbbProbe = probe;
        notes.AppendLine("bbb job: " + (bbbJob != null ? "ok" : bbbErr));

        // a SUPER MOFLEX: Info (with a TMDB search), Output, CIA, the genres list
        await LoadSource(simpsons, null);
        txtQuery.Text = "The Simpsons Movie";
        try
        {
            await TmdbSearch(); cmbResults.IsDropDownOpen = false;
            if (cmbResults.Items.Count > 0) { cmbResults.SelectedIndex = 0; await Task.Delay(4000); }
        }
        catch (Exception ex) { notes.AppendLine("tmdb: " + ex.Message); }
        notes.AppendLine("tmdb results: " + cmbResults.Items.Count + "  " + lblStatus.Text);
        await shot(3, "tab-info");
        await shot(4, "tab-output");
        chkCia.IsChecked = true;
        await shot(TabCia, "tab-cia");
        tabs.SelectedIndex = 3;
        Task gt = null;
        var gw = await newWindow(PickGenres, t => gt = t);
        if (gw != null) { Render(gw, Path.Combine(SnapDir, "dlg-genres.png")); gw.Close(); }
        try { await gt; } catch { }
        AddToQueue();

        // a plain moflex: just queued (its info as it is)
        await LoadSource(ennis, null);
        AddToQueue();

        if (bbbJob != null) AddQueueItem(new QItem { Job = bbbJob, Probe = bbbProbe });

        // the 2D -> 3D settings
        Task it = null;
        if (iw3Status != null)
        {
            var iw = await newWindow(EditIw3Settings, t => it = t);
            if (iw != null) { Render(iw, Path.Combine(SnapDir, "dlg-iw3.png")); iw.Close(); }
            try { await it; } catch { }
        }

        // several films in one CIA: three films added, the second selected, then Add to queue
        Task mt = null;
        var mw = await newWindow(MultiCiaDialog, t => mt = t);
        if (mw != null)
        {
            var target = FindClosure(mw, typeof(List<CiaFilm>));
            if (target == null) notes.AppendLine("multi-CIA: closure not found");
            else
            {
                var films = (List<CiaFilm>)target.GetType().GetFields().First(f => f.FieldType == typeof(List<CiaFilm>)).GetValue(target);
                var refill = target.GetType().GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                                   .First(m => m.Name.Contains("refill") && m.GetParameters().Length == 0);
                foreach (var f in new[] { simpsons, nightmare, ennis }) { films.Add(await CiaFilmFrom(f)); refill.Invoke(target, null); }
                var lv = mw.GetVisualDescendants().OfType<Table>().First();
                lv.SelectedIndex = 1;
                await Task.Delay(1200);
                Render(mw, Path.Combine(SnapDir, "dlg-multi-cia.png"));
                var add = mw.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => (b.Content as string) == "Add to queue");
                if (add != null) add.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(800);
            }
            if (mw.IsVisible) mw.Close();
        }
        try { await mt; } catch { }

        // a moflex's audio tab: track 1 kept, the track it already has
        await LoadSource(nightmare, null);
        await shot(1, "tab-audio-moflex");

        // the queue at work: two done, Big Buck Bunny converting, a CIA waiting
        var qb = queue.FirstOrDefault(q => J.S(J.G(q.Job, "source")) == bbb);
        var qs = queue.FirstOrDefault(q => J.S(J.G(q.Job, "source")) == simpsons);
        var qe = queue.FirstOrDefault(q => J.S(J.G(q.Job, "source")) == ennis);
        txtLog.Text = "";
        if (qs != null)
        {
            string o = Path.Combine(demo, "3DS", "The Simpsons Movie (2007) (3D) (S).moflex");
            Log("=== " + QName(qs) + "   (2026-12-14 20:02:11)");
            Log("1/2  Building the SUPER MOFLEX"); Log("  verified trailer: NFO0, ART5, LNG0"); Log("done: " + o);
            Log("2/2  Building the CIA (CLOWNSEC Player)"); Log("  makerom: building the app (CLOWNSEC Player, 1 film)");
            Log("=== Done 1:04   (2026-12-14 20:03:15)");
            qs.Status = "Done 1:04"; qs.Output = o; RefreshQ(qs);
        }
        if (qe != null)
        {
            string o = Path.Combine(demo, "3DS", "The Ennis House (Frank Lloyd Wright) 3D.moflex");
            Log("=== " + QName(qe) + "   (2026-12-14 20:03:15)");
            Log("1/1  Building the SUPER MOFLEX"); Log("  verified trailer: NFO0, LNG0"); Log("done: " + o);
            Log("=== Done 0:09   (2026-12-14 20:03:24)");
            qe.Status = "Done 0:09"; qe.Output = o; RefreshQ(qe);
        }
        if (qb != null)
        {
            running = qb; qb.Status = "Starting"; RefreshQ(qb); SetRunningUi(true);
            Log("=== " + QName(qb) + "   (2026-12-14 20:03:24)");
            OnEvent(qb, "{\"type\":\"start\",\"duration\":634.6,\"work\":\"\"}");
            OnEvent(qb, "{\"type\":\"stage\",\"stage\":\"avi\",\"index\":1,\"total\":5,\"text\":\"Converting to lossless AVI\"}");
            OnEvent(qb, "{\"type\":\"progress\",\"stage\":\"avi\",\"pct\":63.4,\"elapsed\":214.0,\"eta\":123.5,\"speed\":1.9}");
        }
        lvQueue.SelectedIndex = -1;
        tabs.SelectedIndex = 3;
        await Task.Delay(900);
        Render(this, Path.Combine(SnapDir, "queue.png"));
        notes.AppendLine("queue: " + string.Join(" | ", queue.Select(q => QName(q) + " = " + q.Status)));

        // put everything back
        running = null; SetRunningUi(false);
        foreach (var q in queue.ToList()) { queue.Remove(q); lvQueue.Remove(q.Lvi); }
        SaveQueue();
        File.WriteAllText(Path.Combine(SnapDir, "readme_notes.txt"), notes.ToString());
    }

    // the object a dialog's lambdas share (their closure), found through its controls' event handlers
    static object FindClosure(Window w, Type fieldType)
    {
        var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        bool has(object t) => t != null && t.GetType().GetFields(bf).Any(f => f.FieldType == fieldType);
        IEnumerable<Delegate> delegatesIn(object o, int depth)
        {
            if (o == null || depth > 3) yield break;
            if (o is Delegate d) { foreach (var x in d.GetInvocationList()) yield return x; yield break; }
            if (o is System.Collections.IDictionary dict) { foreach (var v in dict.Values) foreach (var x in delegatesIn(v, depth + 1)) yield return x; yield break; }
            if (o is System.Collections.IEnumerable en && o is not string) { foreach (var v in en) foreach (var x in delegatesIn(v, depth + 1)) yield return x; yield break; }
            var t = o.GetType();
            if (t.IsPrimitive || t.IsEnum) yield break;
            foreach (var f in t.GetFields(bf)) foreach (var x in delegatesIn(f.GetValue(o), depth + 1)) yield return x;
        }
        foreach (var c in new object[] { w }.Concat(w.GetVisualDescendants()))
        {
            for (var t = c.GetType(); t != null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(bf | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    if (!(f.Name.Contains("eventHandlers") || typeof(Delegate).IsAssignableFrom(f.FieldType))) continue;
                    foreach (var d in delegatesIn(f.GetValue(c), 0))
                    {
                        if (has(d.Target)) return d.Target;
                        // an async lambda's closure can sit one level further in
                        foreach (var ff in d.Target?.GetType().GetFields(bf) ?? Array.Empty<System.Reflection.FieldInfo>())
                            if (ff.FieldType.Name.Contains("DisplayClass") && has(ff.GetValue(d.Target))) return ff.GetValue(d.Target);
                    }
                }
        }
        return null;
    }
}
