// small UI pieces the WinForms build had and Avalonia doesn't: a ListView with columns, a GroupBox,
// MessageBox, file / folder dialogs, a one-line prompt, and builders for the code-only layout
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace MoflexStudio;

static class Pal
{
    public static readonly IBrush Gray = new SolidColorBrush(Color.FromRgb(109, 109, 109));
    public static readonly IBrush Text = new SolidColorBrush(Color.FromRgb(0, 0, 0));
    public static readonly IBrush Firebrick = new SolidColorBrush(Color.FromRgb(178, 34, 34));
    public static readonly IBrush SeaGreen = new SolidColorBrush(Color.FromRgb(46, 139, 87));
    public static readonly IBrush DarkOrange = new SolidColorBrush(Color.FromRgb(255, 140, 0));
    public static readonly IBrush PicBack = new SolidColorBrush(Color.FromRgb(40, 40, 40));
    public static readonly IBrush Line = new SolidColorBrush(Color.FromRgb(190, 190, 190));
    public static readonly IBrush HeaderBack = new SolidColorBrush(Color.FromRgb(240, 240, 240));
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, Liberation Mono, monospace");
}

// one row of a Table
class Row
{
    public object Tag;
    internal ListBoxItem LbItem;
    internal TextBlock[] Tb;
    public Row(params string[] cells)
    {
        Tb = cells.Select(c => new TextBlock { Text = c ?? "", TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0) }).ToArray();
    }
    public string this[int i]
    {
        get => i < Tb.Length ? Tb[i].Text : "";
        set { if (i < Tb.Length) Tb[i].Text = value ?? ""; }
    }
    public string Text { get => this[0]; set => this[0] = value; }
    public IBrush Fore { set { foreach (var t in Tb) t.Foreground = value; } }
    public bool Bold { set { foreach (var t in Tb) t.FontWeight = value ? FontWeight.Bold : FontWeight.Normal; } }
    public string Tip { set { if (LbItem != null) ToolTip.SetTip(LbItem, string.IsNullOrEmpty(value) ? null : value); tip = value; } }
    internal string tip;
}

// a ListView in Details mode: a header and rows of fixed-width columns (the last one takes the rest)
class Table : DockPanel
{
    public readonly ListBox List;
    readonly Grid header;
    readonly double[] widths;
    readonly TextBlock[] heads;

    public Table(params (string title, double width)[] cols)
    {
        widths = cols.Select(c => c.width).ToArray();
        header = MakeGrid();
        heads = new TextBlock[cols.Length];
        for (int i = 0; i < cols.Length; i++)
        {
            heads[i] = new TextBlock { Text = cols[i].title, Margin = new Thickness(4, 2), TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeight.Normal };
            Grid.SetColumn(heads[i], i); header.Children.Add(heads[i]);
        }
        var hb = new Border { Child = header, Background = Pal.HeaderBack, BorderBrush = Pal.Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2, 1) };
        SetDock(hb, Dock.Top);
        List = new ListBox { Background = Brushes.White, Padding = new Thickness(0) };
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        Children.Add(hb); Children.Add(List);
        LastChildFill = true;
    }

    public static Border Framed(Control c) => new() { Child = c, BorderBrush = Pal.Line, BorderThickness = new Thickness(1) };

    Grid MakeGrid()
    {
        var g = new Grid();
        for (int i = 0; i < widths.Length; i++)
        {
            bool star = widths[i] <= 0 || (i == widths.Length - 1 && !widths.Any(x => x <= 0));
            g.ColumnDefinitions.Add(new ColumnDefinition(star ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[i])));
        }
        return g;
    }

    public void SetHeader(int i, string t) => heads[i].Text = t;

    public void SetWidth(int i, double w)
    {
        widths[i] = w;
        var gl = w <= 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w);
        header.ColumnDefinitions[i].Width = gl;
        foreach (var r in Rows) ((Grid)r.LbItem.Content).ColumnDefinitions[i].Width = gl;
    }

    ListBoxItem Make(Row r)
    {
        var g = MakeGrid();
        for (int i = 0; i < r.Tb.Length && i < widths.Length; i++) { Grid.SetColumn(r.Tb[i], i); g.Children.Add(r.Tb[i]); }
        r.LbItem = new ListBoxItem { Content = g, Tag = r, Padding = new Thickness(2, 2), MinHeight = 0 };
        if (!string.IsNullOrEmpty(r.tip)) ToolTip.SetTip(r.LbItem, r.tip);
        return r.LbItem;
    }

    public IEnumerable<Row> Rows => List.Items.Cast<ListBoxItem>().Select(i => (Row)i.Tag).ToList();
    public int Count => List.ItemCount;
    public Row this[int i] => (Row)((ListBoxItem)List.Items[i]).Tag;
    public void Add(Row r) { List.Items.Add(r.LbItem ?? Make(r)); }
    public void Insert(int i, Row r) { List.Items.Insert(i, r.LbItem ?? Make(r)); }
    public void RemoveAt(int i) { List.Items.RemoveAt(i); }
    public void Remove(Row r) { if (r?.LbItem != null) List.Items.Remove(r.LbItem); }
    public void Clear() { List.Items.Clear(); }
    public int IndexOf(Row r) => r?.LbItem == null ? -1 : List.Items.IndexOf(r.LbItem);
    public int SelectedIndex { get => List.SelectedIndex; set => List.SelectedIndex = value; }
    public Row Selected => (List.SelectedItem as ListBoxItem)?.Tag as Row;
    public List<Row> SelectedRows => List.SelectedItems == null ? new List<Row>() : List.SelectedItems.Cast<ListBoxItem>().Select(i => (Row)i.Tag).ToList();
    public void Select(Row r) { if (r?.LbItem != null) List.SelectedItem = r.LbItem; }
    public event EventHandler<SelectionChangedEventArgs> SelectionChanged { add => List.SelectionChanged += value; remove => List.SelectionChanged -= value; }
}

