// one audio track picker (track 1, or the editor for one extra track 2..8)
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Layout;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

class AudioPicker
{
    public GroupBox Box;
    readonly ComboBox cmbMode, cmbStream;
    readonly TextBox txtFile, txtLang;
    readonly Button btnFile;
    readonly NumericUpDown numOffset;
    readonly TextBlock lblLang;
    readonly bool second;
    Dict otherProbe;
    public Func<string, Task<Dict>> ProbeFile;
    public Action<string> Status;
    public Func<Window> Owner;
    public Dict SourceProbe;

    public AudioPicker(string title, bool isSecond)
    {
        second = isSecond;
        cmbMode = U.C(330);
        lblLang = U.L(second ? "Label" : "Language", 60);
        txtLang = U.T(50).Upper(); txtLang.MaxLength = 3;
        txtFile = U.T(420); txtFile.IsReadOnly = true;
        btnFile = U.B("...", 30);
        cmbStream = U.C(330);
        numOffset = U.N(112, -3600, 3600, 0.1m, 3);
        var g = U.G("64,Auto,Auto", "Auto,Auto,Auto");
        g.RowSpacing = 4;
        g.Children.Add(U.L("Source").At(0, 0));
        g.Children.Add(U.H(cmbMode, lblLang.M(6), txtLang).At(0, 1));
        g.Children.Add(U.L("File").At(1, 0));
        g.Children.Add(U.H(txtFile, btnFile).At(1, 1));
        g.Children.Add(U.L("Stream").At(2, 0));
        g.Children.Add(U.H(cmbStream, U.L("Offset s", 60).M(6), numOffset).At(2, 1));
        Box = new GroupBox(title, g);
        cmbMode.SelectionChanged += (s, e) => ModeChanged();
        cmbStream.SelectionChanged += (s, e) => StreamChanged();
        btnFile.Click += async (s, e) => await PickFile(null);
    }

    string Mode => cmbMode.SelectedItem is Item it ? (string)it.Tag : "";

    // audio streams of other files offered as choices (a version's own tracks): "vs:<k>" -> (file, stream)
    readonly List<KeyValuePair<string, object>> fileStreams = new();

    public void AddFileStreams(string path, string what, Dict pr)
    {
        foreach (var a in J.A(J.G(pr, "audio")))
        {
            fileStreams.Add(new KeyValuePair<string, object>(path, a));
            var it = new Item(what + "  " + StreamText(a), "vs:" + (fileStreams.Count - 1));
            int other = -1;                                  // before "Other file...", which stays last
            for (int i = 0; i < cmbMode.Items.Count; i++) if ((string)((Item)cmbMode.Items[i]).Tag == "file") other = i;
            if (other >= 0) cmbMode.Items.Insert(other, it); else cmbMode.Items.Add(it);
        }
    }

    public void RemoveFileStreams(string path)
    {
        for (int i = cmbMode.Items.Count - 1; i >= 0; i--)
        {
            string tg = (string)((Item)cmbMode.Items[i]).Tag;
            if (tg.StartsWith("vs:") && string.Equals(fileStreams[int.Parse(tg.Substring(3))].Key, path, StringComparison.OrdinalIgnoreCase))
                cmbMode.Items.RemoveAt(i);
        }
        if (cmbMode.SelectedIndex < 0 && cmbMode.Items.Count > 0) cmbMode.SelectedIndex = 0;
    }

    static string StreamText(object a)
    {
        string t = J.S(J.G(a, "title"));
        return string.Format("#{0}  {1}  {2} {3}ch{4}{5}", J.I(J.G(a, "index")), J.S(J.G(a, "lang")).ToUpper(),
            J.S(J.G(a, "codec")), J.I(J.G(a, "channels")), t.Length > 0 ? "  " + t : "", J.B(J.G(a, "default")) ? "  (default)" : "");
    }

