using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using VRage;
using VRage.Collections;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

namespace IngameScript
{
    // C4 Mesh ISR
    // Command, Control, Computers & Communication (C4) / Mesh /
    // Intelligence, Surveillance & Reconnaissance (ISR)
    // A Common Operating Picture (COP) script: every grid holds every grid's telemetry.
    //
    // Layout:
    //   Program.cs     core: constructor, Main, step scheduler, commands, status
    //   Core/          config (PB Custom Data), block cache, event log
    //   Data/          telemetry model (4W + SALUTE), wire format
    //   Collect/       one file per collector: IDENT, POWER, LOGI, HULL, COMBAT, ALERTS
    //   Network/       mesh protocol (GARP/AREQ/AREP/DATA), nodes, EMCON, COMSEC
    //   Display/       LCD renderer, dashboards, screens, formatting
    public partial class Program : MyGridProgram
    {
        const string SCRIPT_NAME = "C4MeshISR";
        const string SCRIPT_VERSION = "2.1.0";
        // Credit shown in the PB terminal; kept in the minified script. GPL-3.0: keep it in copies.
        const string SCRIPT_CREDIT = "by LunixiaLIVE  github.com/LunixiaLIVE/C4MeshISR";

        // Seconds since 2020-01-01 UTC. Used for every timer and timestamp in the script.
        static readonly DateTime T0 = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static uint Now() { return (uint)(DateTime.UtcNow - T0).TotalSeconds; }

        // This grid's own telemetry (also stored in _nodes under IGC.Me)
        TelemetryData _self = new TelemetryData();
        uint _startTime;

        // Step scheduler: one step per Update10 tick (6 per second), so each tick stays light
        readonly string[] _stepNames = { "IDENT", "POWER", "LOGI", "HULL", "COMBAT", "ALERT", "XMIT", "MESH", "RENDER" };
        int _step = 0;
        int _cycle = 0;

        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update10;
            _startTime = Now();

            // Sequence numbers start from the clock so they keep rising across recompiles
            _seq = (long)Now() * 1000;

            LoadConfig(true);
            RefreshBlocks();
            LoadStorage();
            AddSelfNode();
            Log(SelfName(), "SCRIPT START v" + SCRIPT_VERSION);
        }

        public void Save()
        {
            // Settings live in Custom Data and the mesh rebuilds itself on load,
            // so only the hull baselines and the EMCON restore list need saving.
            SaveStorage();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            bool timer = (updateSource & UpdateType.Update10) != 0;
            PerfStart(timer ? _stepNames[_step] : string.IsNullOrWhiteSpace(argument) ? "IGC" : "CMD");
            Run(argument, updateSource, timer);
            PerfEnd();
        }

        void Run(string argument, UpdateType updateSource, bool timer)
        {
            // Commands come from the terminal, toolbar buttons, timers or other scripts
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0
                && !string.IsNullOrWhiteSpace(argument))
                HandleCommand(argument);

            // Frames are read on every run (including IGC callbacks) so nothing waits a full cycle
            ProcessIncomingFrames();

            // Only the timer advances the step cycle
            if (!timer) return;

            switch (_step)
            {
                case 0: CollectIdent(); break;
                case 1: CollectPower(); break;
                case 2: CollectLogistics(); break;
                case 3: CollectHull(); break;
                case 4: CollectCombat(); UpdateEmcon(); break;
                case 5: EvaluateAlerts(); break;
                case 6: TransmitTelemetry(); break;
                case 7: MaintainNodes(); break;
                case 8: if (!RenderDisplays()) return; break;   // more screens next tick
            }

            _step = (_step + 1) % _stepNames.Length;
            if (_step == 0)
            {
                _cycle++;
                // Re-scan blocks and re-read Custom Data every few cycles (both are expensive)
                if (_cycle % _cfg.RefreshCycles == 0)
                {
                    LoadConfig(false);
                    RefreshBlocks();
                }
            }