// a GroupBox: a thin frame with its title on the top line
class GroupBox : Border
{
    public string Text { get; }
    public GroupBox(string title, Control content)
    {
        Text = title;
        BorderBrush = Pal.Line; BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(3); Padding = new Thickness(8, 4, 8, 8);
        var dp = new DockPanel();
        var h = new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 6), FontWeight = FontWeight.SemiBold };
        DockPanel.SetDock(h, Dock.Top);
        dp.Children.Add(h); dp.Children.Add(content);
        Child = dp;
    }
}

static class U
{
    public static TextBlock L(string text, double w = 0)
    {
        var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        if (w > 0) t.Width = w;
        return t;
    }
    public static TextBlock Note(string text, double w = 0)
    {
        var t = new TextBlock { Text = text, Foreground = Pal.Gray, TextWrapping = TextWrapping.Wrap };
        if (w > 0) t.Width = w;
        return t;
    }
    public static StackPanel H(params Control[] cs)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var c in cs) { if (c.VerticalAlignment == VerticalAlignment.Stretch) c.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(c); }
        return s;
    }
    public static StackPanel V(double spacing, params Control[] cs)
    {
        var s = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
        foreach (var c in cs) s.Children.Add(c);
        return s;
    }
    public static Button B(string text, double w = 0, double h = 0)
    {
        var b = new Button { Content = text, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(4, 3) };
        if (w > 0) b.Width = w;
        if (h > 0) b.Height = h;
        return b;
    }
    public static string Text(this Button b) => b.Content as string ?? "";
    public static void SetText(this Button b, string t) => b.Content = t;
    public static TextBox T(double w = 0)
    {
        var t = new TextBox { VerticalContentAlignment = VerticalAlignment.Center };
        if (w > 0) t.Width = w;
        return t;
    }
    // CharacterCasing.Upper
    public static TextBox Upper(this TextBox t)
    {
        t.TextChanged += (s, e) =>
        {
            string v = t.Text ?? "", up = v.ToUpperInvariant();
            if (v != up) { int c = t.CaretIndex; t.Text = up; t.CaretIndex = Math.Min(c, up.Length); }
        };
        return t;
    }
    public static string Tx(this TextBox t) => t.Text ?? "";
    public static ComboBox C(double w = 0)
    {
        var c = new ComboBox { VerticalAlignment = VerticalAlignment.Center };
        if (w > 0) c.Width = w;
        return c;
    }
    public static NumericUpDown N(double w, decimal min, decimal max, decimal inc, int dec, decimal val = 0)
    {
        var n = new NumericUpDown { Width = w, Minimum = min, Maximum = max, Increment = inc, Value = Math.Max(min, Math.Min(max, val)),
            FormatString = dec == 0 ? "0" : "0." + new string('0', dec), ClipValueToMinMax = true, AllowSpin = true, VerticalAlignment = VerticalAlignment.Center,
            ParsingNumberStyle = System.Globalization.NumberStyles.Number };
        // Fluent's spinner buttons are as wide as a 4-digit number: small ones, like WinForms'
        n.Loaded += (s, e) =>
        {
            foreach (var rb in n.GetVisualDescendants().OfType<RepeatButton>()) { rb.MinWidth = 0; rb.Width = 18; rb.Padding = new Thickness(0); }
        };
        return n;
    }
    public static decimal V(this NumericUpDown n) => n.Value ?? 0;
    public static bool On(this ToggleButton c) => c.IsChecked == true;
    public static Border Pic(Image img, double w, double h)
        => new() { Width = w, Height = h, Background = Pal.PicBack, BorderBrush = Pal.Line, BorderThickness = new Thickness(1), Child = img, HorizontalAlignment = HorizontalAlignment.Left };
    public static T At<T>(this T c, int row, int col, int colSpan = 1, int rowSpan = 1) where T : Control
    {
        Grid.SetRow(c, row); Grid.SetColumn(c, col); if (colSpan > 1) Grid.SetColumnSpan(c, colSpan); if (rowSpan > 1) Grid.SetRowSpan(c, rowSpan);
        return c;
    }
    public static Grid G(string cols, string rows)
    {
        return new Grid { ColumnDefinitions = new ColumnDefinitions(cols), RowDefinitions = new RowDefinitions(rows) };
    }
    public static T Tip<T>(this T c, string tip) where T : Control { ToolTip.SetTip(c, tip); return c; }
    public static T M<T>(this T c, double l, double t = 0, double r = 0, double b = 0) where T : Control { c.Margin = new Thickness(l, t, r, b); return c; }
}

