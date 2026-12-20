// the window's controls: the editor (source row, 7 tabs, editor buttons), the queue column and the status bar,
// in the same arrangement and order as the WinForms build
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

partial class MainWindow
{
    // editor controls
    TextBox txtSource; TextBlock lblInfo; Button btnOpen;
    TabControl tabs;
    ComboBox cmbLayout; RadioButton rad3D, rad2D; NumericUpDown numBitrate; TextBlock lblVideoNote;
    CheckBox chkConv3d, chkKeepSbs; ComboBox cmbTpl; Button btnTplEdit, btnIw3Install; TextBlock lblIw3;
    Dict iw3Status; Dict conv3dOver = new(); bool iw3Installing, tplRefilling;
    AudioPicker audio1, audio2;           // audio2 = the editor for one extra track (2..8)
    Table lvAud; TextBlock lblAudCount;
    Table lvVer; TextBox txtVerLabel; ComboBox cmbVerLayout, cmbVerAudio;
    Table lvSubs; ComboBox cmbSubFrom; TextBox txtSubLabel; NumericUpDown numSubOffset; TextBlock lblSubCount;
    // Type (what the video IS, saved as kind=) and the shelf it sits on (category=) are separate:
    // the shelf follows the type unless it is set to something of its own
    // the Kind box: Movie, TV episode, Anime episode, Anime film, Short, Music video. The file only knows
    // the 4 kinds (KindNames); the two Anime entries are episode/movie on the Anime shelf
    static readonly string[] KindNames = { "movie", "episode", "episode", "movie", "short", "musicvideo" };
    static readonly string[] KindShelf = { "Movies", "TV Shows", "Anime", "Anime", "Shorts", "Music Videos" };
    static readonly string[] BaseShelf = { "Movies", "TV Shows", "Shorts", "Music Videos" };   // the shelves that follow the type
    int prevKind;
    bool IsEpisodeKind() => cmbKind.SelectedIndex == 1 || cmbKind.SelectedIndex == 2;
    bool IsAnimeKind() => cmbKind.SelectedIndex == 2 || cmbKind.SelectedIndex == 3;
    string KindValue() => KindNames[Math.Max(0, cmbKind.SelectedIndex)];
    // the Kind box entry for a file's kind= and category=
    static int KindIndex(string kind, string category)
    {
        bool anime = string.Equals(category, "Anime", StringComparison.OrdinalIgnoreCase);
        switch (kind)
        {
            case "movie": return anime ? 3 : 0;
            case "episode": return anime ? 2 : 1;
            case "short": return 4;
            case "musicvideo": return 5;
            default: return -1;
        }
    }
    bool fillingEditor;
    ComboBox cmbKind, cmbResults, cmbCategory, cmbFormat; TextBox txtQuery, txtTitle, txtEpTitle, txtGenres, txtYear, txtRuntime, txtDate, txtDesc;
    NumericUpDown numS, numE, numQS, numQE; // the info's season/episode; the search's (like Title and the search text)
    Image picArt; TextBlock lblArt; Button btnArtKeep;
    TextBox txtOutDir, txtOutName; TextBlock lblAutoName; CheckBox chkSuper, chkOverwrite, chkSavePoster;
    bool LastSavePoster() => J.Has(settings, "save_poster") && J.B(J.G(settings, "save_poster"));   // (off until ticked once)
    bool LastKeepSbs() => J.Has(settings, "keep_sbs") && J.B(J.G(settings, "keep_sbs"));            // the same for 2D -> 3D's SBS video
    CheckBox chkCarry, chkRememberOut;
    const int TabCia = 5, TabSettings = 6;
    // CIA tab: "" = the automatic icon / banner (drawn from the poster and title), else the chosen image
    ComboBox cmbCiaPlayer; TextBlock lblCiaPlayer;
    bool CiaClownsec => cmbCiaPlayer == null || cmbCiaPlayer.SelectedIndex != 1;
    const string CiaPlayerNoteC = "Subtitles, audio tracks, resume and the film's info all work; it opens on its film list.";
    const string CiaPlayerNoteN = "The 3DS's own player: no subtitles, extra audio tracks or info (the SUPER MOFLEX extras are left out).";
    // the HOME names are filled in with the automatic ones (and follow Info) until the user types in them; then
    // theirs stay -- a cleared long name stays blank (none). *Mine = the user's own text.
    bool ciaShortMine, ciaLongMine, ciaFilling;
    CheckBox chkCia, chkCiaOnly; TextBox txtCiaShort, txtCiaLong, txtCiaPub; Image picCiaIcon, picCiaBanner; TextBlock lblCiaId;
    string ciaIconFile = "", ciaBannerFile = "";
    TextBox txtToken, txtDefOut; NumericUpDown numDefBitrate; TextBlock lblTools; Button btnDownload; ComboBox cmbEncoder;
    Button btnUpdate; TextBlock lblVersion; string updateVer, updateMd5;
    Button btnAdd, btnClear, btnCancelEdit; TextBlock lblEditing;
    // queue + progress
    Table lvQueue; Button btnStart, btnPause, btnStop, btnEdit, btnRemove, btnUp, btnDown, btnClearDone, btnClearAll;
    TextBlock lblStage, lblDetail, lblStatus; ProgressBar pbStage, pbTools; TextBox txtLog;

