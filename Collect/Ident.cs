using Sandbox.ModAPI.Ingame;
using System;
using VRage.Game;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // IDENT: Who / What / Where / When
    // =============================================
    public partial class Program
    {
        Vector3D _lastPosition = Vector3D.Zero;

        void CollectIdent()
        {
            var t = _self;
            var grid = Me.CubeGrid;

            // ---- WHO ----
            t.Callsign = _cfg.Callsign;
            t.GridName = grid.CustomName;
            t.Faction = Me.GetOwnerFactionTag();
            t.Role = _cfg.Role;

            // ---- WHAT ----
            t.Class = grid.IsStatic ? "STA" : grid.GridSizeEnum == MyCubeSize.Large ? "LG" : "SG";
            Vector3I blocks = grid.Max - grid.Min + Vector3I.One;
            t.Size = Math.Max(blocks.X, Math.Max(blocks.Y, blocks.Z)) * grid.GridSize;
            t.Version = SCRIPT_VERSION;

            // ---- WHERE ----
            Vector3D position = Me.GetPosition();
            t.Position = position;

            IMyShipController controller = FirstWorkingController();
            if (controller != null)
            {
                t.Velocity = controller.GetShipVelocities().LinearVelocity;
                t.Mass = controller.CalculateShipMass().TotalMass;
                double altitude;
                t.Altitude = controller.TryGetPlanetElevation(MyPlanetElevation.Surface, out altitude) ? altitude : -1;
            }
            else
            {
                // No controller: estimate velocity from how far the PB moved since the last cycle
                double dt = _stepNames.Length * Runtime.TimeSinceLastRun.TotalSeconds;
                t.Velocity = grid.IsStatic || dt <= 0 || _lastPosition == Vector3D.Zero
                    ? Vector3D.Zero
                    : (position - _lastPosition) / dt;
                t.Mass = 0;
                t.Altitude = -1;
            }
            _lastPosition = position;

            // 2 YES = someone in control (seated / remote), 1 PROX = own or faction player near a
            // tagged sensor (from the last COMBAT step), 0 NO = nobody detected
            t.Crew = _friendlyNear ? 1 : 0;
            foreach (var c in _controllers)
                if (!Gone(c) && c.IsUnderControl) { t.Crew = 2; break; }

            t.Gravity = GetGravityStatus();
            t.Posture = GetPosture(controller, t.Velocity.Length());

            // Ships report the grid they're docked to; the DOCK column matches it to a callsign.
            // Stations don't: they'd only name one of the ships docked to them.
            t.GridId = grid.EntityId;
            t.DockedTo = 0;
            if (!grid.IsStatic)
                foreach (var c in _connectors)
                    if (!Gone(c) && c.Status == MyShipConnectorStatus.Connected && c.OtherConnector != null)
                    {
                        t.DockedTo = c.OtherConnector.CubeGrid.EntityId;
                        break;
                    }

            // ---- WHEN ----
            t.SentAt = Now();
            t.Uptime = Now() - _startTime;

            // ---- COMMS ----
            t.Radios = 0;
            t.RadioRange = 0;
            foreach (var r in _radios)
            {
                if (Gone(r) || !r.IsWorking) continue;
                t.Radios++;
                if (r.EnableBroadcasting && r.Radius > t.RadioRange) t.RadioRange = r.Radius;
            }
            t.Lasers = 0;
            foreach (var l in _lasers)
                if (!Gone(l) && l.IsWorking) t.Lasers++;
        }

        IMyShipController FirstWorkingController()
        {
            foreach (var c in _controllers)
                if (!Gone(c) && c.IsFunctional) return c;
            return null;
        }

        // STAT = station, DOCK = connector locked, LAND = landing gear / magplate locked,
        // PARK = handbrake on and still, HOLD = still, UWAY = moving
        string GetPosture(IMyShipController controller, double speed)
        {
            if (Me.CubeGrid.IsStatic) return "STAT";
            foreach (var c in _connectors)
                if (!Gone(c) && c.Status == MyShipConnectorStatus.Connected) return "DOCK";
            foreach (var g in _landingGear)
                if (!Gone(g) && g.IsLocked) return "LAND";
            if (speed < 0.1)
                return controller != null && controller.HandBrake ? "PARK" : "HOLD";
            return "UWAY";
        }

        // Always 5 characters:
        //   "0.98N" natural gravity (highest reading). Wins over any artificial.
        //   "1.00A" artificial gravity only (highest reading), no natural anywhere.
        //   "ZEROG" sensors work, but no gravity of either kind.
        //   "INOP " sensors exist, but none are working (all damaged).
        //   "UNKWN" no sensors on this ship at all.
        string GetGravityStatus()
        {
            if (_controllers.Count == 0) return "UNKWN";

            const double G = 9.81;       // 1 g in m/s²
            const double MIN = 0.005;    // in g: anything that would round to 0.00 counts as none

            double maxNatural = 0, maxArtificial = 0;
            bool anyWorking = false;

            // Pass 1: natural gravity. Any reading at all means "near a planet".
            foreach (var sensor in _controllers)
            {
                if (Gone(sensor) || !sensor.IsFunctional) continue;
                anyWorking = true;
                double n = sensor.GetNaturalGravity().Length() / G;
                if (n > maxNatural) maxNatural = n;
            }

            if (!anyWorking) return "INOP ";
            if (maxNatural >= MIN) return FormatG(maxNatural, 'N');   // skip artificial entirely

            // Pass 2: artificial gravity, only reached when there's no natural gravity.
            foreach (var sensor in _controllers)
            {
                if (Gone(sensor) || !sensor.IsFunctional) continue;
                double a = sensor.GetArtificialGravity().Length() / G;
                if (a > maxArtificial) maxArtificial = a;
            }

            if (maxArtificial >= MIN) return FormatG(maxArtificial, 'A');
            return "ZEROG";
        }

        // "0.00" + source letter; caps at 9.99 so it never grows past 5 characters
        static string FormatG(double g, char source)
        {
            if (g > 9.99) g = 9.99;
            return g.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + source;
        }
    }
}