// MessageBox.Show: a small modal window; returns the pressed button's text, or null when closed
static class MsgBox
{
    public static async Task<string> Show(Window owner, string text, string title, params string[] buttons)
    {
        if (buttons.Length == 0) buttons = new[] { "OK" };
        var w = new Window
        {
            Title = title ?? "", SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            MinWidth = 300, MaxWidth = 560, Icon = owner?.Icon,
        };
        string result = null;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var b in buttons)
        {
            var btn = U.B(b, 84);
            btn.Click += (s, e) => { result = b; w.Close(); };
            if (b == buttons[0]) btn.IsDefault = true;
            if (b == "Cancel" || (buttons.Length == 1)) btn.IsCancel = true;
            row.Children.Add(btn);
        }
        w.Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 16,
            Children = { new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 }, row }
        };
        if (owner != null && owner.IsVisible) await w.ShowDialog(owner);
        else { var tcs = new TaskCompletionSource(); w.Closed += (s, e) => tcs.TrySetResult(); w.Show(); await tcs.Task; }
        return result;
    }
}

static class Dialogs
{
    static async Task<IStorageFolder> Folder(TopLevel top, string start)
    {
        try { if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) return await top.StorageProvider.TryGetFolderFromPathAsync(start); } catch { }
        return null;
    }

    static List<FilePickerFileType> Types((string name, string[] ext)[] filters)
    {
        var l = new List<FilePickerFileType>();
        foreach (var f in filters)
        {
            if (f.ext == null) { l.Add(FilePickerFileTypes.All); continue; }
            l.Add(new FilePickerFileType(f.name) { Patterns = f.ext.Select(e => "*" + e).ToArray() });
        }
        return l;
    }

    // filters: (name, extensions with the dot), or (name, null) = all files
    public static async Task<string[]> Open(TopLevel top, string title, bool multi, string startDir, params (string name, string[] ext)[] filters)
    {
        var opts = new FilePickerOpenOptions { Title = title, AllowMultiple = multi, FileTypeFilter = Types(filters), SuggestedStartLocation = await Folder(top, startDir) };
        var r = await top.StorageProvider.OpenFilePickerAsync(opts);
        var paths = r.Select(f => f.TryGetLocalPath()).Where(p => !string.IsNullOrEmpty(p)).ToArray();
        return paths.Length == 0 ? null : paths;
    }

    public static async Task<string> OpenOne(TopLevel top, string title, string startDir, params (string name, string[] ext)[] filters)
        => (await Open(top, title, false, startDir, filters))?.FirstOrDefault();

    public static async Task<string> PickFolder(TopLevel top, string start)
    {
        var r = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, SuggestedStartLocation = await Folder(top, start) });
        return r.Select(f => f.TryGetLocalPath()).FirstOrDefault(p => !string.IsNullOrEmpty(p));
    }

    public static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif" };

    // a one-line text prompt; null = cancelled
    public static async Task<string> Prompt(Window owner, string title, string text, string def)
    {
        var w = new Window { Title = title, Width = 380, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = owner?.Icon };
        var t = new TextBox { Text = def, MaxLength = 32 };
        string res = null;
        var ok = U.B("OK", 80); ok.IsDefault = true; ok.Click += (s, e) => { res = t.Text; w.Close(); };
        var cn = U.B("Cancel", 80); cn.IsCancel = true; cn.Click += (s, e) => w.Close();
        w.Content = new StackPanel { Margin = new Thickness(12), Spacing = 8, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, t,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cn } } } };
        w.Opened += (s, e) => t.Focus();
        await w.ShowDialog(owner);
        return res;
    }
}
