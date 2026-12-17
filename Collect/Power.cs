using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;

namespace IngameScript
{
    // =============================================
    // POWER
    // =============================================
    public partial class Program
    {
        void CollectPower()
        {
            var t = _self;
            float output = 0, max = 0, stored = 0, storedMax = 0, renew = 0, renewMax = 0;
            int batteries = 0, charging = 0, discharging = 0;

            foreach (var p in _producers)
            {
                if (Gone(p) || !p.IsWorking) continue;
                output += p.CurrentOutput;
                max += p.MaxOutput;

                var battery = p as IMyBatteryBlock;
                if (battery != null)
                {
                    batteries++;
                    stored += battery.CurrentStoredPower;
                    storedMax += battery.MaxStoredPower;
                    if (battery.IsCharging) charging++;
                    else if (battery.CurrentOutput > 0) discharging++;
                }
                else if (p is IMySolarPanel || p is IMyWindTurbine)
                {
                    renew += p.CurrentOutput;
                    renewMax += p.MaxOutput;
                }
            }

            t.PowerOut = output;
            t.PowerMax = max;
            t.BatCount = batteries;
            t.BatStored = batteries > 0 ? stored : -1;
            t.BatMax = batteries > 0 ? storedMax : -1;
            t.BatState = batteries == 0 ? ""
                : charging > 0 && discharging > 0 ? "MIX"
                : charging > 0 ? "CHG"
                : discharging > 0 ? "DIS" : "IDLE";
            t.RenewOut = renew;
            t.RenewMax = renewMax;
        }
    }
}