            UpdateStatus();
        }

        // =============================================
        // COMMANDS
        // =============================================
        //   EMCON ON | OFF | AUTO   set emission control (saved to Custom Data)
        //   PURGE                   remove all LOST nodes now
        //   RELOAD                  re-read Custom Data, re-scan blocks, reset hull baselines
        //   RESET SCREENS|PB|ALL    settings back to defaults (run twice within 10 s to confirm)
        //   RESET IDS               restart the T/F GPS ID numbers (also confirmed)
        string _pendingReset = "";
        uint _pendingResetAt;

        void HandleCommand(string argument)
        {
            var args = argument.Trim().ToUpper().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (args.Length == 0) return;

            switch (args[0])
            {
                case "EMCON":
                    if (args.Length == 2 && (args[1] == "ON" || args[1] == "OFF" || args[1] == "AUTO"))
                    {
                        _cfg.EmconMode = args[1];
                        SaveConfigValue(SEC_EMCON, "Mode", args[1]);
                        Log(SelfName(), "EMCON MODE " + args[1]);
                        UpdateEmcon();
                    }
                    else Log(SelfName(), "USAGE: EMCON ON|OFF|AUTO");
                    break;

                case "PURGE":
                    PurgeLostNodes();
                    break;

                case "RELOAD":
                    LoadConfig(true);
                    RefreshBlocks();
                    ResetBaselines();
                    Log(SelfName(), "RELOADED (hull baseline reset)");
                    break;

                case "RESET":
                    string what = args.Length == 2 ? args[1] : "";
                    if (what != "SCREENS" && what != "PB" && what != "ALL" && what != "IDS")
                    {
                        Log(SelfName(), "USAGE: RESET SCREENS|PB|ALL|IDS");
                        break;
                    }
                    // First run arms it, a second run of the same command within 10 s does it
                    if (_pendingReset != what || Now() - _pendingResetAt > 10)
                    {
                        _pendingReset = what;
                        _pendingResetAt = Now();
                        Log(SelfName(), $"RUN 'RESET {what}' AGAIN WITHIN 10s TO CONFIRM");
                        break;
                    }
                    _pendingReset = "";
                    if (what == "IDS")
                    {
                        ResetIds();
                        break;
                    }
                    if (what != "SCREENS") ResetPB();
                    if (what != "PB") { RefreshBlocks(); ResetScreens(); }
                    break;

                default:
                    Log(SelfName(), "UNKNOWN CMD " + args[0]);
                    break;
            }
        }

        // =============================================
        // STATUS (programmable block screen + terminal)
        // =============================================
        readonly char[] _spinner = { '|', '/', '-', '\\' };
        int _spinIndex = 0;
        StringBuilder _status = new StringBuilder();

        void UpdateStatus()
        {
            int active, stale, lost;
            CountNodes(out active, out stale, out lost);

            _status.Clear();
            _status.AppendLine($"{SCRIPT_NAME} v{SCRIPT_VERSION}  [{_spinner[_spinIndex++ % _spinner.Length]}] {_stepNames[_step]}");
            _status.AppendLine(SCRIPT_CREDIT);
            _status.AppendLine($"{SelfName()}  {LocalTime():HH:mm:ss}");
            _status.AppendLine($"Nodes: {active} up / {stale} stale / {lost} lost");
            _status.AppendLine($"EMCON: {(_emconActive ? "ACTIVE" : "CLEAR")} [{_cfg.EmconMode}]  Purge: {_cfg.PurgeMode}");
            _status.AppendLine($"COMSEC: {(_cfg.ComsecEnabled ? "ON" : "OFF")}  Trunks: {string.Join(",", _cfg.Trunks)}");
            string time, instr;
            PerfText(out time, out instr);
            _status.AppendLine("Last min: " + time);
            _status.AppendLine("Instr: " + instr);
            if (_configError != "") _status.AppendLine("CONFIG ERROR: " + _configError);
            if (_pendingReset != "" && Now() - _pendingResetAt <= 10)
                _status.AppendLine($"CONFIRM: run 'RESET {_pendingReset}' again");

            string text = _status.ToString();
            Echo(text);
            var screen = Me.GetSurface(0);
            if (screen.ContentType != ContentType.TEXT_AND_IMAGE) screen.ContentType = ContentType.TEXT_AND_IMAGE;
            screen.WriteText(text);
        }

        DateTime LocalTime() { return DateTime.UtcNow.AddHours(_cfg.TimeOffset); }

        // Callsign if set, else grid name
        string SelfName()
        {
            return _cfg.Callsign != "" ? _cfg.Callsign : Me.CubeGrid.CustomName;
        }
    }
}