    public void Setup(Dict probe)
    {
        SourceProbe = probe; otherProbe = null; fileStreams.Clear();
        cmbMode.Items.Clear(); txtFile.Text = ""; cmbStream.Items.Clear(); numOffset.Value = 0; txtLang.Text = "";
        string kind = J.S(J.G(probe, "kind"));
        if (probe == null) { ModeChanged(); return; }
        if (!second)
        {
            if (kind != "video") { cmbMode.Items.Add(new Item("Keep as it is", "keep")); cmbMode.Items.Add(new Item("Keep, but fix the loudness (normalize)", "normalize")); }
            else foreach (var a in J.A(J.G(probe, "audio"))) cmbMode.Items.Add(new Item("Source " + StreamText(a), "src:" + J.I(J.G(a, "index"))));
            cmbMode.Items.Add(new Item("Other file...", "file"));
            if (kind == "video") cmbMode.Items.Add(new Item("Silent (no audio)", "silent"));
        }
        else
        {
            foreach (var a in J.A(J.G(J.G(probe, "moflex"), "audios")))
                cmbMode.Items.Add(new Item(KeepText(a), "keep:" + J.I(J.G(a, "existing"))));
            if (kind == "video") foreach (var a in J.A(J.G(probe, "audio"))) cmbMode.Items.Add(new Item("Source " + StreamText(a), "src:" + J.I(J.G(a, "index"))));
            cmbMode.Items.Add(new Item("Other file...", "file"));
        }
        cmbMode.SelectedIndex = cmbMode.Items.Count > 0 ? 0 : -1;
        ModeChanged();
    }

    public static string KeepText(object a)
    {
        int sec = (int)J.F(J.G(a, "seconds"));
        return string.Format("Current track {0}: {1}  ({2} Hz, {3}:{4:00}:{5:00})", J.I(J.G(a, "existing")) + 2, J.S(J.G(a, "lang")),
            J.I(J.G(a, "rate")), sec / 3600, sec / 60 % 60, sec % 60);
    }

    /* what a list row shows for the track this editor describes */
    public string Describe()
    {
        string m = Mode;
        if (m == "file")
        {
            var it = cmbStream.SelectedItem as Item;
            return Path.GetFileName(txtFile.Tx()) + (it != null ? "  " + it.Text : "");
        }
        return cmbMode.SelectedItem is Item mi ? mi.Text : "";
    }

    void SelectMode(string tag)
    {
        for (int i = 0; i < cmbMode.Items.Count; i++)
            if ((string)((Item)cmbMode.Items[i]).Tag == tag) { cmbMode.SelectedIndex = i; return; }
    }

    static object FindStream(Dict probe, int idx) => J.A(J.G(probe, "audio")).FirstOrDefault(a => J.I(J.G(a, "index")) == idx);

    static string Lang3(string l) { l = (l ?? "").Trim(); return Regex.IsMatch(l, "^[A-Za-z][A-Za-z0-9]{1,2}$") ? l.ToUpper() : "UND"; }

    void ModeChanged()
    {
        string m = Mode;
        bool file = m == "file";
        txtFile.IsEnabled = btnFile.IsEnabled = cmbStream.IsEnabled = file;
        numOffset.IsEnabled = file || m.StartsWith("src:") || m.StartsWith("vs:");
        txtLang.IsEnabled = m != "none" && m != "silent" && m != "normalize" && !(m == "keep" && !second) && m != "";
        if (m.StartsWith("src:"))
        {
            var a = FindStream(SourceProbe, int.Parse(m.Substring(4)));
            txtLang.Text = Lang3(J.S(J.G(a, "lang")));
        }
        else if (m.StartsWith("vs:"))
            txtLang.Text = Lang3(J.S(J.G(fileStreams[int.Parse(m.Substring(3))].Value, "lang")));
        else if (m.StartsWith("keep:"))
        {
            int k = int.Parse(m.Substring(5));
            var a = J.A(J.G(J.G(SourceProbe, "moflex"), "audios")).FirstOrDefault(x => J.I(J.G(x, "existing")) == k);
            txtLang.Text = J.S(J.G(a, "lang"));
        }
        else if (m == "keep" || m == "normalize")
            txtLang.Text = J.S(J.G(J.G(SourceProbe, "moflex"), "lang_main"));
        else if (m == "none" || m == "silent") txtLang.Text = "";
        if (file) StreamChanged();
    }

    void StreamChanged()
    {
        if (cmbStream.SelectedItem is Item it) txtLang.Text = Lang3(J.S(J.G(it.Tag, "lang")));
    }

