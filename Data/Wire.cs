using System.Collections.Generic;
using System.Text;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // WIRE FORMAT STANDARD
    // =============================================
    // Telemetry fields are joined with '|', vectors with ',', combat (SALUTE) sub-fields
    // with '~', alerts with ';' (items) and ':' (parts).
    // Free text goes through Esc/Unesc so a grid name like "A|B" can't break a split.
    // Numbers use the invariant culture so a comma-decimal server can't break vectors.
    public partial class Program
    {
        public static class Wire
        {
            public static string Esc(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                var sb = new StringBuilder(s.Length);
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '\\': sb.Append("\\\\"); break;
                        case '|': sb.Append("\\p"); break;
                        case '~': sb.Append("\\t"); break;
                        case ',': sb.Append("\\c"); break;
                        case ';': sb.Append("\\s"); break;
                        case ':': sb.Append("\\o"); break;
                        case '\n': sb.Append("\\n"); break;
                        default: sb.Append(c); break;
                    }
                }
                return sb.ToString();
            }

            public static string Unesc(string s)
            {
                if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s ?? "";
                var sb = new StringBuilder(s.Length);
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                    char n = s[++i];
                    sb.Append(n == 'p' ? '|' : n == 't' ? '~' : n == 'c' ? ',' : n == 's' ? ';' : n == 'o' ? ':' : n == 'n' ? '\n' : n);
                }
                return sb.ToString();
            }

            public static string F(double d) { return d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
            public static string V(Vector3D v) { return F(v.X) + "," + F(v.Y) + "," + F(v.Z); }

            public static double D(string s)
            {
                double v;
                return double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
            }

            public static Vector3D ParseV(string s)
            {
                var p = s.Split(',');
                return p.Length == 3 ? new Vector3D(D(p[0]), D(p[1]), D(p[2])) : Vector3D.Zero;
            }
        }

        // Writes fields in order, joined by one separator
        public class WireWriter
        {
            readonly List<string> _parts = new List<string>();
            readonly char _sep;
            public WireWriter(char sep) { _sep = sep; }

            public WireWriter S(string v) { _parts.Add(Wire.Esc(v)); return this; }
            public WireWriter Raw(string v) { _parts.Add(v ?? ""); return this; }
            public WireWriter F(double v) { _parts.Add(Wire.F(v)); return this; }
            public WireWriter I(long v) { _parts.Add(v.ToString()); return this; }
            public WireWriter B(bool v) { _parts.Add(v ? "1" : "0"); return this; }
            public WireWriter V(Vector3D v) { _parts.Add(Wire.V(v)); return this; }
            public override string ToString() { return string.Join(_sep.ToString(), _parts); }
        }

        // Reads fields in the same order they were written. Missing fields read as defaults,
        // so a shorter (older) payload doesn't throw.
        public class WireReader
        {
            readonly string[] _parts;
            int _i;
            public WireReader(string data, char sep) { _parts = (data ?? "").Split(sep); }

            public int Count { get { return _parts.Length; } }
            string Next() { return _i < _parts.Length ? _parts[_i++] : ""; }

            public string S() { return Wire.Unesc(Next()); }
            public string Raw() { return Next(); }
            public double F() { return Wire.D(Next()); }
            public float Fl() { return (float)Wire.D(Next()); }
            public long I() { long v; return long.TryParse(Next(), out v) ? v : 0; }
            public int In() { return (int)I(); }
            public uint U() { return (uint)I(); }
            public bool B() { return Next() == "1"; }
            public Vector3D V() { return Wire.ParseV(Next()); }
        }
    }
}
