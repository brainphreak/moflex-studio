// the editor: loading a source, the job a file starts with, the audio / version / subtitle lists, TV runs,
// TMDB, the poster, the output name, and editor <-> job
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Controls;
using SkiaSharp;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    // ============================================================ loading a source
    async Task<Dict> ProbeDict(string path) => (Dict)await Backend.Call("probe", path);

    static bool IsMedia(string p) => VideoExt.Contains(Path.GetExtension(p).ToLowerInvariant());

    static IEnumerable<string> Expand(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            if (Directory.Exists(p))
            {
                foreach (var f in Directory.GetFiles(p, "*", SearchOption.AllDirectories).Where(IsMedia).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) yield return f;
            }
            else if (File.Exists(p)) yield return p;
        }
    }

    async Task OnDrop(string[] paths, bool toQueue)
    {
        if (!toolsReady) { SetStatus("Wait for the tools to finish downloading."); return; }
        var files = Expand(paths).ToList();
        if (files.Count == 0) return;
        if (files.Count == 1 && !toQueue) { await LoadSource(files[0], null); return; }
        // dropping a show's folder for one new episode queued every old one again, already-converted ones
        // included (they looked like the finished items turned back to Pending): ask about those first
        bool Same(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), Paths.IsMac || OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        var known = files.Where(f => queue.Any(q => { try { return Same(J.S(J.G(q.Job, "source")), f); } catch { return false; } })).ToList();
        if (known.Count > 0)
        {
            int done = known.Count(f => queue.Any(q => q.Status.StartsWith("Done") && Same(J.S(J.G(q.Job, "source")), f)));
            string msg = known.Count == files.Count
                ? (files.Count == 1 ? "This file is" : "All " + files.Count + " files are") + " already in the queue"
                : known.Count + " of the " + files.Count + " files are already in the queue";
            msg += done > 0 ? " (" + (done == known.Count ? (known.Count == 1 ? "already converted" : "all already converted") : done + " already converted") + ")." : ".";
            var r = await MsgBox.Show(this, msg + "\n\nSkip: add only the files that aren't in the queue.\nAdd again: queue them once more (they will be converted again).",
                "Add to queue", "Skip", "Add again", "Cancel");
            if (r == "Cancel" || r == null) return;
            if (r == "Skip") files = files.Except(known).ToList();
            if (files.Count == 0) { SetStatus("Nothing new to queue."); return; }
        }
        int n = 0;
        foreach (var f in files)
        {
            SetStatus(string.Format("Queueing {0} of {1}: {2}", ++n, files.Count, Path.GetFileName(f)));
            try
            {
                var pr = await ProbeDict(f);
                var job = DefaultJob(pr);
                await ApplyShowCarry(pr, job);
                AddQueueItem(new QItem { Job = job, Probe = pr });
            }
            catch (Exception ex) { Log("! " + Path.GetFileName(f) + ": " + ex.Message); }
        }
        SaveQueue();
        SetStatus(string.Format("Queued {0} file(s) with the current Video/Output settings.", n));
    }

    // the job a freshly dropped file gets (also what the editor starts from)
    Dict DefaultJob(Dict pr)
    {
        var job = new Dict();
        string kind = J.S(J.G(pr, "kind"));
        string src = J.S(J.G(pr, "path"));
        job["source"] = src;
        job["source_type"] = "auto";
        job["output"] = kind == "video" ? (rad2D.On() ? "2d" : "3d") : (J.B(J.G(J.G(pr, "moflex"), "is3d")) ? "3d" : "2d");
        if (kind == "video" && J.S(J.G(J.G(pr, "video"), "detected")) == "2d") job["output"] = "2d";
        job["bitrate"] = (int)numBitrate.V();
        job["encoder"] = EncoderChoice();
        var aud = new Dict(); job["audio"] = aud;
        var parsed = J.G(pr, "parsed");
        if (kind == "video")
        {
            var streams = J.A(J.G(pr, "audio"));
            var main = streams.FirstOrDefault(a => J.S(J.G(a, "lang")).StartsWith("en")) ?? streams.FirstOrDefault(a => J.B(J.G(a, "default"))) ?? streams.FirstOrDefault();
            if (main != null)
            {
                string ml = J.S(J.G(main, "lang")); if (ml == "und" || ml == "") ml = "eng";
                aud["main"] = new Dict { { "file", null }, { "stream", J.I(J.G(main, "index")) }, { "offset", 0.0 }, { "lang", ml.Substring(0, Math.Min(3, ml.Length)) } };
                // every other audio stream becomes track 2, 3, ... (up to 7): reorder or remove them on the Audio tab
                var extra = new List<object>();
                foreach (var au in streams)
                {
                    if (au == main || extra.Count >= MaxExtraAudio) continue;
                    string sl = J.S(J.G(au, "lang")).ToLowerInvariant(), t = J.S(J.G(au, "title")).ToLowerInvariant();
                    string lbl = t.Contains("comment") ? "com" : (Regex.IsMatch(sl, "^[a-z][a-z0-9]{1,2}$") && sl != "und" ? sl : "a" + (extra.Count + 2));
                    extra.Add(new Dict { { "file", null }, { "stream", J.I(J.G(au, "index")) }, { "offset", 0.0 }, { "lang", lbl }, { "label", lbl },
                        { "desc", string.Format("Source #{0}  {1}  {2} {3}ch  {4}", J.I(J.G(au, "index")), J.S(J.G(au, "lang")).ToUpper(), J.S(J.G(au, "codec")), J.I(J.G(au, "channels")), J.S(J.G(au, "title"))).Trim() } });
                }
                aud["extra"] = extra.ToArray();
            }
            else { aud["main"] = new Dict(); aud["extra"] = new object[0]; }
            var subs = new List<object>();
            foreach (var s in J.A(J.G(pr, "subtitles")))
            {
                if (J.B(J.G(s, "image")) || subs.Count >= 16) continue;
                string l = SubLabel(J.S(J.G(s, "lang")), J.S(J.G(s, "title")), J.B(J.G(s, "forced")));
                subs.Add(new Dict { { "file", null }, { "stream", J.I(J.G(s, "index")) }, { "label", l }, { "offset", 0.0 },
                    { "desc", string.Format("Source stream #{0} {1} {2}", J.I(J.G(s, "index")), J.S(J.G(s, "codec")), J.S(J.G(s, "title"))).Trim() } });
            }
            foreach (var f in Sidecars(src))
            {
                if (subs.Count >= 16) break;
                subs.Add(new Dict { { "file", f }, { "label", LabelFromName(f) }, { "offset", 0.0 }, { "desc", "File " + Path.GetFileName(f) } });
            }
            job["subtitles"] = subs.ToArray();
            job["art"] = null;
            string title = J.S(J.G(parsed, "title"));
            var md = new Dict();
            md["title"] = title; md["year"] = J.I(J.G(parsed, "year"));
            var se = J.A(J.G(parsed, "season_episode"));
            md["season_episode"] = se.Length == 2 ? new object[] { J.I(se[0]), J.I(se[1]) } : null;
            md["category"] = se.Length == 2 ? "TV Shows" : "Movies";
            md["kind"] = se.Length == 2 ? "episode" : "movie";
            md["format"] = "converted";
            md["runtime"] = Minutes(pr);
            job["metadata"] = md;
        }
        else
        {
            var mf = J.G(pr, "moflex");
            aud["main"] = new Dict { { "keep", true } };
            aud["extra"] = J.A(J.G(mf, "audios")).Select(a => (object)new Dict { { "keep", J.I(J.G(a, "existing")) },
                { "label", J.S(J.G(a, "lang")).ToLowerInvariant() }, { "desc", AudioPicker.KeepText(a) } }).ToArray();
            var vaud = J.A(J.G(mf, "vaud")).Select(x => J.I(x)).ToArray();
            job["main_default_audio"] = vaud.Length > 0 ? vaud[0] : 1;
            job["versions"] = J.A(J.G(mf, "videos")).Select(v => (object)new Dict { { "existing", J.I(J.G(v, "existing")) },
                { "default_audio", J.I(J.G(v, "existing")) + 1 < vaud.Length ? vaud[J.I(J.G(v, "existing")) + 1] : 1 },
                { "label", J.S(J.G(v, "label")) }, { "desc", "Current version " + (J.I(J.G(v, "existing")) + 2) } }).ToArray();
            job["main_label"] = J.S(J.G(mf, "vid_main"));
            var subs = new List<object>();
            foreach (var s in J.A(J.G(mf, "subs")))
                subs.Add(new Dict { { "existing", J.I(J.G(s, "existing")) }, { "label", J.S(J.G(s, "label")) }, { "offset", 0.0 },
                    { "desc", string.Format("Current track {0} ({1}, {2} cues)", J.I(J.G(s, "existing")) + 1, J.S(J.G(s, "format")), J.I(J.G(s, "cues"))) } });
            job["subtitles"] = subs.ToArray();
            job["art"] = J.B(J.G(mf, "art")) ? "keep" : null;
            var nfo = J.G(mf, "nfo");
            if (J.S(J.G(nfo, "title")) != "")
            {
                var md = new Dict();
                foreach (var k in new[] { "title", "genres", "date", "desc", "showdesc", "category", "format" }) md[k] = J.S(J.G(nfo, k));
                md["year"] = J.I(J.G(nfo, "year")); md["runtime"] = J.I(J.G(nfo, "runtime")) > 0 ? J.I(J.G(nfo, "runtime")) : Minutes(pr);
                // season / episode / episode title / type: the file's own fields, the file name only for
                // files made before those were stored (the backend does the fallback)
                var mff = J.G(pr, "meta_from_file");
                var se = J.A(J.G(mff, "season_episode"));
                md["season_episode"] = se.Length == 2 ? new object[] { J.I(se[0]), J.I(se[1]) } : null;
                md["eptitle"] = J.S(J.G(mff, "eptitle"));
                md["kind"] = J.S(J.G(mff, "kind"));
                if (J.S(J.G(mff, "tmdb_id")) != "") md["tmdb_id"] = J.S(J.G(mff, "tmdb_id"));
                md["_from_file"] = true;
                job["metadata"] = md;
            }
            else job["metadata"] = new Dict { { "title", "" } };
        }
        job["super"] = true;
        job["output_dir"] = DefaultOutDir();
        job["output_name"] = "";
        job["overwrite"] = false;
        job["cia"] = new Dict { { "enabled", false } };
        return job;
    }

    static string SubLabel(string lang, string title, bool forced)
    {
        string t = title.ToLowerInvariant();
        if (t.Contains("sdh") || t.Contains("hearing")) return "sdh";
        if (forced || t.Contains("forced")) return "frc";
        if (t.Contains("comment")) return "com";
        lang = lang.ToLowerInvariant();
        if (Regex.IsMatch(lang, "^[a-z][a-z0-9]{1,2}$") && lang != "und") return lang;
        return "eng";
    }

    static string LabelFromName(string f)
    {
        var m = Regex.Match(Path.GetFileName(f), @"\.([A-Za-z][A-Za-z0-9]{1,2})\.(srt|ass|ssa)$", RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value.ToLowerInvariant();
        if (Regex.IsMatch(f, "sdh", RegexOptions.IgnoreCase)) return "sdh";
        if (Regex.IsMatch(f, "forced", RegexOptions.IgnoreCase)) return "frc";
        return "eng";
    }

    static IEnumerable<string> Sidecars(string src)
    {
        string dir = Path.GetDirectoryName(src), b = Path.GetFileNameWithoutExtension(src);
        if (dir == null || !Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.GetFiles(dir).Where(f =>
        {
            string n = Path.GetFileName(f), e = Path.GetExtension(f).ToLowerInvariant();
            return (e == ".srt" || e == ".ass" || e == ".ssa") && n.StartsWith(b, StringComparison.OrdinalIgnoreCase);
        }).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
    }

    async Task LoadSource(string path, Dict job)
    {
        SetStatus("Reading " + Path.GetFileName(path) + "...");
        Dict pr;
        try { pr = await ProbeDict(path); }
        catch (Exception ex) { SetStatus("Could not read " + Path.GetFileName(path) + ": " + ex.Message); return; }
        bool fresh = job == null;
        if (fresh) { job = DefaultJob(pr); await ApplyShowCarry(pr, job); }
        await LoadIntoEditor(pr, job);
        SetStatus(fresh && showCarry != null && chkCarry.On() && J.S(J.G(J.G(job, "metadata"), "title")) == J.S(J.G(showCarry, "title"))
            ? "Filled in from " + J.S(J.G(showCarry, "title")) + " (untick the box on Info + poster to stop)." : "");
    }

    async Task LoadIntoEditor(Dict pr, Dict job)
    {
        probe = pr;
        string kind = J.S(J.G(pr, "kind"));
        txtSource.Text = J.S(J.G(pr, "path"));
        var v = J.G(pr, "video");
        double dur = J.F(J.G(pr, "duration"));
        string durs = dur > 0 ? string.Format("{0}:{1:00}:{2:00}", (int)dur / 3600, (int)dur / 60 % 60, (int)dur % 60) : "";
        if (kind == "video")
            lblInfo.Text = string.Format(J.CI, "Video  {0}x{1}  {2:0.###} fps  {3}  {4} audio  {5} subtitles  detected: {6}", J.I(J.G(v, "width")), J.I(J.G(v, "height")),
                J.F(J.G(v, "fps")), durs, J.A(J.G(pr, "audio")).Length, J.A(J.G(pr, "subtitles")).Length, LayoutName(J.S(J.G(v, "detected"))));
        else
        {
            var mf = J.G(pr, "moflex");
            lblInfo.Text = kind == "super"
                ? string.Format("SUPER MOFLEX  {0}  track 1 {1}{2}  {3} subtitles{4}", J.B(J.G(mf, "is3d")) ? "3D" : "2D", J.S(J.G(mf, "lang_main")) == "" ? "?" : J.S(J.G(mf, "lang_main")),
                    J.G(mf, "audio2") != null ? ", track 2 " + J.S(J.G(J.G(mf, "audio2"), "lang")) : "", J.A(J.G(mf, "subs")).Length, J.B(J.G(mf, "art")) ? "  poster" : "")
                : string.Format("Plain moflex  {0}  (video kept as is: add info, poster, subtitles and audio)", J.B(J.G(mf, "is3d")) ? "3D" : "2D");
        }

        // video tab
        cmbLayout.Items.Clear();
        if (kind == "video")
        {
            cmbLayout.Items.Add(new Item("Auto (detected: " + LayoutName(J.S(J.G(v, "detected"))) + ")", "auto"));
            cmbLayout.Items.Add(new Item("2D", "2d"));
            cmbLayout.Items.Add(new Item("Half side-by-side (HSBS)", "hsbs"));
            cmbLayout.Items.Add(new Item("Full side-by-side (FSBS)", "fsbs"));
            cmbLayout.Items.Add(new Item("Half over-under (HOU)", "hou"));
            cmbLayout.Items.Add(new Item("Full over-under (FOU)", "fou"));
            SelectItem(cmbLayout, J.S(J.G(job, "source_type")));
        }
        else { cmbLayout.Items.Add(new Item("moflex (video is not re-encoded)", "auto")); cmbLayout.SelectedIndex = 0; }
        cmbLayout.IsEnabled = numBitrate.IsEnabled = kind == "video";
        rad3D.IsChecked = J.S(J.G(job, "output")) != "2d"; rad2D.IsChecked = !rad3D.On();
        {
            var cv = J.D(J.G(job, "conv3d"));
            tplRefilling = true;
            try { SelectItem(cmbTpl, cv != null && J.S(J.G(cv, "template")) != "" ? J.S(J.G(cv, "template")) : "best"); }
            finally { tplRefilling = false; }
            conv3dOver = new Dict();
            if (cv != null) foreach (var kv in cv) if (kv.Key != "enabled" && kv.Key != "template" && kv.Key != "keep_sbs") conv3dOver[kv.Key] = kv.Value;
            chkConv3d.IsChecked = cv != null && J.B(J.G(cv, "enabled"));
            chkKeepSbs.IsChecked = cv != null && J.Has(cv, "keep_sbs") ? J.B(J.G(cv, "keep_sbs")) : LastKeepSbs();
            chkConv3d.IsEnabled = kind == "video";
        }
        int br = J.I(J.G(job, "bitrate")); numBitrate.Value = br >= 200 ? Math.Min(8000, br) : numDefBitrate.V();

        // audio
        audio1.Setup(pr); audio2.Setup(pr);
        await audio1.FromJson(J.G(J.G(job, "audio"), "main"));
        lvAud.Clear();
        var ja = J.G(job, "audio");
        if (J.Has(ja, "extra")) foreach (var x in J.A(J.G(ja, "extra"))) { var d = J.D(x); if (d != null) AddAudRow(J.Clone(d)); }
        else if (J.D(J.G(ja, "second")) != null)                 // a job saved by an older build
        {
            var d = J.Clone(J.D(J.G(ja, "second")));
            if (J.G(d, "keep") is bool) d["keep"] = 0;
            AddAudRow(d);
        }
        RenumberAud();
        await audio2.FromJson(null);
        lvVer.Clear();
        var vrows = J.A(J.G(job, "versions")).Select(vx => J.D(vx)).Where(vx => vx != null).Select(vx => J.Clone(vx)).ToList();
        if (!vrows.Any(vx => J.B(J.G(vx, "self"))))                    // this file's own video: row 1 unless moved
            vrows.Insert(0, new Dict { { "self", true }, { "label", J.S(J.G(job, "main_label")) }, { "default_audio", J.I(J.G(job, "main_default_audio")) } });
        foreach (var vd in vrows) AddVerRow(vd);
        RenumberVer();
        txtVerLabel.Text = ""; cmbVerLayout.SelectedIndex = 0;
        for (int vi = 0; vi < vrows.Count; vi++)
            if (J.S(J.G(vrows[vi], "source")) != "") await OfferVersionStreams(J.S(J.G(vrows[vi], "source")), vi + 1, false);

        // subtitles
        cmbSubFrom.Items.Clear();
        if (kind == "super")
            foreach (var s in J.A(J.G(J.G(pr, "moflex"), "subs")))
                cmbSubFrom.Items.Add(new Item(string.Format("Current track {0}: {1} ({2}, {3} cues)", J.I(J.G(s, "existing")) + 1, J.S(J.G(s, "label")).ToUpper(), J.S(J.G(s, "format")), J.I(J.G(s, "cues"))),
                    new Dict { { "existing", J.I(J.G(s, "existing")) }, { "label", J.S(J.G(s, "label")) }, { "desc", string.Format("Current track {0} ({1}, {2} cues)", J.I(J.G(s, "existing")) + 1, J.S(J.G(s, "format")), J.I(J.G(s, "cues"))) } }));
        if (kind == "video")
            foreach (var s in J.A(J.G(pr, "subtitles")))
            {
                bool img = J.B(J.G(s, "image"));
                string txt = string.Format("Source stream #{0}: {1} {2} {3}{4}", J.I(J.G(s, "index")), J.S(J.G(s, "lang")).ToUpper(), J.S(J.G(s, "codec")), J.S(J.G(s, "title")), img ? "  (image: needs OCR)" : "");
                cmbSubFrom.Items.Add(new Item(txt, img ? null : new Dict { { "file", null }, { "stream", J.I(J.G(s, "index")) },
                    { "label", SubLabel(J.S(J.G(s, "lang")), J.S(J.G(s, "title")), J.B(J.G(s, "forced"))) },
                    { "desc", string.Format("Source stream #{0} {1} {2}", J.I(J.G(s, "index")), J.S(J.G(s, "codec")), J.S(J.G(s, "title"))).Trim() } }));
            }
        cmbSubFrom.Items.Add(new Item("Subtitle file (.srt / .ass / .ssa)...", "file"));
        cmbSubFrom.Items.Add(new Item("Text subtitle stream in another video file...", "otherfile"));
        cmbSubFrom.SelectedIndex = 0;
        lvSubs.Clear();
        foreach (var s in J.A(J.G(job, "subtitles"))) AddSubRow((Dict)s);
        RenumberSubs();

        // info
        var md = J.D(J.G(job, "metadata")) ?? new Dict();
        txtTitle.Text = J.S(J.G(md, "title"));
        txtEpTitle.Text = J.S(J.G(md, "eptitle"));
        txtGenres.Text = J.S(J.G(md, "genres"));
        int y = J.I(J.G(md, "year")); txtYear.Text = y > 0 ? y.ToString() : "";
        int rt = J.I(J.G(md, "runtime")); if (rt <= 0) rt = Minutes(pr); txtRuntime.Text = rt > 0 ? rt.ToString() : "";
        curTmdbId = J.S(J.G(md, "tmdb_id"));
        txtDate.Text = J.S(J.G(md, "date"));
        txtDesc.Text = J.S(J.G(md, "desc")).Replace("\r", "");
        origShowDesc = J.S(J.G(md, "showdesc"));
        cmbCategory.Text = J.S(J.G(md, "category")) == "" ? "Movies" : J.S(J.G(md, "category"));
        cmbFormat.SelectedIndex = J.S(J.G(md, "format")) == "native" ? 1 : 0;
        var se = J.A(J.G(md, "season_episode"));
        int ki = KindIndex(J.S(J.G(md, "kind")), CatText());
        if (ki < 0)                                             // a file from before kind= was stored
        {
            int ci = Array.IndexOf(BaseShelf, CatText());
            ki = KindIndex(se.Length == 2 ? "episode" : ci == 2 ? "short" : ci == 3 ? "musicvideo" : "movie", CatText());
        }
        fillingEditor = true;                                   // the file's own shelf stays as it is
        cmbKind.SelectedIndex = ki;
        prevKind = ki;
        fillingEditor = false;
        numS.Value = se.Length == 2 ? Math.Min(99, J.I(se[0])) : 0; numE.Value = se.Length == 2 ? Math.Min(999, J.I(se[1])) : 0;
        numQS.Value = numS.Value; numQE.Value = numE.Value;      // the search starts from the file's, like its title
        txtQuery.Text = txtTitle.Tx() != "" ? txtTitle.Tx() : J.S(J.G(J.G(pr, "parsed"), "title"));
        resultsFilling = true; cmbResults.Items.Clear(); resultsFilling = false;
        btnArtKeep.IsEnabled = J.B(J.G(J.G(pr, "moflex"), "art"));
        string a = J.S(J.G(job, "art"));
        if (a == "keep") await ShowOriginalArt();
        else if (a == "" || a == "none") SetArt("none", null);
        else if (a.StartsWith("http")) SetArt("url", a);
        else SetArt("file", a);

        // output
        txtOutDir.Text = J.S(J.G(job, "output_dir"));
        txtOutName.Text = J.S(J.G(job, "output_name"));
        chkSuper.IsChecked = !J.Has(job, "super") || J.B(J.G(job, "super"));
        chkSavePoster.IsChecked = J.Has(job, "save_poster") ? J.B(J.G(job, "save_poster")) : LastSavePoster();
        chkOverwrite.IsChecked = J.B(J.G(job, "overwrite"));
        chkOverwrite.IsEnabled = kind != "video";
        var cia = J.G(job, "cia");
        chkCia.IsChecked = J.B(J.G(cia, "enabled"));
        chkCiaOnly.IsEnabled = kind != "video";                       // a video file has no moflex to pack yet
        chkCiaOnly.IsChecked = chkCiaOnly.IsEnabled && J.B(J.G(cia, "only"));
        // (a CIA job saved before there was a choice was a Nintendo-player one; otherwise the CLOWNSEC Player)
        cmbCiaPlayer.SelectedIndex = J.Has(cia, "player") ? (J.S(J.G(cia, "player")) == "nintendo" ? 1 : 0) : (J.B(J.G(cia, "enabled")) ? 1 : 0);
        {
            string sv = J.S(J.G(cia, "short")), lv = J.S(J.G(cia, "long"));
            ciaShortMine = J.Has(cia, "short_mine") ? J.B(J.G(cia, "short_mine")) : sv != "";
            ciaLongMine = J.Has(cia, "long_mine") ? J.B(J.G(cia, "long_mine")) : lv != "";   // (older jobs: "" = automatic)
            ciaFilling = true; txtCiaShort.Text = ciaShortMine ? sv : ""; txtCiaLong.Text = ciaLongMine ? lv : ""; ciaFilling = false;
            CiaAutoFill();
        }
        txtCiaPub.Text = J.Has(cia, "publisher") ? J.S(J.G(cia, "publisher")) : "Moflex Studio";
        ciaIconFile = J.B(J.G(cia, "icon_auto")) ? "" : J.S(J.G(cia, "icon"));
        ciaBannerFile = J.B(J.G(cia, "banner_auto")) ? "" : J.S(J.G(cia, "banner"));
        UpdateVideoNote(); UpdateAutoName(); UpdateCiaPreview();
    }

    static string LayoutName(string d) => d == "fsbs" ? "full SBS" : d == "hsbs" ? "half SBS" : d == "hou" ? "half over-under" : d == "fou" ? "full over-under" : d == "2d" ? "2D" : d;

    static void SelectItem(ComboBox c, string tag)
    {
        for (int i = 0; i < c.Items.Count; i++) if (c.Items[i] is Item it && J.S(it.Tag) == tag) { c.SelectedIndex = i; return; }
        if (c.Items.Count > 0) c.SelectedIndex = 0;
    }

    void UpdateVideoNote()
    {
        if (lblVideoNote == null) return;
        string kind = J.S(J.G(probe, "kind"));
        if (probe == null) { lblVideoNote.Text = ""; return; }
        if (kind != "video")
        {
            lblVideoNote.Text = "This is already a moflex, so the picture is kept exactly as it is (no re-encode, takes seconds).\n\n" +
                "Output 3D / 2D only sets the 3D flag the CLOWNSEC player reads. It doesn't change the video. " +
                "It's pre-set from the file (" + (J.B(J.G(J.G(probe, "moflex"), "is3d")) ? "3D" : "2D") + ").";
            return;
        }
        string lay = cmbLayout.SelectedItem is Item it ? (string)it.Tag : "auto";
        if (lay == "auto") lay = J.S(J.G(J.G(probe, "video"), "detected"));
        string s = "Each eye is scaled into 400x240 and letterboxed (black bars), never stretched; the aspect ratio is kept. " +
            "Sources above 30 fps are halved.\n\n";
        if (rad3D.On() && lay == "2d" && chkConv3d.On())
            s = "2D → 3D: iw3 makes the full-size picture 3D first (" + Iw3Summary() + "), then it's encoded as 3D. Slow: a top graphics card does " +
                "about 0.6x real time with Best, so a 2-hour film takes ~3 hours. The file's info records how it was made 3D.";
        else if (rad3D.On() && lay == "2d") s += "3D output needs a 3D source. Set the layout to side-by-side or over-under, tick 2D → 3D (iw3), or choose 2D output.";
        else if (rad3D.On()) s += "3D: the left and right halves become the two eyes (" + (EncoderChoice() == "open"
            ? "the open encoder, straight from the source)." : "lossless 800x240 AVI, then the official Mobiclip encoder, 2 passes).");
        else if (lay != "2d") s += "2D from a side-by-side source: only the left eye is used.";
        else s += EncoderChoice() == "open" ? "2D: the open encoder, straight from the source." : "2D: lossless 400x240 AVI, then the official Mobiclip encoder (2 passes).";
        lblVideoNote.Text = s;
    }

    // ---- shared list helpers
    static void RenumberList(Table lv)
    {
        for (int i = 0; i < lv.Count; i++) lv[i].Text = (i + 2).ToString();   // track / version 2, 3, ...
    }

    void MoveRow(Table lv, int dir)
    {
        var it = lv.Selected; if (it == null) return;
        int i = lv.IndexOf(it), j = i + dir;
        if (j < 0 || j >= lv.Count) return;
        lv.RemoveAt(i); lv.Insert(j, it); lv.Select(it);
        if (lv == lvAud) RenumberAud(); else if (lv == lvVer) RenumberVer(); else RenumberList(lv);
    }

    // ---- extra audio tracks (2..8)
    const int MaxExtraAudio = 7;

    static string AudDesc(Dict d, Dict pr)
    {
        if (J.Has(d, "desc")) return J.S(d["desc"]);
        if (J.Has(d, "keep"))
        {
            object kv = d["keep"]; int k = kv is bool ? 0 : J.I(kv);
            var a = J.A(J.G(J.G(pr, "moflex"), "audios")).FirstOrDefault(x => J.I(J.G(x, "existing")) == k);
            return a != null ? AudioPicker.KeepText(a) : "Current track " + (k + 2);
        }
        string f = J.S(J.G(d, "file"));
        return (f == "" ? "Source" : Path.GetFileName(f)) + " stream #" + J.I(J.G(d, "stream"));
    }

    static string Off(object o) => J.F(o) == 0 ? "" : J.F(o).ToString("0.###", J.CI);

    void AddAudRow(Dict d)
    {
        if (J.S(J.G(d, "_id")) == "") d["_id"] = Guid.NewGuid().ToString("N").Substring(0, 10);
        lvAud.Add(new Row("", J.S(J.G(d, "label")).ToUpper(), AudDesc(d, probe), Off(J.G(d, "offset"))) { Tag = d });
    }

    void RenumberAud()
    {
        RenumberList(lvAud);
        lblAudCount.Text = "Tracks 2-8: " + lvAud.Count + " / " + MaxExtraAudio;
        lblAudCount.Foreground = lvAud.Count > MaxExtraAudio ? Pal.Firebrick : Pal.Gray;
        RefreshVerAudio();
    }

    void AddAudFromUi(bool update)
    {
        if (probe == null) { SetStatus("Open a source file first."); return; }
        string err = audio2.Validate(); if (err != null) { SetStatus(err); return; }
        var d = audio2.ToJson() as Dict;
        if (d == null || d.Count == 0) { SetStatus("Choose where the track comes from first."); return; }
        if (!J.Has(d, "label") || J.S(d["label"]) == "") d["label"] = J.Has(d, "lang") ? J.S(d["lang"]) : "alt";
        d["desc"] = audio2.Describe();
        if (update)
        {
            var it = lvAud.Selected;
            if (it == null) { SetStatus("Select a track in the list first."); return; }
            d["_id"] = J.S(J.G(it.Tag, "_id"));          // versions point at this track: keep its identity
            it.Tag = d; it[1] = J.S(d["label"]).ToUpper(); it[2] = J.S(d["desc"]);
            RefreshVerAudio();
            it[3] = Off(J.G(d, "offset"));
            return;
        }
        if (lvAud.Count >= MaxExtraAudio) { SetStatus("The player holds 8 audio tracks: track 1 plus 7 more."); return; }
        AddAudRow(d); RenumberAud();
    }

    // ---- alternate video versions
    const int MaxVersions = 3;

    static string VerLabelCheck(string l, string fallback)
    {
        l = (l ?? "").Trim(); if (l == "") l = fallback;
        return Regex.IsMatch(l, "^[ -~]{1,7}$") ? l : null;   // the player's font: plain ASCII, 7 characters
    }

    void RenumberVer()
    {
        RefreshVerAudio();
        for (int i = 0; i < lvVer.Count; i++)
        {
            lvVer[i].Text = i == 0 ? "1 main" : (i + 1).ToString();
            lvVer[i].Bold = i == 0;
        }
    }

    void AddVerRow(Dict d)
    {
        if (J.S(J.G(d, "audio_ref")) == "")
        {
            int n = J.I(J.G(d, "default_audio"));
            d["audio_ref"] = n >= 2 && n - 2 < lvAud.Count ? J.S(J.G(lvAud[n - 2].Tag, "_id")) : "t1";
        }
        string desc = J.B(J.G(d, "self")) ? "This file's video" + (probe != null ? "  (" + Path.GetFileName(J.S(J.G(probe, "path"))) + ")" : "")
            : J.Has(d, "desc") ? J.S(d["desc"]) : J.Has(d, "existing") && !J.Has(d, "source")
            ? "Current version " + (J.I(d["existing"]) + 2) : Path.GetFileName(J.S(J.G(d, "source")));
        lvVer.Add(new Row("", J.S(J.G(d, "label")), desc, "") { Tag = d });
    }

    async Task AddVersionFromUi()
    {
        if (probe == null) { SetStatus("Open a source file first."); return; }
        if (lvVer.Count >= MaxVersions + 1) { SetStatus("The player holds 4 versions: the main one plus 3 more."); return; }
        string start = null; try { start = Path.GetDirectoryName(J.S(J.G(probe, "path"))); } catch { }
        string f = await Dialogs.OpenOne(this, "Another version of the same film (video file or moflex)", start, ("Video", VideoExt), ("All files", null));
        if (f == null) return;
        string l = VerLabelCheck(txtVerLabel.Tx(), "V" + (lvVer.Count + 1));
        if (l == null) { SetStatus("A version name is up to 7 plain characters (e.g. B&W, COLOR, IMAX)."); return; }
        bool mf = f.EndsWith(".moflex", StringComparison.OrdinalIgnoreCase);
        var lit = cmbVerLayout.SelectedItem as Item;
        var row = new Dict { { "source", f }, { "label", l }, { "source_type", lit == null ? "auto" : (string)lit.Tag },
            { "desc", Path.GetFileName(f) + (mf ? "  (moflex: used as it is)" : "  (encoded like the main one)") } };
        AddVerRow(row); RenumberVer();
        txtVerLabel.Text = "";
        await OfferVersionStreams(f, lvVer.Count, true);
    }

    /* a version file's own audio and text subtitle streams: always offered in the Audio and Subtitles
     * "add" boxes; with autoAdd, the ones in a language the film doesn't have yet go straight into the
     * lists (the same timeline, so they line up). They're ordinary tracks: the player's lists are global. */
    async Task OfferVersionStreams(string f, int row, bool autoAdd)
    {
        Dict pr;
        try { pr = await ProbeDict(f); }
        catch (Exception ex) { SetStatus("Could not read " + Path.GetFileName(f) + ": " + ex.Message); return; }
        string what = "Version " + row + " (" + Path.GetFileName(f) + ")";
        audio2.AddFileStreams(f, what, pr);
        foreach (var st in J.A(J.G(pr, "subtitles")))
        {
            if (J.B(J.G(st, "image"))) continue;
            string txt = string.Format("{0} stream #{1}: {2} {3} {4}", what, J.I(J.G(st, "index")), J.S(J.G(st, "lang")).ToUpper(), J.S(J.G(st, "codec")), J.S(J.G(st, "title"))).Trim();
            cmbSubFrom.Items.Insert(Math.Max(0, cmbSubFrom.Items.Count - 2), new Item(txt, new Dict { { "file", f }, { "stream", J.I(J.G(st, "index")) },
                { "label", SubLabel(J.S(J.G(st, "lang")), J.S(J.G(st, "title")), J.B(J.G(st, "forced"))) }, { "desc", txt }, { "from_version", f } }));
        }
        if (!autoAdd) return;
        // languages the film already has: track 1 and the list
        var t1 = audio1.ToJson() as Dict;
        string lang1 = J.S(J.G(t1, "lang")); if (lang1 == "") lang1 = J.S(J.G(J.G(probe, "moflex"), "lang_main"));
        var haveA = new HashSet<string>(lvAud.Rows.Select(i => J.S(J.G(i.Tag, "label")).ToLowerInvariant()));
        if (lang1 != "") haveA.Add(lang1.ToLowerInvariant().Substring(0, Math.Min(3, lang1.Length)));
        var haveS = new HashSet<string>(lvSubs.Rows.Select(i => J.S(J.G(i.Tag, "label")).ToLowerInvariant()));
        int na = 0, ns = 0;
        foreach (var a in J.A(J.G(pr, "audio")))
        {
            string l = J.S(J.G(a, "lang")).ToLowerInvariant(), t = J.S(J.G(a, "title")).ToLowerInvariant();
            if (t.Contains("comment")) l = "com";
            if (!Regex.IsMatch(l, "^[a-z][a-z0-9]{1,2}$") || l == "und" || haveA.Contains(l) || lvAud.Count >= MaxExtraAudio) continue;
            AddAudRow(new Dict { { "file", f }, { "stream", J.I(J.G(a, "index")) }, { "offset", 0.0 }, { "lang", l }, { "label", l }, { "from_version", f },
                { "desc", string.Format("{0}  #{1}  {2}  {3} {4}ch", what, J.I(J.G(a, "index")), J.S(J.G(a, "lang")).ToUpper(), J.S(J.G(a, "codec")), J.I(J.G(a, "channels"))) } });
            haveA.Add(l); na++;
        }
        foreach (var st in J.A(J.G(pr, "subtitles")))
        {
            if (J.B(J.G(st, "image")) || lvSubs.Count >= 16) continue;
            string l = SubLabel(J.S(J.G(st, "lang")), J.S(J.G(st, "title")), J.B(J.G(st, "forced")));
            if (haveS.Contains(l)) continue;
            AddSubRow(new Dict { { "file", f }, { "stream", J.I(J.G(st, "index")) }, { "label", l }, { "offset", 0.0 }, { "from_version", f },
                { "desc", string.Format("{0} stream #{1} {2} {3}", what, J.I(J.G(st, "index")), J.S(J.G(st, "codec")), J.S(J.G(st, "title"))).Trim() } });
            haveS.Add(l); ns++;
        }
        RenumberAud(); RenumberSubs();
        int nAudio = J.A(J.G(pr, "audio")).Length, nSubs = J.A(J.G(pr, "subtitles")).Count(x => !J.B(J.G(x, "image")));
        SetStatus(string.Format("{0}: {1} audio and {2} subtitle stream(s). Added {3} audio track(s) and {4} subtitle track(s) in new languages; the rest are in the Audio / Subtitles add boxes.",
            Path.GetFileName(f), nAudio, nSubs, na, ns));
    }

    void ForgetVersionStreams(string f)
    {
        foreach (var lv in new[] { lvAud, lvSubs })
            for (int i = lv.Count - 1; i >= 0; i--)
                if (string.Equals(J.S(J.G(lv[i].Tag, "from_version")), f, StringComparison.OrdinalIgnoreCase)) lv.RemoveAt(i);
        for (int i = cmbSubFrom.Items.Count - 1; i >= 0; i--)
        {
            if (cmbSubFrom.Items[i] is Item it && string.Equals(J.S(J.G(it.Tag, "from_version")), f, StringComparison.OrdinalIgnoreCase)) cmbSubFrom.Items.RemoveAt(i);
        }
        if (cmbSubFrom.SelectedIndex < 0 && cmbSubFrom.Items.Count > 0) cmbSubFrom.SelectedIndex = 0;
        audio2.RemoveFileStreams(f);
        RenumberAud(); RenumberSubs();
    }

    void UpdateSelectedVersion()
    {
        var it = lvVer.Selected;
        if (it == null) { SetStatus("Select a version in the list first."); return; }
        var d = (Dict)it.Tag;
        string l = VerLabelCheck(txtVerLabel.Tx(), J.S(J.G(d, "label")));
        if (l == null) { SetStatus("A version name is up to 7 plain characters (e.g. B&W, COLOR, IMAX)."); return; }
        d["label"] = l; it[1] = l;
        var lit = cmbVerLayout.SelectedItem as Item;
        if (J.Has(d, "source")) d["source_type"] = lit == null ? "auto" : (string)lit.Tag;
        if (cmbVerAudio.SelectedItem is Item ait) d["audio_ref"] = (string)ait.Tag;
        RefreshVerAudio();
    }

    // ---- each version's default audio: "t1" = track 1, else the _id of a row in the audio list
    string Track1Lang()
    {
        string l = J.S(J.G(audio1.ToJson(), "lang"));
        if (l == "") l = J.S(J.G(J.G(probe, "moflex"), "lang_main"));
        return l.ToUpper();
    }

    // the track number a reference points at now (1 = track 1), or 0 if that track is gone
    int TrackNumber(string aref)
    {
        if (aref == "" || aref == "t1") return 1;
        for (int i = 0; i < lvAud.Count; i++) if (J.S(J.G(lvAud[i].Tag, "_id")) == aref) return i + 2;
        return 0;
    }

    void RefreshVerAudio()
    {
        if (cmbVerAudio == null || lvVer == null) return;
        var keep = cmbVerAudio.SelectedItem as Item;
        cmbVerAudio.Items.Clear();
        string l1 = Track1Lang();
        cmbVerAudio.Items.Add(new Item("Track 1" + (l1 != "" ? "  " + l1 : ""), "t1"));
        for (int i = 0; i < lvAud.Count; i++)
            cmbVerAudio.Items.Add(new Item("Track " + (i + 2) + "  " + J.S(J.G(lvAud[i].Tag, "label")).ToUpper(), J.S(J.G(lvAud[i].Tag, "_id"))));
        if (keep == null || !SelectItemQuiet(cmbVerAudio, (string)keep.Tag)) cmbVerAudio.SelectedIndex = 0;
        foreach (var it in lvVer.Rows)
        {
            var d = (Dict)it.Tag;
            int n = TrackNumber(J.S(J.G(d, "audio_ref")));
            if (n == 0) { d["audio_ref"] = "t1"; n = 1; }                    // its track was removed: back to track 1
            string lab = n == 1 ? l1 : J.S(J.G(lvAud[n - 2].Tag, "label")).ToUpper();
            it[3] = "Track " + n + (lab != "" ? "  " + lab : "");
        }
    }

    static bool SelectItemQuiet(ComboBox c, string tag)
    {
        for (int i = 0; i < c.Items.Count; i++) if (c.Items[i] is Item it && (string)it.Tag == tag) { c.SelectedIndex = i; return true; }
        return false;
    }

    // ---- subtitles tab
    void AddSubRow(Dict d)
    {
        lvSubs.Add(new Row("", J.S(J.G(d, "label")).ToUpper(), J.S(J.G(d, "desc")), Off(J.G(d, "offset"))) { Tag = d });
    }

    void RenumberSubs()
    {
        for (int i = 0; i < lvSubs.Count; i++) lvSubs[i].Text = (i + 1).ToString();
        lblSubCount.Text = lvSubs.Count + " / 16";
        lblSubCount.Foreground = lvSubs.Count > 16 ? Pal.Firebrick : Pal.Gray;
    }

    void MoveSub(int dir)
    {
        var it = lvSubs.Selected; if (it == null) return;
        int i = lvSubs.IndexOf(it), j = i + dir;
        if (j < 0 || j >= lvSubs.Count) return;
        lvSubs.RemoveAt(i); lvSubs.Insert(j, it); lvSubs.Select(it); RenumberSubs();
    }

    string SubLabelInput(string fallback)
    {
        string l = txtSubLabel.Tx().Trim().ToLower();
        if (l == "") l = fallback;
        if (!Regex.IsMatch(l, "^[a-z][a-z0-9]{1,2}$")) { SetStatus("Subtitle label must be 2-3 letters/digits starting with a letter."); return null; }
        return l;
    }

    async Task AddSubFromUi()
    {
        if (cmbSubFrom.SelectedItem is not Item it) return;
        if (it.Tag == null) { SetStatus("That subtitle stream is image-based (PGS/VobSub). OCR it to .srt first, then add the file."); return; }
        if (lvSubs.Count >= 16) { SetStatus("The player shows at most 16 subtitle tracks."); return; }
        if (J.S(it.Tag) == "file")
        {
            string start = null;
            if (probe != null) try { start = Path.GetDirectoryName(J.S(J.G(probe, "path"))); } catch { }
            var files = await Dialogs.Open(this, "Subtitle files", true, start, ("Subtitles", new[] { ".srt", ".ass", ".ssa" }), ("All files", null));
            if (files == null) return;
            foreach (var f in files)
            {
                if (lvSubs.Count >= 16) break;
                string l = files.Length == 1 ? SubLabelInput(LabelFromName(f)) : LabelFromName(f);
                if (l == null) return;
                AddSubRow(new Dict { { "file", f }, { "label", l }, { "offset", (double)numSubOffset.V() }, { "desc", "File " + Path.GetFileName(f) } });
            }
        }
        else if (J.S(it.Tag) == "otherfile")
        {
            string f = await Dialogs.OpenOne(this, "Video file with a text subtitle stream", null, ("Video", new[] { ".mkv", ".mp4", ".m4v", ".mov", ".ts", ".m2ts" }), ("All files", null));
            if (f == null) return;
            try
            {
                var pr = await ProbeDict(f);
                int added = 0;
                foreach (var s in J.A(J.G(pr, "subtitles")))
                {
                    string txt = string.Format("{0} stream #{1}: {2} {3} {4}", Path.GetFileName(f), J.I(J.G(s, "index")), J.S(J.G(s, "lang")).ToUpper(), J.S(J.G(s, "codec")), J.S(J.G(s, "title")));
                    if (J.B(J.G(s, "image"))) continue;
                    cmbSubFrom.Items.Insert(cmbSubFrom.Items.Count - 2, new Item(txt, new Dict { { "file", f }, { "stream", J.I(J.G(s, "index")) },
                        { "label", SubLabel(J.S(J.G(s, "lang")), J.S(J.G(s, "title")), J.B(J.G(s, "forced"))) }, { "desc", txt } }));
                    added++;
                }
                SetStatus(added == 0 ? "No text subtitle streams in " + Path.GetFileName(f) : added + " stream(s) from " + Path.GetFileName(f) + " are now in the Add from list.");
                if (added > 0) { cmbSubFrom.SelectedIndex = cmbSubFrom.Items.Count - 2 - added; cmbSubFrom.IsDropDownOpen = true; }
            }
            catch (Exception ex) { SetStatus("Could not read " + Path.GetFileName(f) + ": " + ex.Message); }
            return;
        }
        else
        {
            var d = J.Clone((Dict)it.Tag);
            string l = SubLabelInput(J.S(J.G(d, "label")));
            if (l == null) return;
            d["label"] = l; d["offset"] = (double)numSubOffset.V();
            AddSubRow(d);
        }
        RenumberSubs();
    }

    void UpdateSelectedSub()
    {
        var it = lvSubs.Selected;
        if (it == null) { SetStatus("Select a subtitle track first."); return; }
        var d = (Dict)it.Tag;
        string l = SubLabelInput(J.S(J.G(d, "label"))); if (l == null) return;
        d["label"] = l; d["offset"] = (double)numSubOffset.V();
        if (J.Has(d, "existing") && numSubOffset.V() != 0) { d["offset"] = 0.0; SetStatus("Offsets can't be applied to a track the file already has; re-add it from a file to shift it."); }
        it[1] = l.ToUpper(); it[3] = Off(d["offset"]);
    }

    // ---- runtime from the file itself
    static int Minutes(Dict pr)
    {
        double d = J.F(J.G(pr, "duration"));
        return d > 0 ? Math.Max(1, (int)Math.Round(d / 60.0)) : 0;
    }

    // ---- TV runs: the next episodes reuse the last queued episode's show info + poster
    void CaptureShowCarry(Dict job)
    {
        var md = J.D(J.G(job, "metadata"));
        if (md == null || J.S(J.G(md, "title")) == "") return;          // "keep the file's info": leave the run alone
        var se = J.A(J.G(md, "season_episode"));
        if (se.Length != 2) { showCarry = null; UpdateCarryBox(); return; }   // a movie ends the run
        var c = new Dict();
        foreach (var k in new[] { "title", "genres", "category", "format", "showdesc", "tmdb_id" }) c[k] = J.S(J.G(md, k));
        c["year"] = J.I(J.G(md, "year"));
        c["season"] = J.I(se[0]); c["episode"] = J.I(se[1]);
        string a = J.S(J.G(job, "art"));
        if (a != "" && a != "keep" && a != "none") c["art"] = a;
        showCarry = c;
        UpdateCarryBox();
    }

    void UpdateCarryBox()
    {
        chkCarry.IsVisible = showCarry != null;
        if (showCarry == null) return;
        chkCarry.Content = string.Format("Next episodes: use the info{0} of {1} ({2})   [last queued: S{3:00}e{4:00}]",
            J.Has(showCarry, "art") ? " and poster" : "", J.S(J.G(showCarry, "title")), J.I(J.G(showCarry, "year")),
            J.I(J.G(showCarry, "season")), J.I(J.G(showCarry, "episode")));
    }

    async Task ApplyShowCarry(Dict pr, Dict job)
    {
        if (showCarry == null || !chkCarry.On()) return;
        var md = J.D(J.G(job, "metadata"));
        if (md == null) { md = new Dict(); job["metadata"] = md; }
        if (J.B(J.G(md, "_from_file"))) return;                          // a SUPER MOFLEX with its own info: leave it
        var se = J.A(J.G(J.G(pr, "parsed"), "season_episode"));
        // only files that look like episodes: S01E05 / 1x05 in the name, or the show's own name -- never a movie dropped after a TV run
        static string norm(string x) => Regex.Replace(x.ToLowerInvariant(), "[^a-z0-9]", "");
        string pt = norm(J.S(J.G(J.G(pr, "parsed"), "title"))), st = norm(J.S(J.G(showCarry, "title")));
        if (se.Length != 2 && (pt == "" || st == "" || !(pt.Contains(st) || st.Contains(pt)))) return;
        int s = se.Length == 2 ? J.I(se[0]) : J.I(J.G(showCarry, "season"));
        int e = se.Length == 2 ? J.I(se[1]) : J.I(J.G(showCarry, "episode")) + 1;
        foreach (var k in new[] { "title", "genres", "category", "format", "showdesc", "tmdb_id" }) md[k] = J.S(J.G(showCarry, k));
        md["year"] = J.I(J.G(showCarry, "year"));
        md["season_episode"] = new object[] { s, e }; md["kind"] = "episode";
        md["eptitle"] = ""; md["date"] = ""; md["desc"] = J.S(J.G(showCarry, "showdesc"));
        if (J.Has(showCarry, "art")) job["art"] = showCarry["art"];
        showCarry["season"] = s; showCarry["episode"] = e;               // so a file without S/E in its name counts on
        UpdateCarryBox();
        string tid = J.S(J.G(showCarry, "tmdb_id"));
        if (tid == "") return;
        try
        {
            var d = await Backend.Call("tmdb-details", "tv", tid, s + ":" + e);
            md["eptitle"] = J.S(J.G(d, "eptitle"));
            md["date"] = J.S(J.G(d, "date"));
            if (J.S(J.G(d, "eptitle")) != "") md["desc"] = J.S(J.G(d, "desc"));
        }
        catch (Exception ex) { Log(string.Format("! TMDB S{0:00}e{1:00}: {2}", s, e, ex.Message)); }
    }

    // ---- info tab
    bool resultsFilling;
    async Task TmdbSearch()
    {
        if (J.S(J.G(settings, "tmdb_token")) != txtToken.Tx().Trim()) SaveSettings();
        string q = txtQuery.Tx().Trim(); if (q == "") return;
        string year = "";
        var ym = Regex.Match(q, @"\s*\((\d{4})\)\s*$");
        if (ym.Success) { year = ym.Groups[1].Value; q = q.Substring(0, ym.Index); }
        SetStatus("Searching TMDB for " + q + "...");
        try
        {
            var r = J.A(await Backend.Call("tmdb-search", IsEpisodeKind() ? "tv" : "movie", q, year == "" ? txtYear.Tx().Trim() : year));
            if (r.Length == 0 && year == "" && txtYear.Tx().Trim() != "")
                r = J.A(await Backend.Call("tmdb-search", IsEpisodeKind() ? "tv" : "movie", q));
            resultsFilling = true;
            cmbResults.Items.Clear();
            foreach (var x in r)
            {
                string ov = J.S(J.G(x, "overview")); if (ov.Length > 70) ov = ov.Substring(0, 70) + "...";
                cmbResults.Items.Add(new Item(string.Format("{0} ({1})  {2}", J.S(J.G(x, "title")), J.S(J.G(x, "year")), ov), x));
            }
            resultsFilling = false;
            SetStatus(r.Length == 0 ? "No TMDB results." : r.Length + " result(s): pick one.");
            if (r.Length > 0) cmbResults.IsDropDownOpen = true;
        }
        catch (Exception ex) { resultsFilling = false; SetStatus("TMDB: " + ex.Message); }
    }

    async Task TmdbPick()
    {
        if (resultsFilling) return;
        if (cmbResults.SelectedItem is not Item it) return;
        bool tv = IsEpisodeKind();
        var args = new List<string> { "tmdb-details", tv ? "tv" : "movie", J.S(J.G(it.Tag, "id")) };
        if (tv && numQE.V() > 0) args.Add((int)numQS.V() + ":" + (int)numQE.V());   // TMDB has season 0 (specials), no episode 0
        SetStatus("Getting TMDB details...");
        try
        {
            var d = await Backend.Call(args.ToArray());
            txtTitle.Text = J.S(J.G(d, "title"));
            int y = J.I(J.G(d, "year")); txtYear.Text = y > 0 ? y.ToString() : "";
            txtGenres.Text = J.S(J.G(d, "genres"));
            int rt = Minutes(probe); if (rt <= 0) rt = J.I(J.G(d, "runtime"));   // the file's real length beats TMDB's
            txtRuntime.Text = rt > 0 ? rt.ToString() : "";
            curTmdbId = J.S(J.G(it.Tag, "id"));
            txtDate.Text = J.S(J.G(d, "date"));
            txtDesc.Text = J.S(J.G(d, "desc"));
            txtEpTitle.Text = J.S(J.G(d, "eptitle"));
            if (tv) { numS.Value = numQS.Value; numE.Value = numQE.Value; }   // the episode looked up is the one saved
            origShowDesc = J.S(J.G(d, "showdesc"));
            if (!IsAnimeKind() && (CatText() == "" || BaseShelf.Contains(CatText())))
                cmbCategory.Text = J.S(J.G(d, "category"));          // a shelf of its own (Anime...) stays
            if (CatText().Equals("Anime", StringComparison.OrdinalIgnoreCase) && (cmbKind.SelectedIndex == 0 || cmbKind.SelectedIndex == 1))
                cmbKind.SelectedIndex = cmbKind.SelectedIndex == 1 ? 2 : 3;
            string pu = J.S(J.G(d, "poster_url"));
            if (pu != "" && currentArtMode == "none") SetArt("url", pu);
            else if (pu != "") { artUrl = pu; lblArt.Text = "TMDB poster available: press None, then pick the result again to use it."; }
            SetStatus("Filled from TMDB." + (tv && numQE.V() == 0 ? " Set S and E next to the search, then pick the show again for the episode title." : ""));
        }
        catch (Exception ex) { SetStatus("TMDB: " + ex.Message); }
    }

    // ============================================================ the poster
    void ShowArt(SKBitmap b)
    {
        var old = artImage; artImage = b; old?.Dispose();
        var oldSrc = picArt.Source as IDisposable;
        picArt.Source = Img.ToAvalonia(b);
        oldSrc?.Dispose();
    }

    int artSeq;
    void SetArt(string mode, string value)
    {
        currentArtMode = mode;
        int seq = ++artSeq;
        ShowArt(null);
        if (mode == "none") { artFile = artUrl = ""; lblArt.Text = "No poster."; }
        else if (mode == "file")
        {
            artFile = value; lblArt.Text = "From file: " + Path.GetFileName(value);
            try { ShowArt(Img.Load(value)); }
            catch { lblArt.Text += " (no preview)"; }
        }
        else if (mode == "url")
        {
            artUrl = value; lblArt.Text = "TMDB poster (downloaded at build time).";
            _ = LoadArtUrl(value, seq);
        }
        else if (mode == "keep") lblArt.Text = "The poster the file already has.";
        if (tabs.SelectedIndex == TabCia) UpdateCiaPreview();
    }

    async Task LoadArtUrl(string url, int seq)
    {
        try
        {
            var bytes = await http.GetByteArrayAsync(url);
            var b = await Task.Run(() => Img.Decode(bytes));
            if (seq != artSeq || b == null) { b?.Dispose(); return; }
            ShowArt(b);
            if (tabs.SelectedIndex == TabCia) UpdateCiaPreview();      // (LoadCompleted)
        }
        catch { }
    }

    async Task ShowOriginalArt()
    {
        if (probe == null || !J.B(J.G(J.G(probe, "moflex"), "art"))) { SetArt("none", null); return; }
        SetArt("keep", null);
        int seq = artSeq;
        string png = Path.Combine(Path.GetTempPath(), "moflex_studio_art_" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            await Backend.Call("export-art", J.S(J.G(probe, "path")), png);
            var b = Img.Load(png);
            File.Delete(png);
            if (seq != artSeq) { b.Dispose(); return; }
            ShowArt(b);
            if (tabs.SelectedIndex == TabCia) UpdateCiaPreview();
        }
        catch (Exception ex) { lblArt.Text += " (preview failed: " + ex.Message + ")"; }
    }

    // ---- output naming preview (mirrors library_name in moflex_studio.py)
    static string FatClean(string n)
    {
        n = n.Replace("/", " - ").Replace(":", " -").Replace("*", "").Replace("?", "").Replace("\"", "'").Replace("<", "").Replace(">", "").Replace("|", "").Replace("\\", " ");
        return Regex.Replace(n, @"\s+", " ").Trim();
    }

    string AutoName()
    {
        if (probe == null) return "";
        string kind = J.S(J.G(probe, "kind")), src = J.S(J.G(probe, "path"));
        bool is3d = rad3D.On();
        if (txtOutName.Tx().Trim() != "") { string n = FatClean(txtOutName.Tx().Trim()); return n.EndsWith(".moflex", StringComparison.OrdinalIgnoreCase) ? n : n + ".moflex"; }
        if (txtTitle.Tx().Trim() != "" && chkSuper.On())
        {
            string t = txtTitle.Tx().Trim(), y = txtYear.Tx().Trim() == "" ? "0" : txtYear.Tx().Trim(), tag = is3d ? " (3D)" : "";
            if (IsEpisodeKind() && (numS.V() > 0 || numE.V() > 0))
            {
                string p = string.Format("{0} ({1}){2} (S) - S{3:00}e{4:00}", t, y, tag, (int)numS.V(), (int)numE.V());
                string ep = txtEpTitle.Tx().Trim();
                return FatClean(p + (ep != "" ? " - " + ep : "")) + ".moflex";
            }
            return FatClean(string.Format("{0} ({1}){2} (S)", t, y, tag)) + ".moflex";
        }
        if (kind == "video") return Path.GetFileNameWithoutExtension(src) + (is3d ? "_3D" : "_2D") + ".moflex";
        return Path.GetFileName(src);
    }

    void UpdateAutoName()
    {
        if (lblAutoName == null || rad3D == null || txtTitle == null || chkSuper == null) return;
        string n = AutoName();
        lblAutoName.Text = n == "" ? "" : (txtOutName.Tx().Trim() == "" ? "Automatic: " : "Will be saved as: ") + n;
    }

    // ============================================================ editor <-> job
    void ClearEditor()
    {
        probe = null; editing = null;
        txtSource.Text = "";
        lblInfo.Text = "Open or drop a video file, moflex or SUPER MOFLEX (drop several, or a folder, to queue them all).";
        cmbLayout.Items.Clear(); cmbLayout.IsEnabled = false;
        numBitrate.Value = numDefBitrate.V(); numBitrate.IsEnabled = false;
        audio1.Setup(null); audio2.Setup(null);
        lvAud.Clear(); RenumberAud(); lvVer.Clear(); txtVerLabel.Text = "";
        lvSubs.Clear(); cmbSubFrom.Items.Clear(); txtSubLabel.Text = ""; numSubOffset.Value = 0; RenumberSubs();
        foreach (var t in new[] { txtTitle, txtEpTitle, txtGenres, txtYear, txtRuntime, txtDate, txtDesc, txtQuery, txtOutName }) t.Text = "";
        resultsFilling = true; cmbResults.Items.Clear(); resultsFilling = false;
        cmbCategory.Text = "Movies"; cmbFormat.SelectedIndex = 0; cmbKind.SelectedIndex = 0; prevKind = 0; numS.Value = numE.Value = numQS.Value = numQE.Value = 0;
        if (!IsEpisodeKind()) { numS.IsEnabled = numE.IsEnabled = numQS.IsEnabled = numQE.IsEnabled = txtEpTitle.IsEnabled = false; }
        origShowDesc = ""; btnArtKeep.IsEnabled = false; SetArt("none", null);
        curTmdbId = "";
        txtOutDir.Text = DefaultOutDir(); chkSuper.IsChecked = true; chkOverwrite.IsChecked = false; chkSavePoster.IsChecked = LastSavePoster();
        btnAdd.SetText("Add to queue"); btnCancelEdit.IsVisible = false; lblEditing.Text = "";
        chkConv3d.IsChecked = false; chkKeepSbs.IsChecked = LastKeepSbs(); conv3dOver.Clear(); SelectItem(cmbTpl, "best");
        UpdateVideoNote(); UpdateAutoName();
        if (tabs.SelectedIndex == TabSettings && toolsReady) tabs.SelectedIndex = 0;
    }

    Dict BuildJob(out string error)
    {
        error = null;
        if (probe == null) { error = "Open a source file first."; return null; }
        string kind = J.S(J.G(probe, "kind"));
        var job = new Dict();
        job["source"] = J.S(J.G(probe, "path"));
        job["source_type"] = cmbLayout.SelectedItem is Item lit ? (string)lit.Tag : "auto";
        job["output"] = rad3D.On() ? "3d" : "2d";
        job["bitrate"] = (int)numBitrate.V();
        job["encoder"] = EncoderChoice();
        if (kind == "video" && job["encoder"].ToString() == "open" && !File.Exists(OpenEncPath()))
        { error = "The open encoder isn't installed: Settings > Download missing tools (or choose Mobiclip)."; tabs.SelectedIndex = TabSettings; return null; }
        if (kind == "video" && rad3D.On())
        {
            string lay = (string)job["source_type"];
            if (lay == "auto") lay = J.S(J.G(J.G(probe, "video"), "detected"));
            if (lay == "2d" && !chkConv3d.On()) { error = "3D output needs a 3D source: set Video > Source layout to side-by-side or over-under, tick 2D → 3D (iw3), or choose 2D."; tabs.SelectedIndex = 0; return null; }
            if (lay == "2d" && chkConv3d.On())
            {
                if (!J.B(J.G(iw3Status, "installed"))) { error = "2D → 3D needs iw3: Video > Install iw3."; tabs.SelectedIndex = 0; return null; }
                var cv = new Dict(conv3dOver);
                cv["enabled"] = true; cv["template"] = TplName(); cv["keep_sbs"] = chkKeepSbs.On();
                job["conv3d"] = cv;
                if (LastKeepSbs() != chkKeepSbs.On()) { settings["keep_sbs"] = chkKeepSbs.On(); try { SaveSettings(); } catch { } }   // the next file's default
            }
        }
        error = audio1.Validate();
        if (error != null) { tabs.SelectedIndex = 1; return null; }
        if (lvAud.Count > MaxExtraAudio) { error = "At most 8 audio tracks (track 1 plus 7)."; tabs.SelectedIndex = 1; return null; }
        job["audio"] = new Dict { { "main", audio1.ToJson() ?? new Dict() },
            { "extra", lvAud.Rows.Select(i => (object)J.Clone((Dict)i.Tag)).ToArray() } };
        if (lvVer.Count > MaxVersions + 1) { error = "At most 4 video versions (the main one plus 3)."; tabs.SelectedIndex = 0; return null; }
        var vrowsOut = lvVer.Rows.Select(i => J.Clone((Dict)i.Tag)).ToList();
        foreach (var vd in vrowsOut) { vd.Remove("desc"); int tn = TrackNumber(J.S(J.G(vd, "audio_ref"))); vd["default_audio"] = tn < 1 ? 1 : tn; }
        job["main_label"] = vrowsOut.Count > 0 ? J.S(J.G(vrowsOut[0], "label")) : "";
        // just this file's video = no versions; otherwise the list in order, row 1 the main one
        job["versions"] = vrowsOut.Count <= 1 ? new object[0] : vrowsOut.Select(vd2 => (object)vd2).ToArray();
        if (!chkSuper.On() && (lvAud.Count > 0 || lvVer.Count > 1))
        { error = "Extra audio tracks and video versions live in the SUPER MOFLEX trailer: tick SUPER MOFLEX on the Output tab, or remove them."; tabs.SelectedIndex = 4; return null; }
        if (lvSubs.Count > 16) { error = "At most 16 subtitle tracks."; tabs.SelectedIndex = 2; return null; }
        job["subtitles"] = lvSubs.Rows.Select(i => (object)J.Clone((Dict)i.Tag)).ToArray();
        if (txtTitle.Tx().Trim() != "")
        {
            int.TryParse(txtYear.Tx().Trim(), out int y);
            int.TryParse(txtRuntime.Tx().Trim(), out int rt);
            bool tv = IsEpisodeKind();
            var md = new Dict {
                { "title", txtTitle.Tx().Trim() }, { "year", y }, { "category", CatText() == "" ? KindShelf[Math.Max(0, cmbKind.SelectedIndex)] : CatText() },
                { "genres", txtGenres.Tx().Trim() }, { "runtime", rt }, { "date", txtDate.Tx().Trim() },
                { "desc", txtDesc.Tx().Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim() }, { "showdesc", origShowDesc },
                { "eptitle", tv ? txtEpTitle.Tx().Trim() : "" }, { "format", cmbFormat.SelectedItem as string ?? "converted" },
                // season 0 = the show's specials, episode 0 = a season's special: only S00E00 says nothing
                { "season_episode", tv && (numS.V() > 0 || numE.V() > 0) ? new object[] { (int)numS.V(), (int)numE.V() } : null },
                { "kind", KindValue() } };
            if (curTmdbId != "") md["tmdb_id"] = curTmdbId;
            job["metadata"] = md;
        }
        else job["metadata"] = null;
        job["art"] = currentArtMode == "keep" ? "keep" : currentArtMode == "none" ? (kind == "super" && J.B(J.G(J.G(probe, "moflex"), "art")) ? "none" : null)
                   : currentArtMode == "file" ? artFile : artUrl;
        if (J.S(job["art"]) == "" && currentArtMode != "none" && currentArtMode != "keep") job["art"] = null;
        job["super"] = chkSuper.On();
        job["output_dir"] = txtOutDir.Tx().Trim();
        job["output_name"] = txtOutName.Tx().Trim();
        job["overwrite"] = chkOverwrite.On();
        job["save_poster"] = chkSavePoster.On();
        if (LastSavePoster() != chkSavePoster.On()) { settings["save_poster"] = chkSavePoster.On(); try { SaveSettings(); } catch { } }   // the next file's default
        job["cia"] = new Dict { { "enabled", false } };
        if (chkCia.On())
        {
            try { job["cia"] = CiaJob(); }
            catch (Exception ex) { error = "CIA: " + ex.Message; tabs.SelectedIndex = TabCia; return null; }
        }
        if (job["output_dir"] as string != "" && !Directory.Exists((string)job["output_dir"]))
        {
            try { Directory.CreateDirectory((string)job["output_dir"]); }
            catch { error = "Output folder can't be created."; tabs.SelectedIndex = 4; return null; }
        }
        // FAT32 (the 3DS SD card) can't hold a file of 4 GB or more: refuse up front, not after an hour of encoding
        {
            double dur = J.F(J.G(probe, "duration")), adpcm = 44100.0 / 1024 * (8 + 1024);   // bytes/s per ADPCM track
            double est = kind == "video" ? (int)numBitrate.V() * 1000.0 / 8 * dur * 1.03 + adpcm * dur
                                         : new FileInfo(J.S(J.G(probe, "path"))).Length;
            foreach (var ex in J.A(J.G(J.G(job, "audio"), "extra"))) if (!J.Has(ex, "keep")) est += adpcm * dur;
            foreach (var vx in J.A(J.G(job, "versions")))
            {
                string vs = J.S(J.G(vx, "source"));
                if (vs == "") continue;   // a kept version is already counted in the file's size
                est += vs.EndsWith(".moflex", StringComparison.OrdinalIgnoreCase) && File.Exists(vs) ? new FileInfo(vs).Length
                     : (int)numBitrate.V() * 1000.0 / 8 * dur * 1.03 + adpcm * dur;
            }
            if (est > 4294967295.0)
            {
                error = string.Format("The output would be about {0:0.00} GB, over the 4 GB a 3DS (FAT32) SD card can hold. Lower the bitrate on the Video tab, or drop track 2.", est / 1073741824.0);
                tabs.SelectedIndex = 0; return null;
            }
        }
        bool encodes = kind == "video" || J.A(job["versions"]).Any(vv => J.S(J.G(vv, "source")) != "" && !J.S(J.G(vv, "source")).EndsWith(".moflex", StringComparison.OrdinalIgnoreCase));
        if (encodes && !File.Exists(Path.Combine(ToolPath("encoder_dir", Path.Combine(appDir, "encoder")), "MobiclipMulticoreEncoder.exe")))
        { error = "The Mobiclip encoder is missing (" + (Paths.IsWin ? "app\\encoder" : "app/encoder") + "), so video files can't be converted."; return null; }
        return job;
    }

    void AddToQueue()
    {
        var job = BuildJob(out string err);
        if (job == null) { SetStatus(err); return; }
        if (editing != null && queue.Contains(editing) && editing != running)
        {
            editing.Job = job; editing.Probe = probe; editing.Status = "Pending"; editing.Error = ""; editing.Output = "";
            RefreshQ(editing);
            SetStatus("Queue item updated.");
        }
        else { AddQueueItem(new QItem { Job = job, Probe = probe }); SetStatus("Added to the queue."); }
        SaveQueue();
        RememberOutDir(J.S(job["output_dir"]));
        CaptureShowCarry(job);
        ClearEditor();
    }

    // ---------------------------------------------------------------- genres checklist
    static readonly string[] GenreList = {
        "Action", "Adventure", "Animation", "Comedy", "Crime", "Documentary", "Drama", "Family", "Fantasy",
        "History", "Horror", "Music", "Mystery", "Romance", "Science Fiction", "Thriller", "War", "Western",
        "Kids", "Reality", "Sci-Fi & Fantasy", "Action & Adventure", "War & Politics", "Soap", "Talk", "News",
        "TV Movie", "Anime" };

    // ticks what the box already has (any case); genres typed that aren't in the list are kept. The result is
    // the box's genres in their order, then the newly ticked ones in the order they were ticked
    async Task PickGenres()
    {
        var order = new List<string>();
        foreach (var g in txtGenres.Tx().Split(','))
        {
            string t = g.Trim(); if (t == "") continue;
            string known = GenreList.FirstOrDefault(k => k.Equals(t, StringComparison.OrdinalIgnoreCase)) ?? t;
            if (!order.Any(o => o.Equals(known, StringComparison.OrdinalIgnoreCase))) order.Add(known);
        }
        var others = order.Where(o => !GenreList.Contains(o)).ToList();
        var dlg = new Window { Title = "Genres", SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, ShowInTaskbar = false,
                               WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = Icon };
        var grid = U.G("Auto,Auto,Auto", string.Join(",", Enumerable.Repeat("Auto", (GenreList.Length + 2) / 3)));
        grid.ColumnSpacing = 18;
        int rows = (GenreList.Length + 2) / 3;
        for (int i = 0; i < GenreList.Length; i++)
        {
            string g = GenreList[i];
            var cb = new CheckBox { Content = g, IsChecked = order.Contains(g) };
            cb.IsCheckedChanged += (s, e) =>
            {
                if (cb.IsChecked == true) { if (!order.Contains(g)) order.Add(g); }
                else order.Remove(g);
            };
            grid.Children.Add(cb.At(i % rows, i / rows));
        }
        bool ok = false;
        var bOk = U.B("OK", 84); bOk.IsDefault = true; bOk.Click += (s, e) => { ok = true; dlg.Close(); };
        var bCancel = U.B("Cancel", 84); bCancel.IsCancel = true; bCancel.Click += (s, e) => dlg.Close();
        var bClear = U.B("Untick all", 84);
        bClear.Click += (s, e) => { foreach (var cb in grid.Children.OfType<CheckBox>()) cb.IsChecked = false; };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { bClear, bOk, bCancel } };
        var panel = new StackPanel { Margin = new Thickness(14), Spacing = 10, Children = { grid } };
        if (others.Count > 0) panel.Children.Add(U.Note("Also kept (not in the list): " + string.Join(", ", others), 520));
        panel.Children.Add(buttons);
        dlg.Content = panel;
        await dlg.ShowDialog(this);
        if (ok) txtGenres.Text = string.Join(", ", order);
    }
}
