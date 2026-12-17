using System.Collections.Generic;

namespace IngameScript
{
    // =============================================
    // ALERTS
    // =============================================
    // Each grid judges ITSELF against its own thresholds (a miner and a hauler can want
    // different cargo limits) and sends the result in its telemetry. Every grid in the mesh
    // therefore shows the same alerts. When a node's alert list changes, each grid logs it.
    public partial class Program
    {
        void EvaluateAlerts()
        {
            var t = _self;
            var list = new List<AlertItem>();

            // Combat first: it matters most
            if (t.Combat.Engaging) list.Add(new AlertItem { Code = "ENGG", Severity = 2, Value = t.Combat.Ships + t.Combat.Players });
            else if (t.Combat.Detected) list.Add(new AlertItem { Code = "ENMY", Severity = 1, Value = t.Combat.Ships + t.Combat.Players });

            Low(list, "HULL", t.HullPct, _cfg.HullWarn, _cfg.HullCrit);
            if (t.ThrustAll > 0) Low(list, "THR", t.ThrustOK * 100f / t.ThrustAll, _cfg.ThrustWarn, _cfg.ThrustCrit);
            if (t.GyroAll > 0) Low(list, "GYR", t.GyroOK * 100f / t.GyroAll, _cfg.GyroWarn, _cfg.GyroCrit);
            Low(list, "BAT", t.BatPct, _cfg.BatWarn, _cfg.BatCrit);
            Low(list, "H2", t.H2Pct, _cfg.H2Warn, _cfg.H2Crit);
            Low(list, "O2", t.O2Pct, _cfg.O2Warn, _cfg.O2Crit);
            High(list, "CGO", t.CargoPct, _cfg.CargoWarn, _cfg.CargoCrit);
            High(list, "PWR", t.LoadPct, _cfg.PowerWarn, _cfg.PowerCrit);

            t.Alerts = list;
            CompareAlerts(SelfName(), _selfPrevAlerts, list);
            _selfPrevAlerts = list;
        }

        List<AlertItem> _selfPrevAlerts = new List<AlertItem>();

        // value < 0 means "has none of this": no alert
        static void Low(List<AlertItem> list, string code, float value, float warn, float crit)
        {
            if (value < 0) return;
            if (value <= crit) list.Add(new AlertItem { Code = code, Severity = 2, Value = value });
            else if (value <= warn) list.Add(new AlertItem { Code = code, Severity = 1, Value = value });
        }

        static void High(List<AlertItem> list, string code, float value, float warn, float crit)
        {
            if (value < 0) return;
            if (value >= crit) list.Add(new AlertItem { Code = code, Severity = 2, Value = value });
            else if (value >= warn) list.Add(new AlertItem { Code = code, Severity = 1, Value = value });
        }

        // Logs alerts that appeared, changed severity, or cleared
        void CompareAlerts(string who, List<AlertItem> before, List<AlertItem> after)
        {
            foreach (var a in after)
            {
                var old = FindAlert(before, a.Code);
                if (old == null || old.Severity != a.Severity)
                    Log(who, $"{(a.Severity == 2 ? "CRIT" : "WARN")} {AlertName(a.Code)} {AlertValue(a)}");
            }
            foreach (var b in before)
                if (FindAlert(after, b.Code) == null)
                    Log(who, $"CLEAR {AlertName(b.Code)}");
        }

        static AlertItem FindAlert(List<AlertItem> list, string code)
        {
            foreach (var a in list) if (a.Code == code) return a;
            return null;
        }

        static string AlertName(string code)
        {
            switch (code)
            {
                case "ENGG": return "ENGAGING";
                case "ENMY": return "ENEMY";
                case "HULL": return "HULL";
                case "THR": return "THRUST";
                case "GYR": return "GYRO";
                case "BAT": return "BATTERY";
                case "H2": return "HYDROGEN";
                case "O2": return "OXYGEN";
                case "CGO": return "CARGO";
                case "PWR": return "POWER";
                case "LOST": return "NODE LOST";
                default: return code;
            }
        }

        // Combat alerts carry a contact count, the rest a percent
        static string AlertValue(AlertItem a)
        {
            if (a.Code == "ENGG" || a.Code == "ENMY") return a.Value > 0 ? a.Value.ToString("0") + " CT" : "? CT";
            if (a.Code == "LOST") return "";
            return a.Value.ToString("0") + "%";
        }
    }
}
