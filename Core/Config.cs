using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // CONFIG (programmable block Custom Data)
    // =============================================
    // Every setting lives in this PB's Custom Data, in [C4 ...] sections.
    // Missing keys are written back with their defaults and a comment, so a fresh PB
    // fills its own Custom Data on the first run. Edit, then run "RELOAD" (or wait a few
    // seconds: Custom Data is re-read automatically when it changes).
    public partial class Program
    {
        public class Config
        {
            // Identity
            public string Callsign = "", Role = "";

            // Mesh
            public string[] Trunks = { "C4MeshISR" };
            public uint GarpInterval = 10, NodeTimeout = 60, PurgeAfter = 600;
            public string PurgeMode = "AUTO";

            // COMSEC (optional)
            public bool ComsecEnabled = false;
            public string ComsecKey = "", ComsecSalt = "C4MeshISR";
            public uint FrameMaxAge = 30;

            // EMCON
            public string EmconMode = "AUTO";
            public uint EmconClearDelay = 60;
            public string EmconBeacons = "OFF", EmconRadio = "DARK";
            public float EmconRange = 1500, FleetRange = 0;

            // Display
            public float TimeOffset = 0;
            public int RefreshCycles = 10;
            public string TagDashboard = "[C4-Main]", TagLogs = "[C4-Logs]", TagAlerts = "[C4-Alerts]", TagSetup = "[C4-Setup]", TagThreat = "[C4-Threat]", TagNav = "[C4-Nav]";

            // Blocks
            public string TagCombat = "[C4-Combat]", TagSensor = "[C4-Sensor]", TagHook = "[C4-Hook]", CombatSetup = "AUTO", SensorSetup = "AUTO";
            public int ScanInterval = 5;
            public float AiRange = 2500;

            // Alerts (percent)
            public float HullWarn = 75, HullCrit = 50;
            public float ThrustWarn = 75, ThrustCrit = 50;
            public float GyroWarn = 75, GyroCrit = 50;
            public float BatWarn = 20, BatCrit = 10;
            public float CargoWarn = 80, CargoCrit = 95;
            public float PowerWarn = 90, PowerCrit = 100;
            public float H2Warn = 20, H2Crit = 10;
            public float O2Warn = 20, O2Crit = 10;
        }

        const string SEC_ID = "C4 Identity", SEC_MESH = "C4 Mesh", SEC_COMSEC = "C4 COMSEC", SEC_EMCON = "C4 EMCON",
                     SEC_DISPLAY = "C4 Display", SEC_BLOCKS = "C4 Blocks", SEC_ALERTS = "C4 Alerts";

        Config _cfg = new Config();
        MyIni _ini = new MyIni();
        string _lastCustomData = null;
        string _configError = "";
        bool _iniDirty;

        // The readers below work on _cur (the PB's Custom Data, or a screen's) and report
        // values they couldn't use to _warnOut, prefixed with _where
        MyIni _cur;
        List<string> _warnOut;
        string _where;
        List<string> _cfgWarnings = new List<string>();

        // force = read even if Custom Data hasn't changed since last time
        void LoadConfig(bool force)
        {
            string data = Me.CustomData;
            if (!force && data == _lastCustomData) return;
            _lastCustomData = data;

            _ini.Clear();
            MyIniParseResult result;
            if (!_ini.TryParse(data, out result))
            {
                // Keep running on the previous settings rather than resetting them
                _configError = $"line {result.LineNo}: {result.Error}";
                Log(SelfName(), "CONFIG ERROR " + _configError);
                return;
            }
            _configError = "";
            _iniDirty = false;
            _cur = _ini;
            _warnOut = _cfgWarnings;
            _where = "PB";
            _cfgWarnings.Clear();

            var c = new Config();
            var d = new Config();   // defaults

            c.Callsign = Str(SEC_ID, "Callsign", d.Callsign, "Display name. Blank = grid name");
            c.Role = Str(SEC_ID, "Role", d.Role, "e.g. HQ, MINER, FIGHTER");

            c.Trunks = List(SEC_MESH, "Trunks", d.Trunks, "Mesh channels, comma list");
            c.GarpInterval = UInt(SEC_MESH, "GarpInterval", d.GarpInterval, "Seconds between announcements");
            c.NodeTimeout = UInt(SEC_MESH, "NodeTimeout", d.NodeTimeout, "Seconds of silence until LOST");
            c.PurgeMode = Choice(SEC_MESH, "PurgeMode", d.PurgeMode, new[] { "AUTO", "MANUAL" }, "AUTO = remove LOST grids after PurgeAfter, MANUAL = keep until PURGE");
            c.PurgeAfter = UInt(SEC_MESH, "PurgeAfter", d.PurgeAfter, "AUTO: seconds a LOST grid and its last position stay, 0 = at once");

            c.ComsecEnabled = Bool(SEC_COMSEC, "Enabled", d.ComsecEnabled, "Encrypt traffic: true/false");
            c.ComsecKey = Str(SEC_COMSEC, "Key", d.ComsecKey, "Same on every grid");
            c.ComsecSalt = Str(SEC_COMSEC, "Salt", d.ComsecSalt, "Same on every grid");
            c.FrameMaxAge = UInt(SEC_COMSEC, "FrameMaxAge", d.FrameMaxAge, "Max message age, seconds");

            c.EmconMode = Choice(SEC_EMCON, "Mode", d.EmconMode, new[] { "AUTO", "ON", "OFF" }, "AUTO, ON or OFF");
            c.EmconClearDelay = UInt(SEC_EMCON, "ClearDelay", d.EmconClearDelay, "Seconds with no enemy before AUTO lifts");
            c.EmconBeacons = Choice(SEC_EMCON, "Beacons", d.EmconBeacons, new[] { "OFF", "KEEP" }, "During EMCON: OFF = switch beacons off, KEEP = leave on");
            c.EmconRadio = Choice(SEC_EMCON, "Radio", d.EmconRadio, new[] { "DARK", "SHRINK", "KEEP" }, "During EMCON: DARK = broadcast off (lasers carry the mesh), SHRINK = just reach friendly grids, KEEP");
            c.EmconRange = Math.Max(1, Float(SEC_EMCON, "Range", d.EmconRange, "SHRINK range, m, with a laser link up or no grids known"));
            c.FleetRange = Math.Max(0, Float(SEC_EMCON, "FleetRange", d.FleetRange, "Also go quiet for a friendly grid's contact within this many m, 0 = off"));

            c.TimeOffset = Float(SEC_DISPLAY, "TimeOffset", d.TimeOffset, "Hours from UTC");
            c.RefreshCycles = Math.Max(1, Int(SEC_DISPLAY, "RefreshCycles", d.RefreshCycles, "Re-scan blocks every N x 1.5 s"));
            c.TagDashboard = Str(SEC_DISPLAY, "TagDashboard", d.TagDashboard, "Screen tags: in a block's name or Custom Data");
            c.TagAlerts = Str(SEC_DISPLAY, "TagAlerts", d.TagAlerts, null);
            c.TagLogs = Str(SEC_DISPLAY, "TagLogs", d.TagLogs, null);
            c.TagSetup = Str(SEC_DISPLAY, "TagSetup", d.TagSetup, null);
            c.TagThreat = Str(SEC_DISPLAY, "TagThreat", d.TagThreat, null);
            c.TagNav = Str(SEC_DISPLAY, "TagNav", d.TagNav, null);

            c.TagCombat = Str(SEC_BLOCKS, "TagCombat", d.TagCombat, "Name tag: AI Offensive blocks");
            c.TagSensor = Str(SEC_BLOCKS, "TagSensor", d.TagSensor, "Name tag: sensors");
            c.TagHook = Str(SEC_BLOCKS, "TagHook", d.TagHook, "Timer tag, name or Custom Data: triggered when EMCON starts or lifts");
            c.CombatSetup = Choice(SEC_BLOCKS, "CombatSetup", d.CombatSetup, new[] { "AUTO", "MANUAL" }, "AUTO = script sets up tagged AI blocks, MANUAL = hands off");
            c.ScanInterval = Math.Max(1, Int(SEC_BLOCKS, "ScanInterval", d.ScanInterval, "Offensive AI search interval, seconds"));
            c.AiRange = Float(SEC_BLOCKS, "AiRange", d.AiRange, "AI Offensive search range, m (game default 2500)");
            c.SensorSetup = Choice(SEC_BLOCKS, "SensorSetup", d.SensorSetup, new[] { "AUTO", "MANUAL" }, "AUTO = script sets up tagged sensors, MANUAL = hands off");

            c.HullWarn = Float(SEC_ALERTS, "HullWarn", d.HullWarn, "Percent. Alert at or below");
            c.HullCrit = Float(SEC_ALERTS, "HullCrit", d.HullCrit, null);
            c.ThrustWarn = Float(SEC_ALERTS, "ThrustWarn", d.ThrustWarn, null);
            c.ThrustCrit = Float(SEC_ALERTS, "ThrustCrit", d.ThrustCrit, null);
            c.GyroWarn = Float(SEC_ALERTS, "GyroWarn", d.GyroWarn, null);
            c.GyroCrit = Float(SEC_ALERTS, "GyroCrit", d.GyroCrit, null);
            c.BatWarn = Float(SEC_ALERTS, "BatteryWarn", d.BatWarn, null);
            c.BatCrit = Float(SEC_ALERTS, "BatteryCrit", d.BatCrit, null);
            c.H2Warn = Float(SEC_ALERTS, "H2Warn", d.H2Warn, null);
            c.H2Crit = Float(SEC_ALERTS, "H2Crit", d.H2Crit, null);
            c.O2Warn = Float(SEC_ALERTS, "O2Warn", d.O2Warn, null);
            c.O2Crit = Float(SEC_ALERTS, "O2Crit", d.O2Crit, null);
            c.CargoWarn = Float(SEC_ALERTS, "CargoWarn", d.CargoWarn, "Percent. Alert at or above");
            c.CargoCrit = Float(SEC_ALERTS, "CargoCrit", d.CargoCrit, null);
            c.PowerWarn = Float(SEC_ALERTS, "PowerWarn", d.PowerWarn, null);
            c.PowerCrit = Float(SEC_ALERTS, "PowerCrit", d.PowerCrit, null);

            ApplyConfig(c);

            if (_iniDirty)
            {
                Me.CustomData = _ini.ToString();
                _lastCustomData = Me.CustomData;
            }
        }

        // Changes one value (used by commands) and writes Custom Data back
        void SaveConfigValue(string section, string key, string value)
        {
            _ini.Set(section, key, value);
            Me.CustomData = _ini.ToString();
            _lastCustomData = Me.CustomData;
        }

        // ---- Readers: return the stored value, or write the default (with its comment) if missing ----

        // Writes a missing key with its comment. During a RESET, a value saved in _keep is
        // written instead of the default, and is then read like any value the user typed.
        bool Missing(string section, string key, string value, string comment)
        {
            if (_cur.ContainsKey(section, key)) return false;
            string kept;
            bool isKept = _keep.TryGetValue(section + "/" + key, out kept);
            _cur.Set(section, key, isKept ? kept : value);
            if (comment != null) _cur.SetComment(section, key, comment);
            _iniDirty = true;
            return !isKept;
        }

        // =============================================
        // RESET (back to defaults)
        // =============================================
        // RESET PB keeps what holds this grid in the mesh; RESET SCREENS keeps where each
        // screen sits. Everything else goes back to its default.
        Dictionary<string, string> _keep = new Dictionary<string, string>();
        static readonly string[] KeepPB = { SEC_ID + "/Callsign", SEC_ID + "/Role", SEC_MESH + "/Trunks",
                                            SEC_COMSEC + "/Enabled", SEC_COMSEC + "/Key", SEC_COMSEC + "/Salt" };
        static readonly string[] KeepScreen = { "Surface", "View", "Index", "Page" };
        bool _resetScreens;
        int _resetCount;

        void ResetPB()
        {
            var ini = new MyIni();
            MyIniParseResult result;
            if (!ini.TryParse(Me.CustomData, out result))
            {
                Log(SelfName(), $"RESET PB FAILED: fix Custom Data line {result.LineNo} first");
                return;
            }
            _keep.Clear();
            foreach (var k in KeepPB)
            {
                var parts = k.Split('/');
                if (ini.ContainsKey(parts[0], parts[1])) _keep[k] = ini.Get(parts[0], parts[1]).ToString();
            }
            foreach (var sec in new[] { SEC_ID, SEC_MESH, SEC_COMSEC, SEC_EMCON, SEC_DISPLAY, SEC_BLOCKS, SEC_ALERTS })
                WipeSection(ini, sec);   // other scripts' sections stay
            Me.CustomData = ini.ToString();
            LoadConfig(true);
            _keep.Clear();
            Log(SelfName(), "RESET PB (kept callsign, role, trunks, COMSEC)");
        }

        // MyIni.DeleteSection leaves the keys readable (just not written out), so delete them first
        static void WipeSection(MyIni ini, string section)
        {
            var keys = new List<MyIniKey>();
            ini.GetKeys(section, keys);
            foreach (var k in keys) ini.Delete(k);
            ini.DeleteSection(section);
        }

        void ResetScreens()
        {
            _resetScreens = true;
            _resetCount = 0;
            RefreshDisplays();
            _resetScreens = false;
            _keep.Clear();
            Log(SelfName(), $"RESET SCREENS: {_resetCount} screen(s)");
        }

        // Called by RefreshDisplays for each C4 section found during a RESET
        void ResetSection(string section)
        {
            foreach (var key in KeepScreen)
                if (_screenIni.ContainsKey(section, key)) _keep[section + "/" + key] = _screenIni.Get(section, key).ToString();
            WipeSection(_screenIni, section);
            // Re-parse so the section is rebuilt in normal key order (MyIni reverses it otherwise)
            string text = _screenIni.ToString();
            _screenIni.Clear();
            _screenIni.TryParse(text);
            _iniDirty = true;
            _resetCount++;
        }

        // Shown on the setup screen: the value was ignored and the default is in use
        void Bad(string key, string def)
        {
            _warnOut.Add($"{_where}: {key} not valid, using {(def == "" ? "blank" : def)}");
        }

        string Str(string section, string key, string def, string comment)
        {
            if (Missing(section, key, def, comment)) return def;
            return _cur.Get(section, key).ToString(def).Trim();
        }

        string Choice(string section, string key, string def, string[] allowed, string comment)
        {
            string value = Str(section, key, def, comment).ToUpper();
            if (Array.IndexOf(allowed, value) >= 0) return value;
            Bad(key, def);
            return def;
        }

        string[] List(string section, string key, string[] def, string comment)
        {
            string raw = Str(section, key, string.Join(",", def), comment);
            var list = new List<string>();
            foreach (var part in raw.Split(','))
                if (part.Trim() != "") list.Add(part.Trim());
            return list.Count > 0 ? list.ToArray() : def;
        }

        bool Bool(string section, string key, bool def, string comment)
        {
            bool v;
            if (Missing(section, key, def ? "true" : "false", comment)) return def;
            if (_cur.Get(section, key).TryGetBoolean(out v)) return v;
            Bad(key, def ? "true" : "false");
            return def;
        }

        int Int(string section, string key, int def, string comment)
        {
            int v;
            if (Missing(section, key, def.ToString(), comment)) return def;
            if (_cur.Get(section, key).TryGetInt32(out v)) return v;
            Bad(key, def.ToString());
            return def;
        }

        uint UInt(string section, string key, uint def, string comment)
        {
            return (uint)Math.Max(0, Int(section, key, (int)def, comment));
        }

        float Float(string section, string key, float def, string comment)
        {
            float v;
            string text = def.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (Missing(section, key, text, comment)) return def;
            if (_cur.Get(section, key).TryGetSingle(out v)) return v;
            Bad(key, text);
            return def;
        }

        // "R,G,B" (0-255). Blank = def (the theme's color).
        Color Col(string section, string key, Color def, string comment)
        {
            string raw = Str(section, key, "", comment);
            if (raw == "") return def;
            var parts = raw.Split(',');
            int r, g, b;
            if (parts.Length == 3 && int.TryParse(parts[0], out r) && int.TryParse(parts[1], out g) && int.TryParse(parts[2], out b))
                return new Color(r, g, b);
            Bad(key, "theme color");
            return def;
        }
    }
}