    static ScrollViewer Page(Control c) => new() { Content = c, Padding = new Thickness(10, 8, 10, 8), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    static TabItem Tab(string header, Control content) => new() { Header = header, Content = content };

    void BuildUi()
    {
        var root = U.G("616,*", "*,Auto");
        root.Margin = new Thickness(8, 8, 8, 4);

        // ============================== editor column
        var ed = U.G("*", "Auto,Auto,*,Auto");
        root.Children.Add(ed.At(0, 0));

        // ---- source row
        txtSource = U.T(); txtSource.IsReadOnly = true;
        btnOpen = U.B("Open...", 66);
        var srcRow = U.G("52,*,Auto", "Auto");
        srcRow.Children.Add(U.L("Source").At(0, 0));
        srcRow.Children.Add(txtSource.At(0, 1));
        srcRow.Children.Add(btnOpen.M(4).At(0, 2));
        ed.Children.Add(srcRow.At(0, 0));
        btnOpen.Click += async (s, e) =>
        {
            var f = await Dialogs.OpenOne(this, "Video, moflex or SUPER MOFLEX", null, ("Video / moflex", VideoExt), ("All files", null));
            if (f != null) await LoadSource(f, null);
        };
        lblInfo = U.Note("Open or drop a video file, moflex or SUPER MOFLEX (drop several to queue them all).");
        lblInfo.TextWrapping = TextWrapping.NoWrap; lblInfo.TextTrimming = TextTrimming.CharacterEllipsis;
        ed.Children.Add(lblInfo.M(52, 4, 0, 4).At(1, 0));

        tabs = new TabControl { Padding = new Thickness(0), BorderBrush = Pal.Line, BorderThickness = new Thickness(1) };
        ed.Children.Add(tabs.At(2, 0));

        // ---------------------------------------------------------------- Video
        cmbLayout = U.C(250);
        rad3D = new RadioButton { Content = "3D", GroupName = "out", IsChecked = true, MinWidth = 50 };
        rad2D = new RadioButton { Content = "2D", GroupName = "out", MinWidth = 50 };
        numBitrate = U.N(110, 200, 8000, 100, 0, 1400);
        chkConv3d = new CheckBox { Content = "2D → 3D (iw3)", Width = 140 };
        cmbTpl = U.C(272);
        btnTplEdit = U.B("Settings...", 80);
        chkKeepSbs = new CheckBox { Content = "Keep the 3D side-by-side video", Width = 210 };
        lblIw3 = U.Note("", 136); lblIw3.TextWrapping = TextWrapping.NoWrap;
        btnIw3Install = U.B("Install iw3...", 90); btnIw3Install.IsVisible = false;
        lblVideoNote = U.Note(""); lblVideoNote.MinHeight = 48;
        chkConv3d.IsCheckedChanged += (s, e) => { if (chkConv3d.On()) rad3D.IsChecked = true; UpdateVideoNote(); UpdateAutoName(); };
        // a template the user picks starts clean; refilling the list (RefreshIw3) is not a pick and must
        // keep "Use for this video" changes (it used to wipe them: the job ran the plain template)
        cmbTpl.SelectionChanged += (s, e) => { if (!tplRefilling) conv3dOver.Clear(); UpdateVideoNote(); };
        btnTplEdit.Click += async (s, e) => await EditIw3Settings();
        btnIw3Install.Click += async (s, e) => await InstallIw3();

        lvVer = new Table(("#", 52), ("Name", 62), ("From", 0), ("Audio", 104));
        var bVerAdd = U.B("Add file...", 98); var bVerRm = U.B("Remove", 98);
        var bVerUp = U.B("Up", 47); var bVerDn = U.B("Down", 47);
        txtVerLabel = U.T(62); txtVerLabel.MaxLength = 7;
        cmbVerLayout = U.C(92); cmbVerAudio = U.C(134);
        foreach (var it in new[] { new Item("Auto", "auto"), new Item("2D", "2d"), new Item("Half SBS", "hsbs"), new Item("Full SBS", "fsbs"), new Item("Half OU", "hou"), new Item("Full OU", "fou") }) cmbVerLayout.Items.Add(it);
        cmbVerLayout.SelectedIndex = 0;
        var bVerUpd = U.B("Update selected", 98); bVerUpd.Padding = new Thickness(0, 3);
        var gv = U.G("*,Auto", "100,Auto,Auto");
        gv.RowSpacing = 6;
        gv.Children.Add(Table.Framed(lvVer).At(0, 0));
        gv.Children.Add(U.V(4, bVerAdd, bVerRm, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { bVerUp, bVerDn } }).M(6).At(0, 1));
        gv.Children.Add(U.H(U.L("Name"), txtVerLabel, U.L("Layout").M(4), cmbVerLayout, U.L("Default audio").M(4), cmbVerAudio).At(1, 0));
        gv.Children.Add(bVerUpd.M(6).At(1, 1));
        gv.Children.Add(U.Note("Row 1 is the MAIN version: the file's normal video, what every player shows. The others are for the CLOWNSEC player (VIDEO > Version), " +
            "which switches to each one's default audio (the viewer can still change it). Same film, same timeline.").At(2, 0, 2));
        var grpVer = new GroupBox("Other versions of the film  (CLOWNSEC player: VIDEO > Version)", gv);
        bVerAdd.Click += async (s, e) => await AddVersionFromUi();
        bVerRm.Click += (s, e) =>
        {
            var sel = lvVer.Selected; if (sel == null) return;
            if (J.B(J.G(sel.Tag, "self"))) { SetStatus("This file's own video can't be removed; move another version above it to make that one the main."); return; }
            string vsrc = J.S(J.G(sel.Tag, "source"));
            lvVer.Remove(sel); RenumberVer();
            if (vsrc != "" && !lvVer.Rows.Any(i => string.Equals(J.S(J.G(i.Tag, "source")), vsrc, StringComparison.OrdinalIgnoreCase)))
                ForgetVersionStreams(vsrc);
        };
        bVerUp.Click += (s, e) => MoveRow(lvVer, -1); bVerDn.Click += (s, e) => MoveRow(lvVer, 1);
        bVerUpd.Click += (s, e) => UpdateSelectedVersion();
        lvVer.SelectionChanged += (s, e) =>
        {
            var sel = lvVer.Selected; if (sel == null) return;
            var d = (Dict)sel.Tag;
            txtVerLabel.Text = J.S(J.G(d, "label"));
            SelectItem(cmbVerLayout, J.S(J.G(d, "source_type")) == "" ? "auto" : J.S(J.G(d, "source_type")));
            SelectItem(cmbVerAudio, J.S(J.G(d, "audio_ref")) == "" ? "t1" : J.S(J.G(d, "audio_ref")));
        };
        rad3D.IsCheckedChanged += (s, e) => { UpdateVideoNote(); UpdateAutoName(); };
        cmbLayout.SelectionChanged += (s, e) => UpdateVideoNote();
        var tVideo = U.V(6,
            U.H(U.L("Source layout", 100), cmbLayout),
            U.H(U.L("Output", 100), rad3D, rad2D),
            U.H(U.L("Bitrate", 100), numBitrate, U.L("kbps")),
            U.H(chkConv3d, cmbTpl, btnTplEdit),
            U.H(chkKeepSbs, lblIw3, btnIw3Install).M(146),
            lblVideoNote,
            grpVer);

        // ---------------------------------------------------------------- Audio
        audio1 = new AudioPicker("Track 1  (in the video stream, plays everywhere)", false);
        lvAud = new Table(("#", 28), ("Label", 50), ("From", 0), ("Offset", 60));
        var bAUp = U.B("Up", 90); var bADn = U.B("Down", 90); var bARm = U.B("Remove", 90);
        lblAudCount = U.Note("Tracks 2-8: 0 / 7", 90); lblAudCount.TextWrapping = TextWrapping.NoWrap;
        audio2 = new AudioPicker("Add or edit a track  (2-8: SUPER MOFLEX trailer, CLOWNSEC player only)", true);
        foreach (var ap in new[] { audio1, audio2 }) { ap.ProbeFile = ProbeDict; ap.Status = SetStatus; ap.Owner = () => this; }
        var bAAdd = U.B("Add track", 96, 26); var bAUpd = U.B("Update selected", 128, 26);
        var ga = U.G("*,Auto", "104");
        ga.Children.Add(Table.Framed(lvAud).At(0, 0));
        ga.Children.Add(U.V(4, bAUp, bADn, bARm, lblAudCount).M(6).At(0, 1));
        var gaBtm = U.G("Auto,Auto,*", "Auto");
        gaBtm.Children.Add(bAAdd.At(0, 0)); gaBtm.Children.Add(bAUpd.M(6).At(0, 1));
        gaBtm.Children.Add(U.Note("Every new track is loudness-normalised (EBU R128, -16 LUFS). Offset shifts an audio file (negative = starts earlier). " +
            "The label is what the player shows (JPN, COM, DUB...).").M(8).At(0, 2));
        bAAdd.VerticalAlignment = bAUpd.VerticalAlignment = VerticalAlignment.Top;
        var tAudio = U.V(6, audio1.Box, ga, audio2.Box, gaBtm);
        bAUp.Click += (s, e) => MoveRow(lvAud, -1); bADn.Click += (s, e) => MoveRow(lvAud, 1);
        bARm.Click += (s, e) => { var sel = lvAud.Selected; if (sel != null) { lvAud.Remove(sel); RenumberAud(); } };
        bAAdd.Click += (s, e) => AddAudFromUi(false);
        bAUpd.Click += (s, e) => AddAudFromUi(true);
        lvAud.SelectionChanged += async (s, e) =>
        {
            var sel = lvAud.Selected; if (sel == null) return;
            await audio2.FromJson(sel.Tag);
        };

        // ---------------------------------------------------------------- Subtitles
        lvSubs = new Table(("#", 28), ("Label", 50), ("From", 0), ("Offset", 60));
        var bUp = U.B("Up", 84); var bDn = U.B("Down", 84); var bRm = U.B("Remove", 84);
        lblSubCount = U.Note("0 / 16", 84);
        cmbSubFrom = U.C(); cmbSubFrom.HorizontalAlignment = HorizontalAlignment.Stretch;
        txtSubLabel = U.T(50).Upper(); txtSubLabel.MaxLength = 3;
        numSubOffset = U.N(112, -3600, 3600, 0.1m, 3);
        var bAddSub = U.B("Add", 76); var bUpdSub = U.B("Update selected", 128);
        var gs = U.G("*,Auto", "*,Auto,Auto,Auto");
        gs.RowSpacing = 6;
        gs.Children.Add(Table.Framed(lvSubs).At(0, 0));
        gs.Children.Add(U.V(4, bUp, bDn, bRm, lblSubCount.M(0, 6), U.Note("The first track is the default.", 84)).M(6).At(0, 1));
        var fromRow = U.G("64,*", "Auto");
        fromRow.Children.Add(U.L("Add from").At(0, 0)); fromRow.Children.Add(cmbSubFrom.At(0, 1));
        gs.Children.Add(fromRow.At(1, 0));
        gs.Children.Add(U.H(U.L("Label", 58), txtSubLabel, U.L("Offset s").M(8), numSubOffset, bAddSub.M(4), bUpdSub).At(2, 0, 2));
        gs.Children.Add(U.Note("Text subtitles only (SRT, ASS/SSA; ASS styling is kept). Image subtitles (PGS/VobSub) need OCR first. " +
            "Each track must be under 1 MiB. A label like ENG, SPA, SDH or FRC (forced) is what the player shows.").At(3, 0, 2));
        bUp.Click += (s, e) => MoveSub(-1); bDn.Click += (s, e) => MoveSub(1);
        bRm.Click += (s, e) => { var sel = lvSubs.Selected; if (sel != null) { lvSubs.Remove(sel); RenumberSubs(); } };
        bAddSub.Click += async (s, e) => await AddSubFromUi();
        bUpdSub.Click += (s, e) => UpdateSelectedSub();
        cmbSubFrom.SelectionChanged += (s, e) =>
        {
            var t = (cmbSubFrom.SelectedItem as Item)?.Tag as Dict;
            if (t != null && J.Has(t, "label")) txtSubLabel.Text = J.S(t["label"]).ToUpper();
        };
        lvSubs.SelectionChanged += (s, e) =>
        {
            var sel = lvSubs.Selected; if (sel == null) return;
            var d = (Dict)sel.Tag;
            txtSubLabel.Text = J.S(J.G(d, "label")).ToUpper();
            numSubOffset.Value = (decimal)J.F(J.G(d, "offset"));
        };

        // ---------------------------------------------------------------- Info + poster
        cmbKind = U.C(128);
        foreach (var k in new[] { "Movie", "TV episode", "Anime episode", "Anime film", "Short", "Music video" }) cmbKind.Items.Add(k);
        cmbKind.SelectedIndex = 0;
        txtQuery = U.T();
        numQS = U.N(60, 0, 99, 1, 0).Tip("Season to look up: picking the show fetches this episode's title and description.");
        numQE = U.N(66, 0, 999, 1, 0).Tip("Episode to look up: picking the show fetches this episode's title and description.");
        var bSearch = U.B("Search TMDB", 106);
        cmbResults = U.C(); cmbResults.HorizontalAlignment = HorizontalAlignment.Stretch;
        var qRow = U.G("Auto,*,Auto,Auto,Auto,Auto,Auto", "Auto");
        qRow.ColumnSpacing = 4;
        qRow.Children.Add(cmbKind.At(0, 0)); qRow.Children.Add(txtQuery.At(0, 1));
        qRow.Children.Add(U.L("S").M(4).At(0, 2)); qRow.Children.Add(numQS.At(0, 3));
        qRow.Children.Add(U.L("E").M(4).At(0, 4)); qRow.Children.Add(numQE.At(0, 5)); qRow.Children.Add(bSearch.M(4).At(0, 6));
        txtTitle = U.T();
        // the episode as saved in the file and its name: filled in by a TMDB pick, yours to change
        numS = U.N(60, 0, 99, 1, 0).Tip("Season, as saved in the file and used in its name (S01e05).");
        numE = U.N(66, 0, 999, 1, 0).Tip("Episode, as saved in the file and used in its name (S01e05).");
        txtEpTitle = U.T().Tip("Episode title, as saved in the file and used in its name.");
        txtGenres = U.T();
        txtYear = U.T(50);
        txtRuntime = U.T(48).Tip("Filled in from the length of the file. Change it only if you want a different number.");
        txtDate = U.T();
        cmbCategory = U.C(150); cmbCategory.IsEditable = true; cmbCategory.VerticalContentAlignment = VerticalAlignment.Center;
        foreach (var c in new[] { "Movies", "TV Shows", "Shorts", "Music Videos", "Anime", "Concerts", "Uncategorized" }) cmbCategory.Items.Add(c);
        cmbFormat = U.C(150);
        cmbFormat.Items.Add("converted"); cmbFormat.Items.Add("native"); cmbFormat.SelectedIndex = 0;
        txtDesc = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 118 };
        ScrollViewer.SetVerticalScrollBarVisibility(txtDesc, ScrollBarVisibility.Auto);
        var fi = U.G("64,*", "Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto");
        fi.RowSpacing = 4;
        fi.Children.Add(U.L("Title").At(0, 0)); fi.Children.Add(txtTitle.At(0, 1));
        var epRow = U.G("Auto,Auto,Auto,Auto,*", "Auto"); epRow.ColumnSpacing = 4;
        epRow.Children.Add(U.L("S").At(0, 0)); epRow.Children.Add(numS.At(0, 1)); epRow.Children.Add(U.L("E").M(4).At(0, 2)); epRow.Children.Add(numE.At(0, 3)); epRow.Children.Add(txtEpTitle.M(4).At(0, 4));
        fi.Children.Add(U.L("Episode").At(1, 0)); fi.Children.Add(epRow.At(1, 1));
        var bGenres = U.B("Genres...", 76).Tip("Tick genres from a list (TMDB's movie and TV genres, and Anime).");
        bGenres.Click += async (s, e) => await PickGenres();
        var gRow = U.G("*,Auto", "Auto"); gRow.ColumnSpacing = 4;
        gRow.Children.Add(txtGenres.At(0, 0)); gRow.Children.Add(bGenres.At(0, 1));
        fi.Children.Add(U.L("Genres").At(2, 0)); fi.Children.Add(gRow.At(2, 1));
        var yRow = U.G("Auto,Auto,Auto,Auto,Auto,*", "Auto"); yRow.ColumnSpacing = 4;
        yRow.Children.Add(txtYear.At(0, 0)); yRow.Children.Add(U.L("Minutes").M(6).At(0, 1)); yRow.Children.Add(txtRuntime.At(0, 2));
        yRow.Children.Add(U.L("Date").M(6).At(0, 3)); yRow.Children.Add(txtDate.At(0, 5));
        fi.Children.Add(U.L("Year").At(3, 0)); fi.Children.Add(yRow.At(3, 1));
        fi.Children.Add(U.L("Category").At(4, 0));
        fi.Children.Add(U.H(cmbCategory, U.L("Format").M(8), cmbFormat).At(4, 1));
        fi.Children.Add(U.L("Description").At(5, 0, 2));
        fi.Children.Add(txtDesc.At(6, 0, 2));
        fi.Children.Add(U.Note("Leave the title empty to keep the file's current info.").At(7, 0, 2));
        picArt = new Image { Stretch = Stretch.Fill };
        var bImg = U.B("Image...", 64); var bNone = U.B("None", 64);
        btnArtKeep = U.B("Keep original", 132);
        lblArt = U.Note("", 140);
        var artCol = U.V(4, U.Pic(picArt, 132, 188), U.H(bImg, bNone).M(0, 2), btnArtKeep, lblArt);
        var infoMid = U.G("*,Auto", "Auto");
        infoMid.Children.Add(fi.At(0, 0)); infoMid.Children.Add(artCol.M(12).At(0, 1));
        chkCarry = new CheckBox { IsChecked = true, IsVisible = false }.Tip("After you queue a TV episode, the next files you open or drop get the same show title, year, genres, category, format and poster.\n" +
            "Season and episode come from each file name (S01E05 / 1x05), or count up from the last one. With a TMDB pick, each episode's title and description are fetched too.");
        var tInfo = U.V(6, qRow, cmbResults, infoMid, chkCarry);
        bSearch.Click += async (s, e) => await TmdbSearch();
        txtQuery.KeyDown += async (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; await TmdbSearch(); } };
        cmbResults.SelectionChanged += async (s, e) => await TmdbPick();
        cmbKind.SelectionChanged += (s, e) =>
        {
            bool tv = IsEpisodeKind(); numS.IsEnabled = numE.IsEnabled = numQS.IsEnabled = numQE.IsEnabled = txtEpTitle.IsEnabled = tv;
            // the shelf follows the type, unless it has been pointed at a shelf of its own (Concerts...);
            // the Anime entries put it on Anime, and leaving them takes it back to the type's shelf
            bool wasAnime = prevKind == 2 || prevKind == 3;
            if (!fillingEditor && (CatText() == "" || BaseShelf.Contains(CatText()) || IsAnimeKind()
                                   || (wasAnime && CatText().Equals("Anime", StringComparison.OrdinalIgnoreCase))))
                cmbCategory.Text = KindShelf[Math.Max(0, cmbKind.SelectedIndex)];
            prevKind = Math.Max(0, cmbKind.SelectedIndex);
            UpdateAutoName();
        };
        bImg.Click += async (s, e) =>
        {
            var f = await Dialogs.OpenOne(this, "Poster image", null, ("Images", Dialogs.ImageExt), ("All files", null));
            if (f != null) SetArt("file", f);
        };
        bNone.Click += (s, e) => SetArt("none", null);
        btnArtKeep.Click += async (s, e) => await ShowOriginalArt();
        foreach (var c in new[] { txtTitle, txtEpTitle, txtYear }) c.TextChanged += (s, e) => { UpdateAutoName(); if (tabs.SelectedIndex == TabCia) UpdateCiaPreview(); else CiaAutoFill(); };
        numS.ValueChanged += (s, e) => UpdateAutoName(); numE.ValueChanged += (s, e) => UpdateAutoName();

        // ---------------------------------------------------------------- Output
        txtOutDir = U.T();
        var bOut = U.B("...", 34);
        txtOutName = U.T();
        lblAutoName = U.Note("");
        chkSuper = new CheckBox { Content = "SUPER MOFLEX: add the trailer (info, poster, language, subtitles, track 2)", IsChecked = true };
        chkOverwrite = new CheckBox { Content = "When editing a moflex in place, replace the original file" };
        chkSavePoster = new CheckBox { Content = "Also save the poster beside the moflex (a .jpg with the same name)" };
        var go = U.G("68,*,Auto", "Auto,Auto,Auto,Auto");
        go.RowSpacing = 4;
        go.Children.Add(U.L("Folder").At(0, 0)); go.Children.Add(txtOutDir.At(0, 1)); go.Children.Add(bOut.M(4).At(0, 2));
        go.Children.Add(U.Note("Empty = next to the source file.").At(1, 1, 2));
        go.Children.Add(U.L("File name").M(0, 6).At(2, 0)); go.Children.Add(txtOutName.M(0, 6).At(2, 1, 2));
        go.Children.Add(lblAutoName.At(3, 1, 2));
        var tOut = U.V(4, go,
            chkSuper.M(0, 10), U.Note("Unticked = a plain moflex with only the in-band audio track (any player).").M(20),
            chkOverwrite.M(0, 8), U.Note("Unticked = it is saved next to it as \"... (edited).moflex\" if the name would be the same.").M(20),
            chkSavePoster.M(0, 8), U.Note("The 3DS doesn't need it: a SUPER MOFLEX carries its poster. New files start with your last choice.").M(20));
        bOut.Click += async (s, e) => { var p = await PickFolder(txtOutDir.Tx()); if (p != null) txtOutDir.Text = p; };
        txtOutName.TextChanged += (s, e) => UpdateAutoName();
        chkSuper.IsCheckedChanged += (s, e) => UpdateAutoName();

        // ---------------------------------------------------------------- CIA
        chkCia = new CheckBox { Content = "Also build a CIA when the moflex is done (installs to the HOME Menu with FBI)" };
        cmbCiaPlayer = U.C(262);
        cmbCiaPlayer.Items.Add("CLOWNSEC Player (recommended)"); cmbCiaPlayer.Items.Add("Nintendo video player");
        cmbCiaPlayer.SelectedIndex = 0;
        lblCiaPlayer = U.Note(CiaPlayerNoteC); lblCiaPlayer.VerticalAlignment = VerticalAlignment.Center;
        cmbCiaPlayer.SelectionChanged += (s, e) => lblCiaPlayer.Text = CiaClownsec ? CiaPlayerNoteC : CiaPlayerNoteN;
        var plRow = U.G("78,Auto,*", "Auto");
        plRow.Children.Add(U.L("Player").M(18).At(0, 0)); plRow.Children.Add(cmbCiaPlayer.At(0, 1)); plRow.Children.Add(lblCiaPlayer.M(8).At(0, 2));
        chkCiaOnly = new CheckBox { Content = "CIA only: don't make a new moflex (for a moflex that is already finished)" };
        txtCiaShort = U.T(300); txtCiaLong = U.T(300); txtCiaPub = U.T(300); txtCiaPub.Text = "Moflex Studio";
        var bMulti = U.B("Several films in one CIA...", 172);
        var gn = U.G("112,Auto,*", "Auto,Auto,Auto,Auto");
        gn.RowSpacing = 4;
        gn.Children.Add(U.L("HOME name").At(0, 0)); gn.Children.Add(txtCiaShort.At(0, 1)); gn.Children.Add(bMulti.M(8).At(0, 2));
        bMulti.HorizontalAlignment = HorizontalAlignment.Right;
        gn.Children.Add(U.L("HOME long name").At(1, 0)); gn.Children.Add(txtCiaLong.At(1, 1));
        gn.Children.Add(U.L("Publisher").At(2, 0)); gn.Children.Add(txtCiaPub.At(2, 1));
        gn.Children.Add(U.Note("Filled in from Info + poster. Change them as you like; the long name can be blank.").At(3, 1, 2));
        picCiaIcon = new Image { Stretch = Stretch.Uniform };
        picCiaBanner = new Image { Stretch = Stretch.Uniform };
        var bIcon = U.B("Image...", 64); var bIconAuto = U.B("Auto", 64);
        var bBanner = U.B("Image...", 64); var bBannerAuto = U.B("Auto", 64);
        // icon and banner side by side at the same height, their buttons in one line underneath
        var artRow = U.G("112,Auto,Auto,*", "Auto,Auto");
        artRow.RowSpacing = 4;                 // (no column gap: the pictures line up with the name boxes)
        var lArt = U.L("Icon / banner"); lArt.VerticalAlignment = VerticalAlignment.Top; lArt.Margin = new Thickness(0, 4, 0, 0);
        artRow.Children.Add(lArt.At(0, 0));
        artRow.Children.Add(U.Pic(picCiaIcon, 98, 98).At(0, 1));
        artRow.Children.Add(U.Pic(picCiaBanner, 162, 98).M(12, 0, 0, 0).At(0, 2));
        artRow.Children.Add(U.H(bIcon, bIconAuto).At(1, 1));
        artRow.Children.Add(U.H(bBanner, bBannerAuto).M(12, 0, 0, 0).At(1, 2));
        lblCiaId = U.Note("");
        var tCia = U.V(6, chkCia, plRow, chkCiaOnly, gn, artRow,
            U.Note("Auto = made from the poster and title. Your own images are cropped to fill."), lblCiaId);
        bMulti.Click += async (s, e) => await MultiCiaDialog();
        async Task<string> pickImg(string title) => await Dialogs.OpenOne(this, title, null, ("Images", Dialogs.ImageExt), ("All files", null));
        bIcon.Click += async (s, e) => { var f = await pickImg("CIA icon (square, shown at 48x48)"); if (f != null) { ciaIconFile = f; UpdateCiaPreview(); } };
        bBanner.Click += async (s, e) => { var f = await pickImg("CIA banner (shown at 200x120)"); if (f != null) { ciaBannerFile = f; UpdateCiaPreview(); } };
        bIconAuto.Click += (s, e) => { ciaIconFile = ""; UpdateCiaPreview(); };
        bBannerAuto.Click += (s, e) => { ciaBannerFile = ""; UpdateCiaPreview(); };
        txtCiaShort.TextChanged += (s, e) => { if (ciaFilling) return; ciaShortMine = txtCiaShort.Tx().Trim() != ""; UpdateCiaPreview(); };   // (emptied: automatic again)
        // Avalonia also sends TextChanged when a box first appears: only text unlike the automatic name is the user's
        txtCiaLong.TextChanged += (s, e) => { if (ciaFilling) return; ciaLongMine = txtCiaLong.Tx().Trim() != (probe == null ? "" : CiaAutoLong()); UpdateCiaPreview(); };
        chkCiaOnly.IsCheckedChanged += (s, e) => { if (chkCiaOnly.On()) chkCia.IsChecked = true; };
        chkCia.IsCheckedChanged += (s, e) => { if (!chkCia.On()) chkCiaOnly.IsChecked = false; };
        tabs.SelectionChanged += (s, e) => { if (e.Source == tabs && tabs.SelectedIndex == TabCia) UpdateCiaPreview(); };

        // ---------------------------------------------------------------- Settings
        txtToken = U.T(400); txtToken.PasswordChar = '●';
        var chkShow = new CheckBox { Content = "Show" };
        chkShow.IsCheckedChanged += (s, e) => txtToken.PasswordChar = chkShow.On() ? '\0' : '●';
        numDefBitrate = U.N(110, 200, 8000, 100, 0, 1400);
        cmbEncoder = U.C(236);
        cmbEncoder.Items.Add(new Item("Mobiclip (Nintendo's, best quality)", "mobiclip"));
        cmbEncoder.Items.Add(new Item("Open encoder (any system, open source)", "open"));
        cmbEncoder.SelectedIndex = 0;
        cmbEncoder.SelectionChanged += async (s, e) =>
        {
            if (loadingSettings) return;
            settings["encoder"] = EncoderChoice(); try { SaveSettings(); } catch { }
            UpdateVideoNote();
            if (EncoderChoice() == "open") await CheckTools(true);    // fetches it if it isn't here yet
        };
        txtDefOut = U.T();
        var bDefOut = U.B("...", 34);
        bDefOut.Click += async (s, e) => { var p = await PickFolder(txtDefOut.Tx()); if (p != null) txtDefOut.Text = p; };
        chkRememberOut = new CheckBox { Content = "Remember the last output folder (unticked: always start at the folder above)", IsChecked = true };
        var bSave = U.B("Save settings", 120, 27);
        bSave.Click += (s, e) => { SaveSettings(); SetStatus("Settings saved."); };
        var gset = U.G("100,*,Auto", "Auto,Auto,Auto,Auto,Auto,Auto");
        gset.RowSpacing = 4;
        gset.Children.Add(U.L("TMDB token").At(0, 0)); gset.Children.Add(U.H(txtToken, chkShow).At(0, 1, 2));
        gset.Children.Add(U.Note("The API Read Access Token from themoviedb.org (Settings > API). Optional: without one, searches go through clownsec.com.").At(1, 1, 2));
        gset.Children.Add(U.L("Bitrate").At(2, 0));
        gset.Children.Add(U.H(numDefBitrate, U.L("kbps default"), U.L("Encoder").M(12), cmbEncoder).At(2, 1, 2));
        gset.Children.Add(U.L("Output folder").At(3, 0)); gset.Children.Add(txtDefOut.At(3, 1)); gset.Children.Add(bDefOut.M(4).At(3, 2));
        gset.Children.Add(chkRememberOut.At(4, 1, 2));
        gset.Children.Add(bSave.At(5, 1));
        lblTools = new TextBlock { FontFamily = Pal.Mono, FontSize = 11, MinHeight = 96, TextWrapping = TextWrapping.Wrap };
        // 2D -> 3D: which iw3, its models
        var bIw3Inst = U.B("Install iw3...", 110, 27);
        var bIw3Mine = U.B("Use my iw3...", 110, 27);
        var bIw3Models = U.B("Models...", 90, 27);
        var nIw3 = U.Note("2D → 3D (optional): install iw3 into Studio's folder, or use one you have");
        bIw3Inst.Click += async (s, e) => await InstallIw3();
        bIw3Mine.Click += async (s, e) => await UseMyIw3();
        bIw3Models.Click += async (s, e) =>
        {
            if (!J.B(J.G(iw3Status, "installed"))) { SetStatus("Install iw3 first (or use yours)."); return; }
            await ManageModels(this); await RefreshIw3(null);
        };
        btnDownload = U.B("Download missing tools", 180, 27);
        var bAppDir = U.B("Open app folder", 130, 27);
        btnUpdate = U.B("Check for updates", 130, 27);
        lblVersion = U.Note("Version " + AppVersion); lblVersion.VerticalAlignment = VerticalAlignment.Center;
        btnUpdate.Click += async (s, e) => await CheckUpdate(true);
        btnDownload.Click += async (s, e) => { downloadAll = true; try { await CheckTools(true); } finally { downloadAll = false; } };
        bAppDir.Click += (s, e) => Paths.Reveal(dataDir, false);
        var iwRow = U.G("Auto,Auto,Auto,*", "Auto"); iwRow.ColumnSpacing = 6;
        iwRow.Children.Add(bIw3Inst.At(0, 0)); iwRow.Children.Add(bIw3Mine.At(0, 1)); iwRow.Children.Add(bIw3Models.At(0, 2)); iwRow.Children.Add(nIw3.At(0, 3));
        var grp = new GroupBox("Tools", U.V(8, lblTools, iwRow, U.H(btnDownload, bAppDir, btnUpdate, lblVersion)));
        var tSet = U.V(6, gset, grp);

        tabs.Items.Add(Tab("Video", Page(tVideo)));
        tabs.Items.Add(Tab("Audio", Page(tAudio)));
        tabs.Items.Add(Tab("Subtitles", new Border { Padding = new Thickness(10, 8), Child = gs }));
        tabs.Items.Add(Tab("Info + poster", Page(tInfo)));
        tabs.Items.Add(Tab("Output", Page(tOut)));
        tabs.Items.Add(Tab("CIA", Page(tCia)));
        tabs.Items.Add(Tab("Settings", Page(tSet)));
        tabs.SelectedIndex = 0;

        // ---- editor buttons
        btnAdd = U.B("Add to queue", 140, 30); btnAdd.FontWeight = FontWeight.Bold;
        btnClear = U.B("Clear", 80, 30);
        btnCancelEdit = U.B("Cancel edit", 96, 30); btnCancelEdit.IsVisible = false;
        lblEditing = U.Note(""); lblEditing.TextWrapping = TextWrapping.NoWrap; lblEditing.TextTrimming = TextTrimming.CharacterEllipsis;
        ed.Children.Add(U.H(btnAdd, btnClear, btnCancelEdit, lblEditing.M(4)).M(0, 6, 0, 0).At(3, 0));
        btnAdd.Click += (s, e) => AddToQueue();
        btnClear.Click += (s, e) => ClearEditor();
        btnCancelEdit.Click += (s, e) => ClearEditor();

        // ============================== queue column (takes the window's extra width; extra height goes to the list and the log)
        var qc = U.G("*", "2*,Auto,Auto,Auto,Auto,Auto,*");
        qc.Margin = new Thickness(12, 0, 0, 0);
        qc.RowSpacing = 4;
        root.Children.Add(qc.At(0, 1));
        lvQueue = new Table(("Queue", 0), ("Status", 128));
        lvQueue.List.SelectionMode = SelectionMode.Multiple;
        ToolTip.SetTip(lvQueue.List, "Shift-click or Ctrl-click (Cmd-click on a Mac) to pick several items, then Remove or the Delete key.");
        qc.Children.Add(Table.Framed(lvQueue).At(0, 0));
        btnEdit = U.B("Edit"); btnRemove = U.B("Remove"); btnUp = U.B("Up"); btnDown = U.B("Down"); btnClearDone = U.B("Clear done"); btnClearAll = U.B("Clear all");
        qc.Children.Add(SpreadRow(new[] { btnEdit, btnRemove, btnUp, btnDown, btnClearDone, btnClearAll }, new[] { 62, 66, 48, 52, 86, 76 }).At(1, 0));
        btnStart = U.B("Start queue", 0, 32); btnStart.FontWeight = FontWeight.Bold;
        btnPause = U.B("Pause", 0, 32); btnPause.IsEnabled = false;
        btnStop = U.B("Stop", 0, 32); btnStop.IsEnabled = false;
        qc.Children.Add(SpreadRow(new[] { btnStart, btnPause, btnStop }, new[] { 132, 102, 102 }).M(0, 2).At(2, 0));
        lblStage = new TextBlock { FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis, Text = "Idle", Margin = new Thickness(0, 4, 0, 0) };
        qc.Children.Add(lblStage.At(3, 0));
        pbStage = new ProgressBar { Height = 18, Minimum = 0, Maximum = 100 };
        qc.Children.Add(pbStage.At(4, 0));
        lblDetail = U.Note(""); lblDetail.TextWrapping = TextWrapping.NoWrap; lblDetail.TextTrimming = TextTrimming.CharacterEllipsis;
        qc.Children.Add(lblDetail.At(5, 0));
        txtLog = new TextBox { AcceptsReturn = true, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = Pal.Mono, FontSize = 10.5, MinHeight = 90 };
        ScrollViewer.SetVerticalScrollBarVisibility(txtLog, ScrollBarVisibility.Auto);
        qc.Children.Add(txtLog.At(6, 0));
        btnEdit.Click += async (s, e) => await EditSelected();
        lvQueue.List.DoubleTapped += async (s, e) =>
        {
            var q = SelectedQ(); if (q == null) return;
            if (q.Status.StartsWith("Done") && File.Exists(q.Output)) Paths.Reveal(q.Output, true);
            else await EditSelected();
        };
        btnRemove.Click += (s, e) => RemoveSelected();
        lvQueue.List.KeyDown += (s, e) => { if (e.Key == Key.Delete || (e.Key == Key.Back && Paths.IsMac)) RemoveSelected(); };
        btnUp.Click += (s, e) => MoveQ(-1); btnDown.Click += (s, e) => MoveQ(1);
        btnClearDone.Click += (s, e) =>
        {
            foreach (var q in queue.Where(x => x.Status.StartsWith("Done")).ToList()) { queue.Remove(q); lvQueue.Remove(q.Lvi); }
            SaveQueue();
        };
        ToolTip.SetTip(btnClearDone, "Remove the finished items from the list (the converted files stay).");
        ToolTip.SetTip(btnClearAll, "Remove every item from the list, after asking (the converted files stay).");
        btnClearAll.Click += async (s, e) => await ClearAllQ();
        btnStart.Click += async (s, e) => { if (await QueueEditorFirst()) await StartQueueAsking(); };
        btnStop.Click += (s, e) => StopQueue();
        btnPause.Click += (s, e) => TogglePause();

        // ---- status bar
        lblStatus = U.Note(""); lblStatus.TextWrapping = TextWrapping.NoWrap; lblStatus.TextTrimming = TextTrimming.CharacterEllipsis;
        lblStatus.VerticalAlignment = VerticalAlignment.Center;
        pbTools = new ProgressBar { Width = 180, Height = 16, IsVisible = false, Minimum = 0, Maximum = 100, VerticalAlignment = VerticalAlignment.Center };
        var sb = U.G("*,Auto", "22");
        sb.Margin = new Thickness(0, 4, 0, 0);
        sb.Children.Add(lblStatus.At(0, 0)); sb.Children.Add(pbTools.M(8).At(0, 1));
        root.Children.Add(sb.At(1, 0, 2));

        Content = root;
    }

    // one row of buttons spread across the column, each keeping its share of the designed width
    static Grid SpreadRow(Button[] bs, int[] ws)
    {
        var g = new Grid { ColumnSpacing = 4 };
        for (int i = 0; i < bs.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ws[i], GridUnitType.Star)));
            bs[i].HorizontalAlignment = HorizontalAlignment.Stretch;
            bs[i].Padding = new Thickness(2, 3);
            g.Children.Add(bs[i].At(0, i));
        }
        return g;
    }

    string CatText() => (cmbCategory.Text ?? "").Trim();
}