    public async Task PickFile(string path)
    {
        if (path == null)
        {
            path = await Dialogs.OpenOne(Owner(), "Audio source (any video or audio file)", null,
                ("Media files", new[] { ".mkv", ".mp4", ".m4v", ".avi", ".mov", ".ts", ".m2ts", ".webm", ".wmv", ".mpg", ".mpeg", ".moflex", ".mka", ".m4a", ".aac", ".ac3", ".eac3", ".dts", ".flac", ".wav", ".mp3", ".ogg", ".opus" }),
                ("All files", null));
            if (path == null) return;
        }
        txtFile.Text = path; cmbStream.Items.Clear();
        Status?.Invoke("Reading " + Path.GetFileName(path) + "...");
        try
        {
            otherProbe = await ProbeFile(path);
            foreach (var a in J.A(J.G(otherProbe, "audio"))) cmbStream.Items.Add(new Item(StreamText(a), a));
            if (cmbStream.Items.Count > 0) cmbStream.SelectedIndex = 0;
            Status?.Invoke(cmbStream.Items.Count == 0 ? "No audio streams in " + Path.GetFileName(path) : "");
        }
        catch (Exception ex) { Status?.Invoke("Could not read " + Path.GetFileName(path) + ": " + ex.Message); }
    }

    public string Validate()
    {
        string m = Mode;
        if (m == "file" && (txtFile.Tx() == "" || cmbStream.SelectedItem == null)) return Box.Text + ": choose a file with an audio stream";
        if (txtLang.IsEnabled && txtLang.Tx() != "" && !Regex.IsMatch(txtLang.Tx(), "^[A-Za-z][A-Za-z0-9]{1,2}$"))
            return Box.Text + ": " + lblLang.Text.ToLower() + " must be 2-3 letters";
        return null;
    }

    public object ToJson()
    {
        string m = Mode; var d = new Dict();
        string lang = txtLang.Tx().Trim().ToLower();
        if (m == "none" || m == "") return null;
        if (m == "silent") return d;
        if (m == "keep") { d["keep"] = true; return d; }
        if (m.StartsWith("keep:")) { d["keep"] = int.Parse(m.Substring(5)); if (lang != "") d["label"] = lang; return d; }
        if (m == "normalize") { d["normalize"] = true; return d; }
        if (m.StartsWith("src:")) { d["file"] = null; d["stream"] = int.Parse(m.Substring(4)); }
        else if (m.StartsWith("vs:"))
        {
            var fs = fileStreams[int.Parse(m.Substring(3))];
            d["file"] = fs.Key; d["stream"] = J.I(J.G(fs.Value, "index"));
        }
        else { d["file"] = txtFile.Tx(); d["stream"] = J.I(J.G(((Item)cmbStream.SelectedItem).Tag, "index")); }
        d["offset"] = (double)numOffset.V();
        if (lang == "") lang = second ? "alt" : "eng";
        d["lang"] = lang;
        if (second) d["label"] = lang;
        return d;
    }

    public async Task FromJson(object o)
    {
        if (o == null) { if (second) { if (cmbMode.Items.Count > 0) cmbMode.SelectedIndex = 0; } else SelectMode("silent"); return; }
        if (second && J.Has(o, "keep"))
        {
            object kv = J.G(o, "keep");
            SelectMode("keep:" + (kv is bool ? 0 : J.I(kv)));
            if (J.Has(o, "label")) txtLang.Text = J.S(J.G(o, "label")).ToUpper();
            return;
        }
        if (J.B(J.G(o, "keep"))) { SelectMode("keep"); return; }
        if (J.B(J.G(o, "normalize"))) { SelectMode("normalize"); return; }
        if (!J.Has(o, "stream")) { SelectMode("silent"); return; }
        string f = J.S(J.G(o, "file"));
        int vsk = fileStreams.FindIndex(fs => string.Equals(fs.Key, f, StringComparison.OrdinalIgnoreCase) && J.I(J.G(fs.Value, "index")) == J.I(J.G(o, "stream")));
        if (f == "") SelectMode("src:" + J.I(J.G(o, "stream")));
        else if (vsk >= 0) SelectMode("vs:" + vsk);
        else
        {
            SelectMode("file"); await PickFile(f);
            for (int i = 0; i < cmbStream.Items.Count; i++)
                if (J.I(J.G(((Item)cmbStream.Items[i]).Tag, "index")) == J.I(J.G(o, "stream"))) cmbStream.SelectedIndex = i;
        }
        numOffset.Value = Math.Max(numOffset.Minimum, Math.Min(numOffset.Maximum, (decimal)J.F(J.G(o, "offset"))));
        string l = J.S(J.G(o, second ? "label" : "lang"));
        if (l != "") txtLang.Text = l.ToUpper();
    }

    public void Select(string tag, string lang) { SelectMode(tag); if (lang != null) txtLang.Text = lang; }
}
