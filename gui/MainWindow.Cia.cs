// CIA (the CLOWNSEC Player via makerom, or Nintendo's player via VidInjector9002-CLI; see build_cia)
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SkiaSharp;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    string CiaTitle()
    {
        if (txtTitle.Tx().Trim() != "") return txtTitle.Tx().Trim();
        string t = J.S(J.G(J.G(J.G(probe, "moflex"), "nfo"), "title"));          // a SUPER MOFLEX's own info
        return t != "" ? t : Path.GetFileNameWithoutExtension(J.S(J.G(probe, "path")));
    }
    string CiaShort() => txtCiaShort.Tx().Trim() != "" ? txtCiaShort.Tx().Trim() : CiaTitle();   // (a name is required)
    string CiaLong() => ciaLongMine ? txtCiaLong.Tx().Trim() : CiaAutoLong();                    // (blank = none)
    void CiaAutoFill()
    {
        if (txtCiaShort == null) return;
        ciaFilling = true;
        if (!ciaShortMine) txtCiaShort.Text = probe == null ? "" : CiaTitle();
        if (!ciaLongMine) txtCiaLong.Text = probe == null ? "" : CiaAutoLong();
        ciaFilling = false;
    }
    string CiaAutoLong()
    {
        if (IsEpisodeKind() && (numS.V() > 0 || numE.V() > 0))
            return string.Format("S{0:00}E{1:00} {2}", (int)numS.V(), (int)numE.V(), txtEpTitle.Tx().Trim()).Trim();
        string y = txtYear.Tx().Trim() != "" || txtTitle.Tx().Trim() != "" ? txtYear.Tx().Trim() : J.S(J.G(J.G(J.G(probe, "moflex"), "nfo"), "year"));
        return y != "" ? CiaTitle() + " (" + y + ")" : CiaTitle();
    }
    // the app's unique ID (C0000-EFFFF, the range VidInjector keeps clear of other titles) and product code,
    // from the names: building the same film again installs over its old CIA instead of beside it
    static uint CiaHash(string s) => CiaArt.Hash(s);
    string CiaUniqueId() => (0xC0000 + CiaHash(CiaShort() + "|" + CiaLong()) % 0x30000).ToString("X5");
    string CiaProductCode()
    {
        const string a = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; uint h = CiaHash("pc|" + CiaShort() + "|" + CiaLong());
        var sb = new StringBuilder("M"); for (int i = 0; i < 3; i++) { sb.Append(a[(int)(h % 32)]); h /= 32; } return sb.ToString();
    }
    // the banner's second line: the year or episode, not the title again
    string CiaSub()
    {
        string sh = CiaShort(), lg = CiaLong();
        if (lg == sh) return "";
        if (lg.StartsWith(sh, StringComparison.OrdinalIgnoreCase)) return lg.Substring(sh.Length).Trim().Trim('(', ')', '-', ':').Trim();
        return lg;
    }
    SKBitmap CiaPoster() => currentArtMode == "none" ? null : artImage;

    static void SetPic(Image pic, SKBitmap b)
    {
        var old = pic.Source as IDisposable;
        pic.Source = b == null ? null : Img.ToAvalonia(b);
        old?.Dispose();
        b?.Dispose();
    }

    void UpdateCiaPreview()
    {
        if (picCiaIcon == null || lblCiaId == null) return;
        CiaAutoFill();
        SKBitmap ic = null, bn = null;
        try { ic = ciaIconFile != "" ? CiaArt.Crop(ciaIconFile, 48, 48) : CiaArt.AutoIcon(CiaPoster(), CiaShort()); } catch { }
        try { bn = ciaBannerFile != "" ? CiaArt.Crop(ciaBannerFile, 200, 120) : CiaArt.AutoBanner(CiaPoster(), CiaShort(), CiaSub()); } catch { }
        SetPic(picCiaIcon, ic); SetPic(picCiaBanner, bn);
        lblCiaId.Text = probe == null ? "" : "Title ID 00040000000" + CiaUniqueId() + "00 (from the names: building it again updates the same app)";
    }

    static void SaveArt(SKBitmap b, string file) { using (b) Img.SavePng(b, file); }

    // a picked image the CIA tools may not read (WebP, GIF...): the same picture, full size, as a PNG under cia_art
    static string CiaReadable(string file, string dir, string name)
    {
        if (file == "") return file;
        string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") return file;
        string png = System.IO.Path.Combine(dir, name + ".png");
        SaveArt(Img.Load(file), png);
        return png;
    }

    // the job's "cia": the images saved under <data>/cia_art (the queue outlives the editor)
    Dict CiaJob()
    {
        string dir = Path.Combine(dataDir, "cia_art"); Directory.CreateDirectory(dir);
        string id = Guid.NewGuid().ToString("N").Substring(0, 12);
        string icon = ciaIconFile, banner = ciaBannerFile;
        if (icon != "" && !File.Exists(icon)) throw new Exception("the icon image is gone: " + icon);
        if (banner != "" && !File.Exists(banner)) throw new Exception("the banner image is gone: " + banner);
        icon = CiaReadable(icon, dir, id + "_icon_own"); banner = CiaReadable(banner, dir, id + "_banner_own");
        if (icon == "") { icon = Path.Combine(dir, id + "_icon.png"); SaveArt(CiaArt.AutoIcon(CiaPoster(), CiaShort()), icon); }
        if (banner == "") { banner = Path.Combine(dir, id + "_banner.png"); SaveArt(CiaArt.AutoBanner(CiaPoster(), CiaShort(), CiaSub()), banner); }
        string poster = "";       // the CLOWNSEC Player lists the film with a poster: one drawn for it when it has none
        if (CiaClownsec && CiaPoster() == null)
        {
            poster = Path.Combine(dir, id + "_poster.png");
            SaveArt(CiaArt.AutoPoster(CiaTitle(), CiaSub()), poster);
        }
        return new Dict { { "poster", poster },
            { "enabled", true }, { "short", CiaShort() }, { "long", CiaLong() }, { "long_exact", true }, { "short_mine", ciaShortMine }, { "long_mine", ciaLongMine },
            { "publisher", txtCiaPub.Tx().Trim() },
            { "icon", icon }, { "banner", banner }, { "icon_auto", ciaIconFile == "" }, { "banner_auto", ciaBannerFile == "" },
            { "unique_id", CiaUniqueId() }, { "product_code", CiaProductCode() }, { "only", chkCiaOnly.On() && chkCiaOnly.IsEnabled },
            { "player", CiaClownsec ? "clownsec" : "nintendo" } };
    }

    // ---- several films in one CIA (VidInjector's multi mode: a menu of up to 27 films, each with its picture)
    // Title = its name in Nintendo's CIA menu ("Title (Year)"); ListTitle = what the CLOWNSEC Player lists it as (a movie's
    // title, an episode's own title); Picture = the user's own image ("" = auto)
    class CiaFilm { public string Path, Title, Name, Sub, ListTitle = "", OrigListTitle = "", Picture = ""; public bool IsEp; public SKBitmap Poster; public Dict Probe; }

    async Task<CiaFilm> CiaFilmFrom(string path)
    {
        var pr = J.D(await Backend.Call("probe", path));
        var mf = J.G(pr, "moflex"); var nfo = J.G(mf, "nfo");
        var f = new CiaFilm { Path = path, Probe = pr };
        string t = J.S(J.G(nfo, "title")), y = J.S(J.G(nfo, "year")), se = J.S(J.G(nfo, "season")), ep = J.S(J.G(nfo, "episode")), et = J.S(J.G(nfo, "eptitle"));
        if (t == "") t = System.IO.Path.GetFileNameWithoutExtension(path);
        f.Name = t;
        if (int.TryParse(se, out int si) && int.TryParse(ep, out int ei)) { f.Sub = string.Format("S{0:00}E{1:00}", si, ei); f.Title = (f.Sub + " " + et).Trim(); f.IsEp = true; }
        else { f.Sub = y; f.Title = y != "" ? t + " (" + y + ")" : t; }
        f.ListTitle = f.OrigListTitle = f.IsEp ? (et != "" ? et : f.Sub) : t;
        if (J.B(J.G(mf, "art")))
        {
            string png = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "moflex_studio_art_" + Guid.NewGuid().ToString("N") + ".png");
            try { await Backend.Call("export-art", path, png); f.Poster = Img.Load(png); }
            catch { }
            try { File.Delete(png); } catch { }
        }
        return f;
    }

    async Task MultiCiaDialog()
    {
        var films = new List<CiaFilm>();
        string iconFile = "", bannerFile = "";
        var dlg = new Window { Title = "Several films in one CIA", Width = 700, Height = 610, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = Icon, FontSize = FontSize };
        var lv = new Table(("#", 32), ("Title in the menu", 0), ("File", 220));
        var bAdd = U.B("Add films...", 124); var bRem = U.B("Remove", 124); var bUp = U.B("Up", 124); var bDown = U.B("Down", 124);
        var lblCount = U.Note("", 124);
        var cmbPl = U.C(124);
        cmbPl.Items.Add("CLOWNSEC"); cmbPl.Items.Add("Nintendo"); cmbPl.SelectedIndex = CiaClownsec ? 0 : 1;
        bool clown() => cmbPl.SelectedIndex != 1;
        string shown(CiaFilm f) => clown() ? f.ListTitle : f.Title;
        // the picture the CLOWNSEC Player lists a film with: the user's, its own poster, or one drawn for it
        SKBitmap listPoster(CiaFilm f)
        {
            if (f.Picture != "") { using var src = Img.Load(f.Picture); return Img.Stretch(src, 132, 188); }
            if (f.Poster != null) return Img.Stretch(f.Poster, 132, 188);
            using var ap = CiaArt.AutoPoster(f.ListTitle != "" ? f.ListTitle : f.Name, f.IsEp ? f.Name + "  " + f.Sub : f.Sub);
            return Img.Stretch(ap, 132, 188);
        }
        var txtT = U.T(330); txtT.IsEnabled = false;
        var picMenu = new Image { Stretch = Stretch.Uniform };
        var noteMenu = U.Note("", 330);
        var bPic = U.B("Image...", 64); bPic.IsEnabled = false;
        var bPicA = U.B("Auto", 64); bPicA.IsEnabled = false;
        var txtN = U.T(330); var txtL = U.T(330);
        var txtP = U.T(330); txtP.Text = txtCiaPub.Tx().Trim() != "" ? txtCiaPub.Tx().Trim() : "Moflex Studio";
        var noteN = U.Note("Filled in automatically (the first film's title; \"N films\"). Change them as you like; the long name can be blank.");
        var picI = new Image { Stretch = Stretch.Uniform };
        var bI = U.B("Image...", 64); var bIA = U.B("Auto", 64);
        var picB = new Image { Stretch = Stretch.Uniform };
        var bB = U.B("Image...", 64); var bBA = U.B("Auto", 64);
        var bOk = U.B("Add to queue", 116, 28);
        var bCancel = U.B("Cancel", 116, 28); bCancel.IsCancel = true;
        bCancel.Click += (s, e) => dlg.Close();

        // layout: the list with its buttons; the selected film's title + picture; the CIA's names; its icon and banner
        var top = U.G("*,Auto", "200");
        top.Children.Add(Table.Framed(lv).At(0, 0));
        top.Children.Add(U.V(4, bAdd, bRem, bUp, bDown, lblCount.M(0, 4), U.L("Player"), cmbPl).M(8).At(0, 1));
        var mid = U.G("72,Auto,*", "Auto,Auto,Auto,Auto,Auto,Auto");
        mid.RowSpacing = 4;
        mid.Children.Add(U.L("Title").At(0, 0)); mid.Children.Add(txtT.At(0, 1));
        mid.Children.Add(noteMenu.At(1, 1));
        mid.Children.Add(U.L("HOME name").At(2, 0)); mid.Children.Add(txtN.At(2, 1));
        mid.Children.Add(U.L("HOME long").At(3, 0)); mid.Children.Add(txtL.At(3, 1));
        mid.Children.Add(U.L("Publisher").At(4, 0)); mid.Children.Add(txtP.At(4, 1));
        var menuPic = U.V(4, U.Pic(picMenu, 202, 122), U.H(bPic, bPicA)).M(16);
        menuPic.VerticalAlignment = VerticalAlignment.Top;
        mid.Children.Add(menuPic.At(0, 2, 1, 5));
        mid.Children.Add(noteN.At(5, 1, 2));
        var bottom = U.G("72,Auto,Auto,Auto,*", "Auto");
        bottom.Children.Add(U.L("Icon").At(0, 0));
        bottom.Children.Add(U.V(4, U.Pic(picI, 96, 96), U.H(bI, bIA)).At(0, 1));
        bottom.Children.Add(U.L("Banner").M(24).At(0, 2));
        bottom.Children.Add(U.V(4, U.Pic(picB, 202, 122), U.H(bB, bBA)).M(6).At(0, 3));
        var okc = U.V(6, bOk, bCancel); okc.VerticalAlignment = VerticalAlignment.Bottom; okc.HorizontalAlignment = HorizontalAlignment.Right;
        bottom.Children.Add(okc.At(0, 4));
        foreach (var c in bottom.Children) if (c is TextBlock) c.VerticalAlignment = VerticalAlignment.Top;
        dlg.Content = U.V(10, top, mid, bottom).M(10, 10, 10, 10);

        string autoName() => films.Count > 0 ? films[0].Name : "";
        string name() => txtN.Tx().Trim() != "" ? txtN.Tx().Trim() : autoName();
        string autoLong()
        {
            if (films.Count == 0) return "";
            bool eps = films.All(f => f.IsEp);
            return films.Count + (eps ? " episodes" : " films");
        }
        // filled in automatically until the user types in them (a cleared long name stays blank = none)
        bool nMine = false, lMine = false, nlFill = false;
        string longName() => lMine ? txtL.Tx().Trim() : autoLong();
        void autoFill()
        {
            nlFill = true;
            if (!nMine) txtN.Text = autoName();
            if (!lMine) txtL.Text = autoLong();
            nlFill = false;
        }
        SKBitmap poster() => films.Select(f => f.Poster).FirstOrDefault(im => im != null);
        int selIdx() => lv.SelectedIndex;
        void preview()
        {
            SKBitmap ic = null, bn = null;
            try { ic = iconFile != "" ? CiaArt.Crop(iconFile, 48, 48) : CiaArt.AutoIcon(poster(), name()); } catch { }
            try { bn = bannerFile != "" ? CiaArt.Crop(bannerFile, 200, 120) : CiaArt.AutoBanner(poster(), name(), longName()); } catch { }
            SetPic(picI, ic); SetPic(picB, bn);
            autoFill();
            SKBitmap mi = null; var sel = selIdx() >= 0 && selIdx() < films.Count ? films[selIdx()] : null;
            noteMenu.Text = clown()
                ? "CLOWNSEC Player: the selected film's title and poster in the list (an episode: its own title). Changes go in the CIA's copy; your file isn't changed."
                : "Nintendo player: the selected film's title and picture in the CIA's menu (the picture is drawn from its poster, or Image...).";
            bPic.IsEnabled = bPicA.IsEnabled = txtT.IsEnabled = sel != null;
            if (sel != null) try
            {
                if (clown()) mi = listPoster(sel);    // (stretched to the player's 132x188, as the backend does)
                else mi = sel.Picture != "" ? CiaArt.Crop(sel.Picture, 200, 120) : CiaArt.AutoBanner(sel.Poster, sel.Name, sel.Title.StartsWith(sel.Name) ? sel.Sub : sel.Title);
            } catch { }
            SetPic(picMenu, mi);
            long total = films.Sum(f => File.Exists(f.Path) ? new FileInfo(f.Path).Length : 0);
            lblCount.Text = films.Count + " of 27 films\n" + (total / 1048576.0 / 1024).ToString("0.00", J.CI) + " GB of 4 GB";
            lblCount.Foreground = films.Count > 27 || total >= 4L * 1024 * 1024 * 1024 ? Pal.Firebrick : Pal.Gray;
        }
        bool filling = false;
        void refill()
        {
            int keep = selIdx();
            filling = true; lv.Clear();
            for (int i = 0; i < films.Count; i++) lv.Add(new Row((i + 1).ToString(), shown(films[i]), System.IO.Path.GetFileName(films[i].Path)));
            lv.SetHeader(1, clown() ? "Title in the player's list" : "Title in the menu");
            filling = false;
            if (keep >= films.Count) keep = films.Count - 1;
            if (keep >= 0) lv.SelectedIndex = keep;
            preview();
        }
        lv.SelectionChanged += (s, e) =>
        {
            if (filling) return;
            var i = selIdx();
            filling = true; txtT.Text = i >= 0 && i < films.Count ? shown(films[i]) : ""; filling = false; preview();
        };
        txtT.TextChanged += (s, e) =>
        {
            if (filling || selIdx() < 0) return;
            int i = selIdx(); if (clown()) films[i].ListTitle = txtT.Tx(); else films[i].Title = txtT.Tx();
            lv[i][1] = txtT.Tx(); preview();
        };
        bAdd.Click += async (s, e) =>
        {
            var files = await Dialogs.Open(dlg, "Moflex files (in menu order)", true, null, ("Moflex", new[] { ".moflex" }), ("All files", null));
            if (files == null) return;
            bAdd.IsEnabled = false; dlg.Cursor = new Cursor(StandardCursorType.Wait);
            foreach (var fn in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                try { films.Add(await CiaFilmFrom(fn)); refill(); }
                catch (Exception ex) { await MsgBox.Show(dlg, System.IO.Path.GetFileName(fn) + ": " + ex.Message, "Several films in one CIA"); }
            }
            bAdd.IsEnabled = true; dlg.Cursor = Cursor.Default;
            if (selIdx() < 0 && films.Count > 0) lv.SelectedIndex = 0;
        };
        bRem.Click += (s, e) => { if (selIdx() < 0) return; films.RemoveAt(selIdx()); refill(); };
        void move(int dir)
        {
            if (selIdx() < 0) return; int i = selIdx(), j = i + dir;
            if (j < 0 || j >= films.Count) return;
            (films[i], films[j]) = (films[j], films[i]); refill(); lv.SelectedIndex = j;
        }
        bUp.Click += (s, e) => move(-1); bDown.Click += (s, e) => move(1);
        txtN.TextChanged += (s, e) => { if (nlFill) return; nMine = txtN.Tx().Trim() != ""; preview(); };
        txtL.TextChanged += (s, e) => { if (nlFill) return; lMine = txtL.Tx().Trim() != autoLong(); preview(); };
        async Task<string> pick(string title) => await Dialogs.OpenOne(dlg, title, null, ("Images", Dialogs.ImageExt), ("All files", null));
        bI.Click += async (s, e) => { var f = await pick("CIA icon (square, shown at 48x48)"); if (f != null) { iconFile = f; preview(); } };
        bB.Click += async (s, e) => { var f = await pick("CIA banner (shown at 200x120)"); if (f != null) { bannerFile = f; preview(); } };
        bIA.Click += (s, e) => { iconFile = ""; preview(); }; bBA.Click += (s, e) => { bannerFile = ""; preview(); };
        bPic.Click += async (s, e) =>
        {
            if (selIdx() < 0) return;
            int i = selIdx();
            var f = await pick(clown() ? "This film's poster in the CLOWNSEC Player's list" : "This film's picture in the CIA's menu (shown at 200x120)");
            if (f != null) { films[i].Picture = f; preview(); }
        };
        bPicA.Click += (s, e) => { if (selIdx() >= 0) { films[selIdx()].Picture = ""; preview(); } };
        cmbPl.SelectionChanged += (s, e) =>
        {      // the list and the box show the chosen player's title
            refill(); var i = selIdx();
            filling = true; txtT.Text = i >= 0 && i < films.Count ? shown(films[i]) : ""; filling = false;
        };
        bOk.Click += async (s, e) =>
        {
            long total = films.Sum(f => File.Exists(f.Path) ? new FileInfo(f.Path).Length : 0);
            string err = films.Count < 2 ? "Add at least two films (one film: use the CIA tab's checkbox)."
                       : films.Count > 27 ? "A CIA holds at most 27 films."
                       : total >= 4L * 1024 * 1024 * 1024 ? "The films come to 4 GB or more: a CIA must stay under 4 GB (the 3DS SD card is FAT32). Split them into two CIAs."
                       : films.Any(f => !File.Exists(f.Path)) ? "A film's file is gone."
                       : films.Any(f => f.Picture != "" && !File.Exists(f.Picture)) ? "A film's picture is gone: pick it again or press Auto." : null;
            if (err != null) { await MsgBox.Show(dlg, err, "Several films in one CIA"); return; }
            try
            {
                string dir = System.IO.Path.Combine(dataDir, "cia_art"); Directory.CreateDirectory(dir);
                string id = Guid.NewGuid().ToString("N").Substring(0, 12);
                string icon = CiaReadable(iconFile, dir, id + "_icon_own"), banner = CiaReadable(bannerFile, dir, id + "_banner_own");
                if (icon == "") { icon = System.IO.Path.Combine(dir, id + "_icon.png"); SaveArt(CiaArt.AutoIcon(poster(), name()), icon); }
                if (banner == "") { banner = System.IO.Path.Combine(dir, id + "_banner.png"); SaveArt(CiaArt.AutoBanner(poster(), name(), longName()), banner); }
                var movies = new List<object>();
                for (int i = 0; i < films.Count; i++)
                {
                    var f = films[i]; string mb = System.IO.Path.Combine(dir, id + "_film" + i + ".png");
                    SaveArt(f.Picture != "" ? CiaArt.Crop(f.Picture, 200, 120) : CiaArt.AutoBanner(f.Poster, f.Name, f.Title.StartsWith(f.Name) ? f.Sub : f.Title), mb);
                    var mv = new Dict { { "path", f.Path }, { "title", f.Title.Trim() != "" ? f.Title.Trim() : f.Name }, { "banner", mb } };
                    if (f.Picture != "") mv["poster"] = CiaReadable(f.Picture, dir, id + "_film" + i + "_own");              // (the CLOWNSEC Player: its poster in the list)
                    else if (f.Poster == null && clown())                       // no poster: the one drawn for it
                    {
                        string pp = System.IO.Path.Combine(dir, id + "_poster" + i + ".png");
                        SaveArt(CiaArt.AutoPoster(f.ListTitle != "" ? f.ListTitle : f.Name, f.IsEp ? f.Name + "  " + f.Sub : f.Sub), pp);
                        mv["poster"] = pp;
                    }
                    if (f.ListTitle.Trim() != "" && f.ListTitle.Trim() != f.OrigListTitle) mv["list_title"] = f.ListTitle.Trim();
                    movies.Add(mv);
                }
                string key = name() + "|" + longName() + "|" + string.Join("|", films.Select(f => f.Title));
                uint h = CiaHash("multi|" + key);
                const string a = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; uint h2 = CiaHash("pc|" + key);
                var pc = new StringBuilder("M"); for (int k = 0; k < 3; k++) { pc.Append(a[(int)(h2 % 32)]); h2 /= 32; }
                var job = new Dict {
                    { "source", films[0].Path }, { "super", true }, { "metadata", null }, { "art", "keep" },
                    { "output_dir", txtOutDir.Tx().Trim() }, { "output_name", "" }, { "overwrite", false },
                    { "cia", new Dict { { "enabled", true }, { "only", true }, { "name", name() }, { "short", name() }, { "long", longName() },
                        { "publisher", txtP.Tx().Trim() }, { "icon", icon }, { "banner", banner }, { "icon_auto", iconFile == "" }, { "banner_auto", bannerFile == "" },
                        { "unique_id", (0xC0000 + h % 0x30000).ToString("X5") }, { "product_code", pc.ToString() }, { "movies", movies.ToArray() },
                        { "player", clown() ? "clownsec" : "nintendo" } } } };
                AddQueueItem(new QItem { Job = job, Probe = films[0].Probe });
                SaveQueue();
                SetStatus("Added a CIA with " + films.Count + " films to the queue.");
                dlg.Close();
            }
            catch (Exception ex) { await MsgBox.Show(dlg, ex.Message, "Several films in one CIA"); }
        };
        preview();
        await dlg.ShowDialog(this);
        foreach (var f in films) f.Poster?.Dispose();
    }
}
