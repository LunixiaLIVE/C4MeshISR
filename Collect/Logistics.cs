using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    // =============================================
    // LOGISTICS (LOGSTAT): gas, cargo, ammo, jump
    // =============================================
    public partial class Program
    {
        List<MyInventoryItem> _items = new List<MyInventoryItem>();

        void CollectLogistics()
        {
            var t = _self;

            // ---- Hydrogen / Oxygen ----
            double h2 = 0, h2Max = 0, o2 = 0, o2Max = 0;
            foreach (var tank in _tanks)
            {
                if (Gone(tank) || !tank.IsWorking) continue;
                if (tank.BlockDefinition.SubtypeId.Contains("Hydrogen"))
                {
                    h2 += tank.FilledRatio * tank.Capacity;
                    h2Max += tank.Capacity;
                }
                else
                {
                    o2 += tank.FilledRatio * tank.Capacity;
                    o2Max += tank.Capacity;
                }
            }
            t.H2Pct = h2Max > 0 ? (float)(h2 / h2Max * 100) : -1;
            t.O2Pct = o2Max > 0 ? (float)(o2 / o2Max * 100) : -1;

            // ---- Cargo (containers only) ----
            double volume = 0, volumeMax = 0;
            foreach (var c in _cargo)
            {
                if (Gone(c)) continue;
                var inv = c.GetInventory(0);
                if (inv == null) continue;
                volume += (double)inv.CurrentVolume;
                volumeMax += (double)inv.MaxVolume;
            }
            t.CargoPct = volumeMax > 0 ? (float)(volume / volumeMax * 100) : -1;

            // ---- Ammo: total magazines/rounds loaded in weapons ----
            int ammo = 0;
            foreach (var w in _weapons)
            {
                if (Gone(w)) continue;
                var inv = w.GetInventory(0);
                if (inv == null) continue;
                _items.Clear();
                inv.GetItems(_items);
                foreach (var item in _items) ammo += item.Amount.ToIntSafe();
            }
            t.Ammo = ammo;

            // ---- Jump drives ----
            float jump = 0, jumpMax = 0;
            bool jumping = false, allReady = true;
            int drives = 0;
            foreach (var j in _jumpDrives)
            {
                if (Gone(j) || !j.IsFunctional) continue;
                drives++;
                jump += j.CurrentStoredPower;
                jumpMax += j.MaxStoredPower;
                if (j.Status == MyJumpDriveStatus.Jumping) jumping = true;
                if (j.Status != MyJumpDriveStatus.Ready) allReady = false;
            }
            t.JumpCount = drives;
            t.JumpPct = jumpMax > 0 ? jump / jumpMax * 100f : -1;
            t.JumpState = drives == 0 ? "" : jumping ? "JMP" : allReady ? "RDY" : "CHG";
        }
    }
}
