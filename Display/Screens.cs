using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // SCREENS: settings, shared top bar, alerts, logs, setup
    // =============================================
    // A screen is turned on by a tag ([C4-Main] [C4-Alerts] [C4-Logs] [C4-Setup] [C4-Threat] [C4-Nav], set in the
    // PB's [C4 Display]) in the block's NAME or as a SECTION in its Custom Data.
    // Either way the script writes the screen's settings into a section of that name, with
    // a comment on each. A block can hold several sections, one per surface (cockpits).
    public partial class Program
    {
        const int SCR_DASH = 0, SCR_ALERTS = 1, SCR_LOGS = 2, SCR_SETUP = 3, SCR_THREAT = 4, SCR_NAV = 5;

        List<ScreenConfig> _alertScreens = new List<ScreenConfig>();
        List<ScreenConfig> _logScreens = new List<ScreenConfig>();
        List<ScreenConfig> _setupScreens = new List<ScreenConfig>();
        List<ScreenConfig> _threatScreens = new List<ScreenConfig>();
        List<ScreenConfig> _navScreens = new List<ScreenConfig>();
        List<string> _screenWarnings = new List<string>();
        MyIni _screenIni = new MyIni();
        Theme _th;   // colors of the screen being drawn

        // Sorts this ship's screens by tag (called by RefreshBlocks)
        void RefreshDisplays()
        {
            _dashboards.Clear();
            _alertScreens.Clear();
            _logScreens.Clear();
            _setupScreens.Clear();
            _threatScreens.Clear();
            _navScreens.Clear();
            _screenWarnings.Clear();
            string[] tags = { _cfg.TagDashboard, _cfg.TagAlerts, _cfg.TagLogs, _cfg.TagSetup, _cfg.TagThreat, _cfg.TagNav };
            bool pbDirty = _iniDirty;

            foreach (var provider in _screens)
            {
                var block = provider as IMyTerminalBlock;
                if (block == null || block == Me || provider.SurfaceCount == 0) continue;
                string name = block.CustomName, data = block.CustomData;

                bool tagged = false;
                foreach (var tag in tags) if (name.Contains(tag) || data.Contains(tag)) tagged = true;
                if (!tagged) continue;

                // Custom Data used by another script that isn't INI: defaults, nothing written
                _screenIni.Clear();
                _keep.Clear();
                bool writable = _screenIni.TryParse(data);
                if (!writable)
                {
                    _screenWarnings.Add($"{name}: Custom Data isn't INI, using default settings");
                    _screenIni.Clear();
                }

                _cur = _screenIni;
                _warnOut = _screenWarnings;
                _where = name;
                _iniDirty = false;
                for (int kind = 0; kind < tags.Length; kind++)
                {
                    string section = tags[kind].Trim('[', ']');
                    bool has = _screenIni.ContainsSection(section);
                    if (!name.Contains(tags[kind]) && !has) continue;
                    if (_resetScreens && has) ResetSection(section);
                    var sc = ReadScreen(section, kind, provider);
                    sc.Block = block;
                    sc.Writable = writable;
                    if (kind == SCR_DASH)
                    {
                        LCDMatrix view;
                        if (!_dashboards.TryGetValue(sc.View, out view))
                            _dashboards[sc.View] = view = new LCDMatrix { Name = sc.View };
                        view.Add(sc, name);
                    }
                    else (kind == SCR_ALERTS ? _alertScreens : kind == SCR_LOGS ? _logScreens : kind == SCR_SETUP ? _setupScreens : kind == SCR_THREAT ? _threatScreens : _navScreens).Add(sc);
                }
                if (writable && _iniDirty) block.CustomData = _screenIni.ToString();
            }
            _iniDirty = pbDirty;

            foreach (var view in _dashboards.Values)
                if (view.Anchor == null)
                    view.Warnings.Add($"{view.Name}: no anchor LCD (set Index=0 Page=0 on one LCD)");
        }

        static readonly string[] ScreenHelp = { "C4MeshISR dashboard", "C4MeshISR alerts", "C4MeshISR event log", "C4MeshISR setup. Warnings go below the --- line",
                                                "C4MeshISR threat board. GPS lines go below the --- line",
                                                "C4MeshISR nav board: friendly grids. GPS lines go below the --- line" };

        // Reads (and fills in) one screen section of _screenIni
        ScreenConfig ReadScreen(string sec, int kind, IMyTextSurfaceProvider provider)
        {
            if (!_screenIni.ContainsSection(sec))
            {
                _screenIni.AddSection(sec);
                _iniDirty = true;
            }
            if (_screenIni.GetSectionComment(sec) == null)
            {
                _screenIni.SetSectionComment(sec, ScreenHelp[kind]);
                _iniDirty = true;
            }

            var c = new ScreenConfig();
            c.Surface = Int(sec, "Surface", 0, "Screen number on this block, 0 = first");
            if (c.Surface < 0 || c.Surface >= provider.SurfaceCount)
            {
                _screenWarnings.Add($"{_where}: Surface={c.Surface} doesn't exist, using 0");
                c.Surface = 0;
            }
            c.Target = provider.GetSurface(c.Surface);

            if (kind == SCR_DASH)
            {
                c.View = Str(sec, "View", "MAIN", "MAIN, SUSTAIN, COMBAT, COMMS or your own").ToUpper();
                if (c.View == "") c.View = "MAIN";
                c.Index = Int(sec, "Index", 0, "Position across, 0 = left");
                c.Page = Int(sec, "Page", 0, "Position down, 0 = top");
                if (!c.IsAnchor) return c;

                string preset = Array.IndexOf(new[] { "SUSTAIN", "COMBAT", "COMMS" }, c.View) >= 0 ? c.View : "MAIN";
                string help = "Blank = " + string.Join(" ", PresetColumns(preset));
                c.Columns = SplitList(Str(sec, "Columns", "", help));
                if (_screenIni.GetComment(sec, "Columns") != help)
                {
                    _screenIni.SetComment(sec, "Columns", help);   // follows View= changes
                    _iniDirty = true;
                }
                c.Networks = SplitList(Str(sec, "Network", "", "Trunks to show, blank = all"));
            }

            c.FontSize = Float(sec, "FontSize", 0.5f, "Text size");
            if (c.FontSize <= 0) c.FontSize = 0.5f;
            c.ShowTitle = Bool(sec, "ShowTitle", true, "Top lines: title, clock, antennas/mesh");
            c.ShowClock = Bool(sec, "ShowClock", true, null);
            c.ShowStatus = Bool(sec, "ShowStatus", true, null);
            bool table = kind <= SCR_ALERTS || kind >= SCR_THREAT;
            if (table) c.ShowFooter = Bool(sec, "ShowFooter", true, "Bottom line");
            if (kind != SCR_LOGS) c.Padding = Math.Max(0, Int(sec, "Padding", 2, "Spaces between columns"));
            if (table) c.NameMax = Int(sec, "NameMax", 16, "Max name length, 0 = no limit");
            if (kind == SCR_NAV) c.Networks = SplitList(Str(sec, "Network", "", "Trunks to show, blank = all"));
            if (kind == SCR_THREAT) c.MaxAge = Math.Max(1, Int(sec, "MaxAge", 600, "Hide contacts not seen for this many seconds"));

            string theme = Choice(sec, "Theme", "BLUE", Theme.Names, string.Join(", ", Theme.Names));
            var th = Theme.Get(theme);
            th.Background = Col(sec, "ColorBackground", th.Background, "Color overrides: R,G,B or blank = theme");
            th.Title = Col(sec, "ColorTitle", th.Title, null);
            th.Text = Col(sec, "ColorText", th.Text, null);
            th.Label = Col(sec, "ColorLabel", th.Label, null);
            th.Highlight = Col(sec, "ColorHighlight", th.Highlight, null);
            th.Line = Col(sec, "ColorLine", th.Line, null);
            th.Good = Col(sec, "ColorGood", th.Good, null);
            th.Warn = Col(sec, "ColorWarn", th.Warn, null);
            th.Crit = Col(sec, "ColorCrit", th.Crit, null);
            th.Lost = Col(sec, "ColorLost", th.Lost, null);
            c.Th = th;
            return c;
        }

        // =============================================
        // DRAW QUEUE: as many screens per tick as the instruction budget allows
        // =============================================
        // Every screen is a job; a dashboard made of several LCDs is ONE job, so a wall never shows
        // two ages of data. Each job's cost (instructions) is measured when drawn and used to
        // predict the next time. A tick draws the first job in the queue no matter what (so a job
        // that waited goes first), then any later job that still fits; the rest wait for the next
        // tick. Few screens: all in one tick as before. Many: spread over several.
        class DrawJob { public string Key, Name; public int Kind; public LCDMatrix View; public ScreenConfig Sc; }
        List<DrawJob> _drawJobs = new List<DrawJob>(), _drawQueue = new List<DrawJob>();
        Dictionary<string, int> _drawCost = new Dictionary<string, int>();
        int _drawTicks, _lastDrawTicks;
        const float DRAW_SHARE = 0.4f;   // of the game's per-run instruction limit
        const int DRAW_GUESS = 3000;     // per LCD, until measured

        // Halved after a slow run (busy server), so drawing spreads further
        int DrawBudget(bool brake)
        {
            return (int)(Runtime.MaxInstructionCount * DRAW_SHARE * (brake && Runtime.LastRunTimeMs > 1 ? 0.5f : 1f));
        }

        // false = screens are still waiting: the scheduler stays on this step next tick
        bool RenderDisplays()
        {
            if (_drawTicks == 0)
            {
                _drawJobs.Clear();
                foreach (var view in _dashboards.Values) _drawJobs.Add(new DrawJob { Key = "V" + view.Name, Name = view.Name + " view", Kind = SCR_DASH, View = view });
                AddJobs(_alertScreens, SCR_ALERTS);
                AddJobs(_logScreens, SCR_LOGS);
                AddJobs(_setupScreens, SCR_SETUP);
                AddJobs(_threatScreens, SCR_THREAT);
                AddJobs(_navScreens, SCR_NAV);
                _drawQueue.AddRange(_drawJobs);
            }
            _drawTicks++;
            int budget = DrawBudget(true);
            bool first = true;
            for (int i = 0; i < _drawQueue.Count;)
            {
                var j = _drawQueue[i];
                int cost;
                if (!_drawCost.TryGetValue(j.Key, out cost)) cost = DRAW_GUESS * (j.View != null ? j.View.Panels.Count : 1);
                if (!first && Runtime.CurrentInstructionCount + cost > budget) { i++; continue; }
                first = false;
                int start = Runtime.CurrentInstructionCount;
                switch (j.Kind)
                {
                    case SCR_DASH: RenderDashboard(j.View); break;
                    case SCR_ALERTS: RenderAlerts(j.Sc); break;
                    case SCR_LOGS: RenderLogs(j.Sc); break;
                    case SCR_SETUP: RenderSetup(j.Sc); break;
                    case SCR_THREAT: RenderThreat(j.Sc); break;
                    default: RenderNav(j.Sc); break;
                }
                _drawCost[j.Key] = Runtime.CurrentInstructionCount - start;
                _drawQueue.RemoveAt(i);
            }
            if (_drawQueue.Count > 0) return false;
            _lastDrawTicks = _drawTicks;
            _drawTicks = 0;
            return true;
        }

        void AddJobs(List<ScreenConfig> list, int kind)
        {
            foreach (var sc in list)
                _drawJobs.Add(new DrawJob { Key = kind + ":" + sc.Block.EntityId + ":" + sc.Surface, Name = sc.Block.CustomName, Kind = kind, Sc = sc });
        }

        // Top of every screen:
        //   C4MeshISR | VIEW
        //   2026-12-15 14:02:33 UTC-5
        //   ANT R:2 L:1  MESH R:9 L:3  N:5
        // Each line can be hidden per screen. With the status line hidden, the title bar
        // turns to the warning color during EMCON instead.
        void DrawTop(LCDRenderer r, ScreenConfig sc, string title)
        {
            if (sc.ShowTitle)
                r.Header($"{SCRIPT_NAME} | {title}", _emconActive && !sc.ShowStatus ? r.T.Warn : r.T.Title);
            if (sc.ShowClock)
            {
                string offset = _cfg.TimeOffset == 0 ? "" : (_cfg.TimeOffset > 0 ? "+" : "") + _cfg.TimeOffset;
                r.Centered($"{LocalTime():yyyy-MM-dd HH:mm:ss} UTC{offset}", r.T.Label);
            }
            if (sc.ShowStatus)
            {
                int meshRadios = 0, meshLasers = 0, nodes = 0;
                foreach (var node in _nodes.Values)
                {
                    if (node.Lost || node.Data == null) continue;
                    nodes++;
                    meshRadios += node.Data.Radios;
                    meshLasers += node.Data.Lasers;
                }
                r.Centered($"ANT R:{_self.Radios} L:{_self.Lasers}  MESH R:{meshRadios} L:{meshLasers}  N:{nodes}",
                           _emconActive ? r.T.Warn : r.T.Text);
            }
            if (sc.ShowTitle || sc.ShowClock || sc.ShowStatus) r.Separator();
        }

        // =============================================
        // ALERTS (mesh-wide)
        // =============================================
        List<string[]> _tableRows = new List<string[]>();
        List<Color[]> _tableColors = new List<Color[]>();
        List<AlertRow> _alertRows = new List<AlertRow>();

        class AlertRow { public string Name; public AlertItem Alert; public bool Lost; }

        void RenderAlerts(ScreenConfig sc)
        {
            _th = sc.Th;
            _alertRows.Clear();
            foreach (var node in _nodes.Values)
            {
                if (node.Lost)
                {
                    _alertRows.Add(new AlertRow { Name = node.Name, Lost = true, Alert = new AlertItem { Code = "LOST", Severity = 1 } });
                    continue;
                }
                if (node.Data == null) continue;
                foreach (var a in node.Data.Alerts) _alertRows.Add(new AlertRow { Name = node.Name, Alert = a });
            }
            // Critical first, then by name
            _alertRows.Sort((a, b) => a.Alert.Severity != b.Alert.Severity ? b.Alert.Severity - a.Alert.Severity
                                    : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            _tableRows.Clear();
            _tableColors.Clear();
            foreach (var row in _alertRows)
            {
                Color sev = row.Alert.Severity == 2 ? _th.Crit : _th.Warn;
                _tableRows.Add(new[] { row.Alert.Severity == 2 ? "CRIT" : "WARN", Cut(row.Name, sc.NameMax), AlertName(row.Alert.Code), AlertValue(row.Alert) });
                _tableColors.Add(new[] { sev, _th.Highlight, sev, _th.Text });
            }

            var r = new LCDRenderer(sc.Target, sc.FontSize, sc.Th);
            r.Begin();
            DrawTop(r, sc, "ALERTS");
            if (_tableRows.Count == 0) r.Centered("NO ACTIVE ALERTS", _th.Good);
            else DrawTable(r, new[] { "SEV", "CALL", "ALERT", "VALUE" }, sc.ShowFooter ? 2 : 0, sc.Padding);
            if (sc.ShowFooter) r.Footer($"ACTIVE: {_alertRows.Count}");
            r.End();
        }

        // Draws _tableRows/_tableColors with auto-width columns; reserve = footer lines
        void DrawTable(LCDRenderer r, string[] headers, int reserve, int padding)
        {
            var len = new int[headers.Length];
            for (int i = 0; i < headers.Length; i++) len[i] = headers[i].Length;
            foreach (var row in _tableRows)
                for (int i = 0; i < headers.Length; i++)
                    if (row[i].Length > len[i]) len[i] = row[i].Length;

            float cw = r.CharWidth();
            var widths = new float[headers.Length];
            for (int i = 0; i < headers.Length; i++) widths[i] = (len[i] + Math.Max(1, padding)) * cw;

            r.ColumnHeaders(headers, widths);
            int fit = r.LinesLeft(reserve);
            for (int i = 0; i < _tableRows.Count && i < fit; i++)
                r.Row(_tableRows[i], widths, _tableColors[i]);
        }

        // =============================================
        // THREAT BOARD: every contact the mesh has reported, nearest to THIS grid first
        // =============================================
        // Each grid sends only its nearest contact, so this is one per reporting grid; two grids
        // seeing the same contact (same entity ID) become one line. Contacts with a
        // position also get a GPS line in the screen's Custom Data, below "---", named by its stable T ID.
        class Contact { public string Name, Type, By; public long Id, Key; public Vector3D Pos; public bool Known, Active, Lost; public uint Seen; public double Dist; }
        List<Contact> _contacts = new List<Contact>();

        void CollectContacts(int maxAge)
        {
            _contacts.Clear();
            uint now = Now();
            foreach (var node in _nodes.Values)
            {
                var t = node.Data;
                if (t == null) continue;
                var c = t.Combat;
                if (c.LastSeen == 0 || now - c.LastSeen > maxAge) continue;
                var k = new Contact
                {
                    Name = c.Contact == "" ? "UNKNOWN" : c.Contact, Type = Dash(c.Type), By = node.Name, Id = c.ContactId,
                    Known = c.Distance >= 0, Seen = c.LastSeen, Active = c.Detected && !node.Lost, Lost = node.Lost
                };
                k.Pos = k.Known ? c.Position : t.Position;   // AI-only: somewhere near the grid that saw it
                // T ID key: the contact's entity ID, so a rename keeps the number. AI-only contacts (and
                // ones from a script older than 2.1, which sends no ID): the ID of the grid that saw it
                k.Key = k.Known && k.Id != 0 ? k.Id : node.ID;
                k.Dist = Vector3D.Distance(_self.Position, k.Pos);

                int same = -1;
                for (int i = 0; i < _contacts.Count; i++)
                {
                    var o = _contacts[i];
                    if (k.Known && o.Known && k.Id != 0 && k.Id == o.Id) same = i;   // same entity ID
                }
                if (same < 0) _contacts.Add(k);
                else if (k.Seen > _contacts[same].Seen) _contacts[same] = k;
            }
            _contacts.Sort((a, b) => a.Dist.CompareTo(b.Dist));

            // Short ID labels; two different contacts with the same last 5 digits both get 8
            foreach (var k in _contacts) k.Name = Label(k.Name, k.Type, k.Id, 5);
            foreach (var k in _contacts)
                foreach (var o in _contacts)
                    if (o != k && o.Id != k.Id && o.Name == Label("", k.Type, k.Id, 5) && k.Id != 0)
                    {
                        o.Name = Label(o.Name, o.Type, o.Id, 8);
                        k.Name = Label(k.Name, k.Type, k.Id, 8);
                    }
        }

        // The game names every enemy or neutral grid just "Large Grid" / "Small Grid", so grids are
        // labeled by type and the end of their entity ID instead: LG-48213. It's the same on every
        // grid in the mesh and survives reloads. Players keep their name; no ID (AI-only, or a
        // script older than 2.1): the name as reported
        static string Label(string name, string type, long id, int digits)
        {
            if (id == 0 || (type != "LG" && type != "SG")) return name;
            string s = Math.Abs(id).ToString().PadLeft(digits, '0');
            return type + "-" + s.Substring(s.Length - digits);
        }

        void RenderThreat(ScreenConfig sc)
        {
            _th = sc.Th;
            CollectContacts(sc.MaxAge);
            uint now = Now();
            DropThreatIds(now);
            _tableRows.Clear();
            _tableColors.Clear();
            var gps = new StringBuilder();
            var key = new StringBuilder();
            var pos = new StringBuilder();
            for (int i = 0; i < _contacts.Count; i++)
            {
                var k = _contacts[i];
                string n = ThreatId(k.Key, now);
                Color name = k.Lost ? _th.Lost : k.Active ? _th.Crit : _th.Highlight;
                _tableRows.Add(new[] { n, Cut(k.Name, sc.NameMax), (k.Known ? "" : "~") + FormatDistance(k.Dist), Cut(k.By, sc.NameMax), FormatAge(now - k.Seen) });
                _tableColors.Add(new[] { _th.Label, name, _th.Text, k.Lost ? _th.Lost : _th.Text, k.Active ? _th.Warn : _th.Label });

                if (k.Known) GpsLine(gps, n + " " + k.Name, k.Pos, "#FFFF4040");
                else gps.Append(n).Append(' ').Append(k.Name).Append(" - no position, AI block only\n");
                key.Append(n).Append(k.Name).Append(',');
                Coarse(pos, k.Pos);
            }
            WriteBelow(sc, gps, key, pos, now);

            var r = new LCDRenderer(sc.Target, sc.FontSize, sc.Th);
            r.Begin();
            DrawTop(r, sc, "THREAT");
            if (_contacts.Count == 0) r.Centered("NO CONTACTS", _th.Good);
            else DrawTable(r, new[] { "#", "CONTACT", "DIST", "BY", "SEEN" }, sc.ShowFooter ? 2 : 0, sc.Padding);
            if (sc.ShowFooter) r.Footer($"CONTACTS: {_contacts.Count}  GPS: Custom Data");
            r.End();
        }

        // =============================================
        // STABLE IDS: T1, T2... for contacts, F0 (this grid), F1, F2... for friendly grids
        // =============================================
        // An ID is kept while its contact or grid is on the boards, so a pasted GPS point keeps
        // matching the screen. Numbers only climb (never reused) until RESET IDS or a recompile.
        Dictionary<long, int> _threatIds = new Dictionary<long, int>();
        Dictionary<long, uint> _threatIdUsed = new Dictionary<long, uint>();
        Dictionary<long, int> _friendIds = new Dictionary<long, int>();
        int _nextThreat = 1, _nextFriend = 1;

        void ResetIds()
        {
            _threatIds.Clear();
            _threatIdUsed.Clear();
            _friendIds.Clear();
            _nextThreat = _nextFriend = 1;
            Log(SelfName(), "GPS IDS RESET");
        }

        string ThreatId(long key, uint now)
        {
            int id;
            if (!_threatIds.TryGetValue(key, out id)) _threatIds[key] = id = _nextThreat++;
            _threatIdUsed[key] = now;
            return "T" + id;
        }

        // Contacts no threat screen has drawn for 10 s have dropped off: their IDs go
        void DropThreatIds(uint now)
        {
            _removeIds.Clear();
            foreach (var kv in _threatIdUsed) if (now - kv.Value > 10) _removeIds.Add(kv.Key);
            foreach (var k in _removeIds) { _threatIds.Remove(k); _threatIdUsed.Remove(k); }
        }

        // In join order; purged grids lose theirs
        string FriendId(Node node)
        {
            if (node.IsSelf) return "F0";
            int id;
            if (!_friendIds.TryGetValue(node.ID, out id)) _friendIds[node.ID] = id = _nextFriend++;
            return "F" + id;
        }

        // One paste-ready line: the game takes names up to 32 characters, no colons, and an #AARRGGBB color
        static void GpsLine(StringBuilder sb, string name, Vector3D p, string color)
        {
            name = name.Replace(":", "");
            if (name.Length > 32) name = name.Substring(0, 32);
            sb.Append("GPS:").Append(name).Append(':').Append(Gps(p.X)).Append(':').Append(Gps(p.Y)).Append(':')
              .Append(Gps(p.Z)).Append(':').Append(color).Append(":\n");
        }

        // =============================================
        // NAV BOARD: friendly grids on shared trunks, this grid first
        // =============================================
        // Only grids whose DATA we can read are listed: a grid on another COMSEC key or trunk never
        // shows. The rest are chained nearest-to-last (this grid, then the grid nearest it, then the
        // grid nearest that one...) so grids close to each other sit together; GAP is the distance to
        // the row above. # is the grid's stable F ID, also the start of its GPS name. LOST grids keep their last position until purged.
        List<Node> _navNodes = new List<Node>();

        void RenderNav(ScreenConfig sc)
        {
            _th = sc.Th;
            _navNodes.Clear();
            Node self = null;
            _removeIds.Clear();
            foreach (var id in _friendIds.Keys) if (!_nodes.ContainsKey(id)) _removeIds.Add(id);
            foreach (var id in _removeIds) _friendIds.Remove(id);
            foreach (var node in _nodes.Values)
                if (node.Data != null) FriendId(node);   // join order, before sorting
            foreach (var node in _nodes.Values)
                if (node.IsSelf) self = node;
                else if (node.Data != null && OnTrunks(node, sc.Networks)) _navNodes.Add(node);

            uint now = Now();
            _tableRows.Clear();
            _tableColors.Clear();
            var gps = new StringBuilder();
            var key = new StringBuilder();
            var pos = new StringBuilder();
            Vector3D last = _self.Position;
            for (int i = 0; self != null && i <= _navNodes.Count; i++)
            {
                Node node = self;
                if (i > 0)
                {
                    int best = i - 1;
                    for (int j = i; j < _navNodes.Count; j++)
                        if (Vector3D.DistanceSquared(_navNodes[j].Data.Position, last) < Vector3D.DistanceSquared(_navNodes[best].Data.Position, last)) best = j;
                    node = _navNodes[best];
                    _navNodes[best] = _navNodes[i - 1];
                    _navNodes[i - 1] = node;
                }
                var t = node.Data;
                string n = FriendId(node), stat = node.IsSelf ? "SELF" : node.Lost ? "LOST" : node.Stale ? "STALE" : "UP";
                if (t.DockedTo != 0 && !node.Lost)
                {
                    stat = "DOCK";
                    foreach (var other in _nodes.Values)
                        if (other.Data != null && other.Data.GridId == t.DockedTo) stat = "DOCK " + other.Name;
                }
                Color c = node.Lost ? _th.Lost : node.IsSelf ? _th.Highlight : _th.Text;
                _tableRows.Add(new[] { n, Cut(node.Name, sc.NameMax), Dash(t.Class), FormatDistance(Vector3D.Distance(_self.Position, t.Position)),
                                       i == 0 ? "-" : FormatDistance(Vector3D.Distance(last, t.Position)), Cut(stat, sc.NameMax),
                                       node.IsSelf ? "-" : FormatAge(now - node.LastSeen) });
                _tableColors.Add(new[] { _th.Label, node.Lost ? _th.Lost : _th.Highlight, c, c, c,
                                         node.Lost ? _th.Lost : stat == "UP" || node.IsSelf ? _th.Good : stat == "STALE" ? _th.Warn : _th.Text, _th.Label });
                last = t.Position;

                GpsLine(gps, n + " " + node.Name, t.Position, node.Lost ? "#FF808080" : "#FF40FF40");
                key.Append(n).Append(node.Name).Append(node.Lost).Append(',');
                Coarse(pos, t.Position);
            }
            WriteBelow(sc, gps, key, pos, now);

            var r = new LCDRenderer(sc.Target, sc.FontSize, sc.Th);
            r.Begin();
            DrawTop(r, sc, "NAV");
            DrawTable(r, new[] { "#", "CALL", "TYP", "DIST", "GAP", "STAT", "SEEN" }, sc.ShowFooter ? 2 : 0, sc.Padding);
            if (sc.ShowFooter) r.Footer($"GRIDS: {_tableRows.Count}  GPS: Custom Data");
            r.End();
        }

        // Whole 10 m
        static string Gps(double v) { return Wire.F(Math.Round(v / 10) * 10); }

        // Position to the nearest 100 m, for WriteGps' "has it really moved" check
        static void Coarse(StringBuilder sb, Vector3D p)
        {
            sb.Append(Math.Round(p.X / 100)).Append(':').Append(Math.Round(p.Y / 100)).Append(':').Append(Math.Round(p.Z / 100)).Append(',');
        }

        // Settings stay above the "---" line; the GPS list (or setup warnings) replaces everything below it.
        // key = who is listed (IDs, names, LOST): a change is written at once. pos = coarse positions:
        // moving grids and contacts would rewrite Custom Data every update, so a move is only
        // written after about 100 m, at most every 10 s
        void WriteBelow(ScreenConfig sc, StringBuilder gps, StringBuilder key, StringBuilder pos, uint now)
        {
            string k = key.ToString(), p = pos.ToString();
            if (!sc.Writable || (k == sc.LastKey && (p == sc.LastPos || now - sc.LastWrite < 10))) return;
            sc.LastKey = k;
            sc.LastPos = p;
            sc.LastWrite = now;
            string data = sc.Block.CustomData;
            int cut = data.IndexOf("\n---");
            if (cut >= 0) data = data.Substring(0, cut);
            string text = data.TrimEnd() + "\n---\n" + gps.ToString();
            if (text != sc.Block.CustomData) sc.Block.CustomData = text;
        }

        // =============================================
        // EVENT LOG
        // =============================================
        void RenderLogs(ScreenConfig sc)
        {
            _th = sc.Th;
            var r = new LCDRenderer(sc.Target, sc.FontSize, sc.Th);
            r.Begin();
            DrawTop(r, sc, "EVENT LOG");
            if (_eventLog.Count == 0) r.Centered("NO EVENTS LOGGED", _th.Label);
            int fit = r.LinesLeft(0);
            for (int i = 0; i < _eventLog.Count && i < fit; i++)
                r.Line(_eventLog[i], i == 0 ? _th.Highlight : _th.Text);
            r.End();
        }

        // =============================================
        // SETUP / DIAGNOSTICS
        // =============================================
        void RenderSetup(ScreenConfig sc)
        {
            _th = sc.Th;
            int active, stale, lost;
            CountNodes(out active, out stale, out lost);

            _tableRows.Clear();
            _tableColors.Clear();
            SetupRow("NODE", $"{SelfName()} ({_self.Class})", _th.Highlight);
            SetupRow("ROLE", Dash(_cfg.Role), _th.Text);
            SetupRow("NODE ID", IGC.Me.ToString(), _th.Text);
            SetupRow("VERSION", SCRIPT_VERSION, _th.Text);
            SetupRow("TRUNKS", string.Join(",", _cfg.Trunks), _th.Text);
            SetupRow("MESH", $"{active} up / {stale} stale / {lost} lost", lost > 0 ? _th.Warn : _th.Text);
            SetupRow("PURGE", _cfg.PurgeMode + (_cfg.PurgeMode == "AUTO" ? $" after {_cfg.PurgeAfter}s" : "") + $" (timeout {_cfg.NodeTimeout}s)", _th.Text);
            SetupRow("EMCON", $"{(_emconActive ? "ACTIVE" : "CLEAR")} [{_cfg.EmconMode}]", _emconActive ? _th.Warn : _th.Text);
            SetupRow("COMSEC", _cfg.ComsecEnabled ? "ON" : "OFF", _th.Text);
            SetupRow("DROPPED", $"{_framesDropped} bad / {_daiDrops} DAI / {_foreignFrames} foreign", _framesDropped + _daiDrops > 0 ? _th.Warn : _th.Text);
            SetupRow("BLOCKS", $"{_allBlocks.Count} (ctrl {_controllers.Count}, sens {_sensors.Count}, AI {_offensiveAI.Count})", _th.Text);
            // How far each kind of detector reaches (sensor = farthest corner of its field)
            double sensor = 0, turret = 0;
            foreach (var s in _sensors)
                if (!Gone(s))
                    sensor = Math.Max(sensor, Math.Sqrt(Sq(Math.Max(s.LeftExtend, s.RightExtend)) + Sq(Math.Max(s.TopExtend, s.BottomExtend))
                                                        + Sq(Math.Max(s.FrontExtend, s.BackExtend))));
            foreach (var t in _turrets) if (!Gone(t)) turret = Math.Max(turret, t.Range);
            foreach (var t in _turretControllers) if (!Gone(t)) turret = Math.Max(turret, t.Range);
            SetupRow("DETECT", $"AI {(_offensiveAI.Count > 0 ? FormatDistance(_cfg.AiRange) : "-")} / sensor {(sensor > 0 ? FormatDistance(sensor) : "-")}"
                             + $" / turret {(turret > 0 ? FormatDistance(turret) : "-")}", _th.Text);
            SetupRow("SCREENS", $"{_dashboards.Count} view(s), {_alertScreens.Count} alert, {_logScreens.Count} log, {_threatScreens.Count} threat, {_navScreens.Count} nav", _th.Text);
            SetupRow("HOOKS", _hooks.Count.ToString(), _th.Text);
            // Last minute: average and peak run time, peak instructions, each with the step behind it
            string time, instr;
            PerfText(out time, out instr);
            SetupRow("RUN 1m", time, _th.Text);
            SetupRow("INSTR 1m", $"{instr}, draw {_lastDrawTicks} tick(s)", _th.Text);

            var warnings = new List<string>();
            if (_configError != "") warnings.Add("Custom Data error " + _configError);
            if (_cfg.ComsecEnabled && _cfg.ComsecKey == "") warnings.Add("COMSEC on with a blank key");
            if (_controllers.Count == 0) warnings.Add("No cockpit/remote: no gravity, mass or altitude");
            warnings.AddRange(_blockWarnings);
            warnings.AddRange(_cfgWarnings);
            warnings.AddRange(_screenWarnings);
            foreach (var view in _dashboards.Values) warnings.AddRange(view.Warnings);
            // A job bigger than a whole tick's budget is still drawn (alone), but it's a risk
            foreach (var j in _drawJobs)
            {
                int cost;
                if (_drawCost.TryGetValue(j.Key, out cost) && cost > DrawBudget(false))
                    warnings.Add($"{j.Name}: drawing uses {cost * 100 / Runtime.MaxInstructionCount}% of a tick. Use fewer columns or LCDs, or a smaller font");
            }
            // Grids on another script version: recompile them (older ones miss newer features)
            foreach (var node in _nodes.Values)
                if (!node.IsSelf && !node.Lost && node.Data != null && node.Data.Version != SCRIPT_VERSION)
                    warnings.Add($"{node.Name} runs v{Dash(node.Data.Version)}, this grid v{SCRIPT_VERSION}");

            // Warnings go below the "---" line in this screen's Custom Data, like the GPS lists, so the
            // screen stays short. Not when the Custom Data isn't the script's to write, or when this
            // block also holds a threat/nav board (which owns that space): then they're listed here
            bool below = sc.Writable && !_threatScreens.Concat(_navScreens).Any(x => x.Block == sc.Block);
            if (below)
            {
                var list = new StringBuilder(warnings.Count == 0 ? "NO WARNINGS\n" : $"WARNINGS: {warnings.Count}\n");
                for (int i = 0; i < warnings.Count; i++) list.Append(i + 1).Append(") ").Append(warnings[i]).Append('\n');
                WriteBelow(sc, list, list, new StringBuilder(), Now());
            }

            var r = new LCDRenderer(sc.Target, sc.FontSize, sc.Th);
            r.Begin();
            DrawTop(r, sc, "SETUP");
            DrawTable(r, new[] { "ITEM", "VALUE" }, below ? 1 : warnings.Count, sc.Padding);
            if (below)
            {
                if (r.LinesLeft(0) > 0)
                    r.Line(warnings.Count == 0 ? "NO WARNINGS" : $"[WARN] {warnings.Count}: see Custom Data", warnings.Count == 0 ? _th.Good : _th.Warn);
            }
            else
                foreach (var w in warnings)
                    if (r.LinesLeft(0) > 0) r.Line("[WARN] " + w, _th.Warn);
            r.End();
        }

        static double Sq(double v) { return v * v; }

        void SetupRow(string item, string value, Color color)
        {
            _tableRows.Add(new[] { item, value });
            _tableColors.Add(new[] { _th.Label, color });
        }
    }
}
