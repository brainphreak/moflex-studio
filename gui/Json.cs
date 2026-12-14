// JSON helpers: the same loose object model the WinForms build got from JavaScriptSerializer
// (objects = Dictionary<string, object>, arrays = object[], numbers = int / long / double, bool, string, null)
using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MoflexStudio;

using Dict = Dictionary<string, object>;

static class J
{
    public static readonly CultureInfo CI = CultureInfo.InvariantCulture;

    public static object Parse(string s)
    {
        using var doc = JsonDocument.Parse(s, new JsonDocumentOptions { AllowTrailingCommas = true, MaxDepth = 256 });
        return Conv(doc.RootElement);
    }

    static object Conv(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                var d = new Dict();
                foreach (var p in e.EnumerateObject()) d[p.Name] = Conv(p.Value);
                return d;
            case JsonValueKind.Array:
                return e.EnumerateArray().Select(Conv).ToArray();
            case JsonValueKind.String: return e.GetString();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            case JsonValueKind.Number:
                if (e.TryGetInt32(out int i)) return i;
                if (e.TryGetInt64(out long l)) return l;
                return e.GetDouble();
            default: return null;
        }
    }

    public static string Dump(object o) { var sb = new StringBuilder(); Write(sb, o); return sb.ToString(); }

    static void Write(StringBuilder sb, object o)
    {
        switch (o)
        {
            case null: sb.Append("null"); return;
            case string s: Str(sb, s); return;
            case bool b: sb.Append(b ? "true" : "false"); return;
            case int or long or short or byte or uint or ulong: sb.Append(Convert.ToString(o, CI)); return;
            case double dv: sb.Append(double.IsFinite(dv) ? dv.ToString("R", CI) : "null"); return;
            case float fv: sb.Append(double.IsFinite(fv) ? ((double)fv).ToString("R", CI) : "null"); return;
            case decimal m: sb.Append(m.ToString(CI)); return;
            case IDictionary<string, object> d:
                sb.Append('{'); bool first = true;
                foreach (var kv in d) { if (!first) sb.Append(','); first = false; Str(sb, kv.Key); sb.Append(':'); Write(sb, kv.Value); }
                sb.Append('}'); return;
            case IEnumerable en:
                sb.Append('['); bool f2 = true;
                foreach (var x in en) { if (!f2) sb.Append(','); f2 = false; Write(sb, x); }
                sb.Append(']'); return;
            default: Str(sb, Convert.ToString(o, CI)); return;
        }
    }

    static void Str(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                default:
                    if (c < 0x20 || c == '<' || c == '>' || c == '&' || c == '\'') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }

    public static object G(object d, string k) => d is IDictionary<string, object> dd && dd.TryGetValue(k, out var v) ? v : null;
    public static Dict D(object o) => o as Dict;
    public static string S(object o) => o == null ? "" : Convert.ToString(o, CI);
    public static int I(object o) { try { return o == null ? 0 : Convert.ToInt32(o, CI); } catch { return 0; } }
    public static double F(object o) { try { return o == null ? 0 : Convert.ToDouble(o, CI); } catch { return 0; } }
    public static bool B(object o) => o is bool b && b;
    public static object[] A(object o)
    {
        if (o is object[] a) return a;
        if (o is IEnumerable l && o is not string && o is not IDictionary<string, object>) return l.Cast<object>().ToArray();
        return Array.Empty<object>();
    }
    public static bool Has(object d, string k) => d is IDictionary<string, object> dd && dd.ContainsKey(k);
    public static Dict Clone(Dict d) => d == null ? null : (Dict)Parse(Dump(d));

    // two JSON values that mean the same (2 and 2.0 alike)
    public static bool Same(object a, object b)
    {
        bool na = a is int or long or double or float or decimal, nb = b is int or long or double or float or decimal;
        if (na && nb) return F(a) == F(b);
        return Dump(a) == Dump(b);
    }
}

class Item
{
    public string Text; public object Tag;
    public Item(string t, object tag) { Text = t; Tag = tag; }
    public override string ToString() => Text;
}

class QItem
{
    public Dict Job, Probe;
    public string Status = "Pending", Output = "", Error = "";
    public Row Lvi;
}
