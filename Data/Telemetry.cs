using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // TELEMETRY MODEL
    // =============================================
    // Raw values only. Formatting happens on the display side, so every grid can show
    // the same data its own way, and alerts can compare numbers directly.
    // -1 means "this grid has none of that" (no tanks, no batteries...).
    public partial class Program
    {
        public class TelemetryData
        {
            // ---- WHO ----
            public string Callsign = "", GridName = "", Faction = "", Role = "";
            public int Crew;   // 0 NO, 1 PROX, 2 YES

            // ---- WHAT ----
            public string Class = "";            // STA = station, LG = large ship, SG = small ship
            public float Mass, Size;             // kg, longest dimension in meters
            public string Version = "";

            // ---- WHERE ----
            public Vector3D Position, Velocity;
            public string Gravity = "UNKWN";     // always 5 chars: 0.98N, 1.00A, ZEROG, INOP , UNKWN
            public double Altitude = -1;         // meters above surface, -1 = not near a planet
            public string Posture = "";          // STAT, DOCK, LAND, PARK, HOLD, UWAY
            public long GridId, DockedTo;        // this grid's entity ID; grid its connector is locked to, 0 = none

            // ---- WHEN ----
            public uint SentAt, Uptime;          // Now() seconds; seconds since script start

            // ---- COMMS ----
            public int Radios, Lasers;           // working antennas of each type
            public float RadioRange;             // largest broadcasting radio radius, meters

            // ---- POWER ----
            public float PowerOut, PowerMax;     // MW being drawn / MW available
            public float BatStored = -1, BatMax = -1;   // MWh
            public int BatCount;
            public string BatState = "";         // CHG, DIS, MIX, IDLE
            public float RenewOut, RenewMax;     // MW (solar + wind)

            // ---- LOGISTICS ----
            public float H2Pct = -1, O2Pct = -1, CargoPct = -1, JumpPct = -1;
            public int Ammo, JumpCount;
            public string JumpState = "";        // RDY, CHG, JMP

            // ---- HULL ----
            public float HullPct = -1;           // working blocks / all blocks
            public int ThrustOK, ThrustAll, GyroOK, GyroAll;

            // ---- COMBAT (SALUTE) ----
            public CombatData Combat = new CombatData();

            // ---- ALERTS raised by this grid, against its own thresholds ----
            public List<AlertItem> Alerts = new List<AlertItem>();

            public float LoadPct { get { return PowerMax > 0 ? PowerOut / PowerMax * 100f : -1; } }
            public float BatPct { get { return BatMax > 0 ? BatStored / BatMax * 100f : -1; } }
            public string Name { get { return Callsign != "" ? Callsign : GridName; } }

            public override string ToString()
            {
                var w = new WireWriter('|');
                w.S(Callsign).S(GridName).S(Faction).S(Role).I(Crew)
                 .S(Class).F(Mass).F(Size).S(Version)
                 .V(Position).V(Velocity).S(Gravity).F(Altitude).S(Posture)
                 .I(SentAt).I(Uptime)
                 .I(Radios).I(Lasers).F(RadioRange)
                 .F(PowerOut).F(PowerMax).F(BatStored).F(BatMax).I(BatCount).S(BatState).F(RenewOut).F(RenewMax)
                 .F(H2Pct).F(O2Pct).F(CargoPct).F(JumpPct).I(Ammo).I(JumpCount).S(JumpState)
                 .F(HullPct).I(ThrustOK).I(ThrustAll).I(GyroOK).I(GyroAll)
                 .Raw(Combat.ToString())
                 .Raw(AlertItem.Join(Alerts))
                 .I(GridId).I(DockedTo);
                return w.ToString();
            }

            public static TelemetryData FromString(string data)
            {
                var r = new WireReader(data, '|');
                var t = new TelemetryData();
                t.Callsign = r.S(); t.GridName = r.S(); t.Faction = r.S(); t.Role = r.S(); t.Crew = (int)r.I();
                t.Class = r.S(); t.Mass = r.Fl(); t.Size = r.Fl(); t.Version = r.S();
                t.Position = r.V(); t.Velocity = r.V(); t.Gravity = r.S(); t.Altitude = r.F(); t.Posture = r.S();
                t.SentAt = r.U(); t.Uptime = r.U();
                t.Radios = r.In(); t.Lasers = r.In(); t.RadioRange = r.Fl();
                t.PowerOut = r.Fl(); t.PowerMax = r.Fl(); t.BatStored = r.Fl(); t.BatMax = r.Fl(); t.BatCount = r.In(); t.BatState = r.S(); t.RenewOut = r.Fl(); t.RenewMax = r.Fl();
                t.H2Pct = r.Fl(); t.O2Pct = r.Fl(); t.CargoPct = r.Fl(); t.JumpPct = r.Fl(); t.Ammo = r.In(); t.JumpCount = r.In(); t.JumpState = r.S();
                t.HullPct = r.Fl(); t.ThrustOK = r.In(); t.ThrustAll = r.In(); t.GyroOK = r.In(); t.GyroAll = r.In();
                t.Combat = CombatData.FromString(r.Raw());
                t.Alerts = AlertItem.Split(r.Raw());
                t.GridId = r.I(); t.DockedTo = r.I();
                return t;
            }
        }

        // SALUTE: Size, Activity, Location, Unit, Time, Equipment
        public class CombatData
        {
            public int Ships, Players;           // S: hostile grids / hostile characters in range
            public bool Detected, Engaging;      // A: something hostile seen / turrets firing on it
            public Vector3D Position;            // L: nearest hostile contact
            public double Distance = -1;         //    meters, -1 = no position known
            public double Within;                //    no position, but within this many meters (AI block range)
            public string Contact = "";          // U: name of the nearest contact (as sensors report it)
            public uint LastSeen;                // T: Now() when last detected, 0 = never
            public string Type = "";             // E: LG, SG, PLR
            public long ContactId;               //    its entity ID (sensor/turret), 0 = unknown

            public override string ToString()
            {
                return new WireWriter('~').I(Ships).I(Players).B(Detected).B(Engaging)
                    .V(Position).F(Distance).S(Contact).I(LastSeen).S(Type).F(Within).I(ContactId).ToString();
            }

            public static CombatData FromString(string data)
            {
                var r = new WireReader(data, '~');
                var c = new CombatData();
                c.Ships = r.In(); c.Players = r.In(); c.Detected = r.B(); c.Engaging = r.B();
                c.Position = r.V(); c.Distance = r.F(); c.Contact = r.S(); c.LastSeen = r.U(); c.Type = r.S(); c.Within = r.F(); c.ContactId = r.I();
                return c;
            }
        }

        // One active alert: code (HULL, BAT, ENMY...), severity (1 = warning, 2 = critical), value
        public class AlertItem
        {
            public string Code;
            public int Severity;
            public float Value;

            public static string Join(List<AlertItem> list)
            {
                var items = new List<string>();
                foreach (var a in list) items.Add(a.Code + ":" + a.Severity + ":" + Wire.F(a.Value));
                return string.Join(";", items);
            }

            public static List<AlertItem> Split(string data)
            {
                var list = new List<AlertItem>();
                if (string.IsNullOrEmpty(data)) return list;
                foreach (var item in data.Split(';'))
                {
                    var p = item.Split(':');
                    if (p.Length < 3) continue;
                    int sev;
                    int.TryParse(p[1], out sev);
                    list.Add(new AlertItem { Code = p[0], Severity = sev, Value = (float)Wire.D(p[2]) });
                }
                return list;
            }
        }
    }
}
