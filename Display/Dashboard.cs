using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // DASHBOARDS
    // =============================================
    // A screen with the dashboard tag (name or Custom Data section, see Screens.cs).
    // Screens with the same View= form one dashboard:
    //   Index = across (columns that don't fit go to Index+1)
    //   Page  = down   (rows that don't fit go to Page+1)
    // Index=0 Page=0 is the anchor and holds the view's settings.
    public partial class Program
    {
        // One screen's settings, read from its block's Custom Data
        public class ScreenConfig
        {
            public IMyTextSurface Target;
            public int Index, Page, Surface, Padding = 2, NameMax = 16;
            public string[] Networks = new string[0], Columns = new string[0];
            public float FontSize = 0.5f;
            public int MaxAge = 600;              // threat screen: oldest contact shown, seconds
            public IMyTerminalBlock Block;        // threat/nav/setup: the list below "---" goes in its Custom Data
            public bool Writable;                 // its Custom Data is INI the script may write
            public string LastKey, LastPos;       // what was last written there (see WriteBelow)
            public uint LastWrite;
            public bool ShowTitle = true, ShowClock = true, ShowStatus = true, ShowFooter = true;
            public string View = "MAIN";
            public Theme Th = Theme.Get("BLUE");
            public bool IsAnchor { get { return Index == 0 && Page == 0; } }
        }

        // Blank entries are dropped, so "Network=" with no value means "all"
        static string[] SplitList(string value)
        {
            var list = new List<string>();
            foreach (var part in value.Split(','))
                if (part.Trim() != "") list.Add(part.Trim().ToUpper());
            return list.ToArray();
        }

        // One per View
        public class LCDMatrix
        {
            public string Name;
            public Dictionary<Vector2I, IMyTextSurface> Panels = new Dictionary<Vector2I, IMyTextSurface>();
            public ScreenConfig Anchor;
            public List<string> Warnings = new List<string>();

            public void Add(ScreenConfig config, string blockName)
            {
                var key = new Vector2I(config.Index, config.Page);
                if (Panels.ContainsKey(key))
                {
                    Warnings.Add($"{Name}: duplicate Index={config.Index} Page={config.Page} on '{blockName}'");
                    return;
                }
                Panels[key] = config.Target;
                if (config.IsAnchor) Anchor = config;
            }

            public IMyTextSurface Get(int index, int page)
            {
                IMyTextSurface s;
                return Panels.TryGetValue(new Vector2I(index, page), out s) ? s : null;
            }
        }

        public class ColumnDefinition
        {
            public string ID, Header, Group;
            public ColumnDefinition(string id, string header, string group) { ID = id; Header = header; Group = group; }
        }

        // Group names never match a column ID, so Columns= is never ambiguous
        static readonly ColumnDefinition[] Columns =
        {
            // IDENT: who / what / where / when
            new ColumnDefinition("CALL", "CALL", "IDENT"),
            new ColumnDefinition("GRID", "GRID", "IDENT"),
            new ColumnDefinition("FAC",  "FAC",  "IDENT"),
            new ColumnDefinition("ROLE", "ROLE", "IDENT"),
            new ColumnDefinition("CLS",  "CLS",  "IDENT"),
            new ColumnDefinition("CREW", "CRW",  "IDENT"),
            new ColumnDefinition("SPD",  "SPD",  "IDENT"),
            new ColumnDefinition("GRAV", "GRV",  "IDENT"),
            new ColumnDefinition("ALT",  "ALT",  "IDENT"),
            new ColumnDefinition("PST",  "PST",  "IDENT"),
            new ColumnDefinition("SIZE", "SIZE", "IDENT"),
            new ColumnDefinition("MASS", "MASS", "IDENT"),
            new ColumnDefinition("VER",  "VER",  "IDENT"),
            new ColumnDefinition("UP",   "UP",   "IDENT"),

            // COMMS: link state and antennas
            new ColumnDefinition("STAT", "STAT", "COMMS"),
            new ColumnDefinition("AGE",  "AGE",  "COMMS"),
            new ColumnDefinition("RAD",  "RAD",  "COMMS"),
            new ColumnDefinition("LSR",  "LSR",  "COMMS"),
            new ColumnDefinition("RNG",  "RNG",  "COMMS"),
            new ColumnDefinition("DOCK", "DOCK", "COMMS"),

            // POWER
            new ColumnDefinition("LOAD", "LOAD", "POWER"),
            new ColumnDefinition("BAT",  "BAT",  "POWER"),
            new ColumnDefinition("BST",  "BST",  "POWER"),
            new ColumnDefinition("RNW",  "RNW",  "POWER"),
            new ColumnDefinition("H2",   "H2",   "LOGI"),
            new ColumnDefinition("O2",   "O2",   "LOGI"),
            new ColumnDefinition("CGO",  "CGO",  "LOGI"),
            new ColumnDefinition("AMMO", "AMMO", "LOGI"),
            new ColumnDefinition("JMP",  "JMP",  "LOGI"),
            new ColumnDefinition("JST",  "JST",  "LOGI"),

            // STRUCT
            new ColumnDefinition("HULL", "HULL", "STRUCT"),
            new ColumnDefinition("THR",  "THR",  "STRUCT"),
            new ColumnDefinition("GYR",  "GYR",  "STRUCT"),
            new ColumnDefinition("ENMY", "ENMY", "SALUTE"),
            new ColumnDefinition("SHP",  "SHP",  "SALUTE"),
            new ColumnDefinition("PLY",  "PLY",  "SALUTE"),
            new ColumnDefinition("DIST", "DIST", "SALUTE"),
            new ColumnDefinition("CONT", "CONT", "SALUTE"),
            new ColumnDefinition("TYP",  "TYP",  "SALUTE"),
            new ColumnDefinition("SEEN", "SEEN", "SALUTE"),
        };

        // Columns used when a view's anchor leaves Columns= blank
        static string[] PresetColumns(string view)
        {
            switch (view)
            {
                case "SUSTAIN": return new[] { "CALL", "LOAD", "BAT", "H2", "O2", "CGO", "JMP", "HULL" };
                case "COMBAT": return new[] { "CALL", "ENMY", "SHP", "PLY", "DIST", "CONT", "SEEN" };
                case "COMMS": return new[] { "CALL", "STAT", "AGE", "RAD", "LSR", "RNG", "DOCK", "VER" };
                default: return new[] { "CALL", "FAC", "CREW", "SPD", "GRAV" };
            }
        }

        // IDs and/or groups, in the order written; CALL is always first
        static List<ColumnDefinition> BuildColumnList(string[] items)
        {
            var result = new List<ColumnDefinition>();
            foreach (var item in items)
                foreach (var col in Columns)
                    if ((col.ID == item || col.Group == item) && !result.Contains(col)) result.Add(col);
            if (result.Count == 0 || result[0].ID != "CALL")
            {
                result.Remove(Columns[0]);
                result.Insert(0, Columns[0]);
            }
            return result;
        }

        static ColumnDefinition FindColumn(string id)
        {
            foreach (var c in Columns) if (c.ID == id) return c;
            return null;
        }

        Dictionary<string, LCDMatrix> _dashboards = new Dictionary<string, LCDMatrix>();
        List<Node> _rowNodes = new List<Node>();

        // Column width = widest of the header and every value (+ Padding). Whole columns
        // that don't fit overflow to Index+1; rows that don't fit overflow to Page+1.
        void RenderDashboard(LCDMatrix view)
        {
            var cfg = view.Anchor;
            if (cfg == null) return;
            _th = cfg.Th;
            IMyTextSurface anchor = view.Get(0, 0);
            view.Warnings.RemoveAll(w => w.Contains("unrendered"));

            // Rows: nodes with telemetry, filtered by trunk, self first, then by name
            _rowNodes.Clear();
            foreach (var node in _nodes.Values)
                if (node.Data != null && OnTrunks(node, cfg.Networks)) _rowNodes.Add(node);
            _rowNodes.Sort((a, b) => a.IsSelf != b.IsSelf ? (a.IsSelf ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            var columns = BuildColumnList(cfg.Columns.Length > 0 ? cfg.Columns : PresetColumns(view.Name));
            foreach (var id in cfg.Columns)
                if (FindColumn(id) == null && !IsGroup(id) && !view.Warnings.Contains($"{view.Name}: unknown column {id}"))
                    view.Warnings.Add($"{view.Name}: unknown column {id}");

            int rows = _rowNodes.Count, cols = columns.Count;
            var cells = new string[rows, cols];
            var colors = new Color[rows, cols];
            var maxLen = new int[cols];
            for (int c = 0; c < cols; c++) maxLen[c] = columns[c].Header.Length;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    string value;
                    Color color;
                    GetCell(_rowNodes[r], columns[c].ID, cfg.NameMax, out value, out color);
                    cells[r, c] = value;
                    colors[r, c] = color;
                    if (value.Length > maxLen[c]) maxLen[c] = value.Length;
                }

            var probe = new LCDRenderer(anchor, cfg.FontSize, cfg.Th);
            float charWidth = probe.CharWidth();
            int pad = Math.Max(0, cfg.Padding);

            int colStart = 0, index = 0;
            do
            {
                IMyTextSurface first = view.Get(index, 0);
                if (first == null)
                {
                    view.Warnings.Add($"{view.Name}: no LCD at Index={index}, {cols - colStart} column(s) unrendered");
                    break;
                }

                // Fit as many whole columns as the panel allows (always at least one)
                float available = first.SurfaceSize.X - 16f, used = 0;
                int colEnd = colStart;
                while (colEnd < cols)
                {
                    float w = (maxLen[colEnd] + pad) * charWidth;
                    if (colEnd > colStart && used + w > available) break;
                    used += w;
                    colEnd++;
                }

                int rowStart = 0, page = 0;
                do
                {
                    IMyTextSurface surface = view.Get(index, page);
                    if (surface == null)
                    {
                        view.Warnings.Add($"{view.Name}: no LCD at Index={index} Page={page}, {rows - rowStart} row(s) unrendered");
                        break;
                    }
                    rowStart = RenderDashboardPanel(surface, view, columns, colStart, colEnd, cells, colors, maxLen,
                                                    charWidth, pad, rowStart, index, page);
                    page++;
                } while (rowStart < rows);

                colStart = colEnd;
                index++;
            } while (colStart < cols);
        }

        // Draws one panel; returns the first row that didn't fit
        int RenderDashboardPanel(IMyTextSurface surface, LCDMatrix view, List<ColumnDefinition> columns, int colStart, int colEnd,
                                 string[,] cells, Color[,] colors, int[] maxLen, float charWidth, int pad,
                                 int rowStart, int index, int page)
        {
            var r = new LCDRenderer(surface, view.Anchor.FontSize, view.Anchor.Th);
            r.Begin();
            DrawTop(r, view.Anchor, view.Name);

            int n = colEnd - colStart;
            var headers = new string[n];
            var widths = new float[n];
            for (int i = 0; i < n; i++)
            {
                headers[i] = columns[colStart + i].Header;
                widths[i] = (maxLen[colStart + i] + pad) * charWidth;
            }
            r.ColumnHeaders(headers, widths);

            int rows = cells.GetLength(0);
            if (rows == 0) r.Centered("NO NODES", _th.Label);

            var values = new string[n];
            var rowColors = new Color[n];
            int row = rowStart;
            int fit = Math.Max(1, r.LinesLeft(view.Anchor.ShowFooter ? 2 : 0));
            for (; row < rows && row < rowStart + fit; row++)
            {
                for (int i = 0; i < n; i++)
                {
                    values[i] = cells[row, colStart + i];
                    rowColors[i] = colors[row, colStart + i];
                }
                r.Row(values, widths, rowColors);
            }

            if (view.Anchor.ShowFooter) r.Footer($"{view.Name} {rowStart + 1}-{row}/{rows} [{index},{page}]");
            r.End();
            return row;
        }

        static bool IsGroup(string name)
        {
            foreach (var c in Columns) if (c.Group == name) return true;
            return false;
        }

        // Self is on its own trunks; others on the trunks we've heard them on
        static bool OnTrunks(Node node, string[] trunks)
        {
            if (trunks.Length == 0) return true;
            foreach (var t in trunks)
                foreach (var nt in node.Trunks)
                    if (string.Equals(nt, t, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // =============================================
        // CELLS: telemetry value -> display text + color
        // =============================================
        void GetCell(Node node, string id, int nameMax, out string value, out Color color)
        {
            var t = node.Data;
            var c = t.Combat;
            color = _th.Text;
            value = "-";

            switch (id)
            {
                case "CALL": value = Cut(node.Name, nameMax); color = _th.Highlight; break;
                case "GRID": value = Cut(t.GridName, nameMax); break;
                case "FAC": value = Dash(t.Faction); break;
                case "ROLE": value = Dash(t.Role); break;
                case "CLS": value = Dash(t.Class); break;
                case "CREW":
                    value = t.Crew == 2 ? "YES" : t.Crew == 1 ? "PROX" : "NO";
                    color = t.Crew == 2 ? _th.Good : t.Crew == 1 ? _th.Text : _th.Label;
                    break;
                case "SPD": value = FormatSpeedShort(t.Velocity.Length()); break;
                case "GRAV": value = t.Gravity; color = t.Gravity == "INOP " || t.Gravity == "UNKWN" ? _th.Warn : _th.Text; break;
                case "ALT": value = t.Altitude < 0 ? "-" : FormatDistance(t.Altitude); break;
                case "PST": value = Dash(t.Posture); color = t.Posture == "UWAY" ? _th.Text : _th.Good; break;
                case "SIZE": value = FormatDistance(t.Size); break;
                case "MASS": value = t.Mass > 0 ? FormatMass(t.Mass) : "-"; break;
                case "VER": value = Dash(t.Version); color = t.Version == SCRIPT_VERSION ? _th.Text : _th.Warn; break;
                case "UP": value = FormatAge(t.Uptime); break;

                case "STAT":
                    value = node.IsSelf ? "SELF" : node.Lost ? "LOST" : node.Stale ? "STALE" : "UP";
                    color = node.IsSelf ? _th.Highlight : node.Lost ? _th.Crit
                          : node.Stale ? _th.Warn : _th.Good;
                    break;
                case "AGE": value = node.IsSelf ? "0s" : FormatAge(Now() - node.LastSeen); break;
                case "RAD": value = t.Radios.ToString(); color = t.Radios > 0 ? _th.Text : _th.Warn; break;
                case "LSR": value = t.Lasers.ToString(); break;
                case "RNG": value = t.RadioRange > 0 ? FormatDistance(t.RadioRange) : "-"; break;
                case "DOCK":
                    // Callsign of the mesh grid it's docked to, YES = a grid outside the mesh
                    if (t.DockedTo == 0) break;
                    value = "YES";
                    foreach (var other in _nodes.Values)
                        if (other.Data != null && other.Data.GridId == t.DockedTo) value = Cut(other.Name, nameMax);
                    color = _th.Good;
                    break;

                case "LOAD": Pct(t.LoadPct, _cfg.PowerWarn, _cfg.PowerCrit, true, out value, out color); break;
                case "BAT": Pct(t.BatPct, _cfg.BatWarn, _cfg.BatCrit, false, out value, out color); break;
                case "BST":
                    value = Dash(t.BatState);
                    color = t.BatState == "CHG" ? _th.Good : t.BatState == "DIS" || t.BatState == "MIX" ? _th.Warn : _th.Label;
                    break;
                case "RNW": value = t.RenewMax > 0 ? FormatPower(t.RenewOut) : "-"; break;

                case "H2": Pct(t.H2Pct, _cfg.H2Warn, _cfg.H2Crit, false, out value, out color); break;
                case "O2": Pct(t.O2Pct, _cfg.O2Warn, _cfg.O2Crit, false, out value, out color); break;
                case "CGO": Pct(t.CargoPct, _cfg.CargoWarn, _cfg.CargoCrit, true, out value, out color); break;
                case "AMMO": value = t.Ammo.ToString(); color = t.Ammo > 0 ? _th.Text : _th.Label; break;
                case "JMP": value = t.JumpPct < 0 ? "-" : t.JumpPct.ToString("0") + "%"; break;
                case "JST": value = Dash(t.JumpState); color = t.JumpState == "RDY" ? _th.Good : _th.Warn; break;

                case "HULL": Pct(t.HullPct, _cfg.HullWarn, _cfg.HullCrit, false, out value, out color); break;
                case "THR": Ratio(t.ThrustOK, t.ThrustAll, _cfg.ThrustWarn, _cfg.ThrustCrit, out value, out color); break;
                case "GYR": Ratio(t.GyroOK, t.GyroAll, _cfg.GyroWarn, _cfg.GyroCrit, out value, out color); break;

                case "ENMY":
                    value = c.Engaging ? "ENG" : c.Detected ? "DET" : "CLR";
                    color = c.Engaging ? _th.Crit : c.Detected ? _th.Warn : _th.Good;
                    break;
                case "SHP": value = c.Ships.ToString(); color = c.Ships > 0 ? _th.Crit : _th.Label; break;
                case "PLY": value = c.Players.ToString(); color = c.Players > 0 ? _th.Crit : _th.Label; break;
                case "DIST": value = c.Distance >= 0 ? FormatDistance(c.Distance) : c.Within > 0 ? "<" + FormatDistance(c.Within) : "-"; break;
                case "CONT": value = c.Contact == "" ? "-" : Cut(Label(c.Contact, c.Type, c.ContactId, 5), nameMax); break;
                case "TYP": value = Dash(c.Type); break;
                case "SEEN": value = c.LastSeen == 0 ? "-" : FormatAge(Now() - c.LastSeen); break;
            }

            // Lost nodes keep their last known data, greyed out
            if (node.Lost && id != "STAT") color = _th.Lost;
        }

        // Percent cell; high = true when a HIGH value is bad (cargo, load)
        void Pct(float pct, float warn, float crit, bool high, out string value, out Color color)
        {
            if (pct < 0) { value = "-"; color = _th.Label; return; }
            value = pct.ToString("0") + "%";
            bool isCrit = high ? pct >= crit : pct <= crit;
            bool isWarn = high ? pct >= warn : pct <= warn;
            color = isCrit ? _th.Crit : isWarn ? _th.Warn : _th.Good;
        }

        void Ratio(int ok, int all, float warn, float crit, out string value, out Color color)
        {
            if (all <= 0) { value = "-"; color = _th.Label; return; }
            value = ok + "/" + all;
            float pct = ok * 100f / all;
            color = pct <= crit ? _th.Crit : pct <= warn ? _th.Warn : _th.Good;
        }

        static string Dash(string s) { return string.IsNullOrEmpty(s) ? "-" : s; }
        static string Cut(string s, int max) { s = Dash(s); return max > 0 && s.Length > max ? s.Substring(0, max) : s; }
    }
}
