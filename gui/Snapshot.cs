// testing aid: MOFLEX_STUDIO_SNAP=<folder> renders every tab and the dialogs to PNGs there, then quits.
// (A file given on the command line is loaded first.) Not used otherwise.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace MoflexStudio;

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
}
