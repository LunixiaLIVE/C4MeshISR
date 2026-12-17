using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System.Collections.Generic;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    // =============================================
    // BLOCK CACHE
    // =============================================
    // One scan of the grid sorts every block into typed lists. Collectors read these
    // lists instead of scanning for themselves (scanning is the most expensive call a
    // script makes). Only blocks on THIS ship are included: rotor/piston subgrids yes,
    // grids docked by connector no.
    public partial class Program
    {
        List<IMyTerminalBlock> _allBlocks = new List<IMyTerminalBlock>();

        List<IMyShipController> _controllers = new List<IMyShipController>();   // also the gravity sensors
        List<IMyPowerProducer> _producers = new List<IMyPowerProducer>();
        List<IMyGasTank> _tanks = new List<IMyGasTank>();
        List<IMyJumpDrive> _jumpDrives = new List<IMyJumpDrive>();
        List<IMyCargoContainer> _cargo = new List<IMyCargoContainer>();
        List<IMyUserControllableGun> _weapons = new List<IMyUserControllableGun>();
        List<IMyLargeTurretBase> _turrets = new List<IMyLargeTurretBase>();
        List<IMyTurretControlBlock> _turretControllers = new List<IMyTurretControlBlock>();   // custom turrets
        List<IMyThrust> _thrusters = new List<IMyThrust>();
        List<IMyGyro> _gyros = new List<IMyGyro>();
        List<IMyShipConnector> _connectors = new List<IMyShipConnector>();
        List<IMyLandingGear> _landingGear = new List<IMyLandingGear>();
        List<IMyRadioAntenna> _radios = new List<IMyRadioAntenna>();
        List<IMyBeacon> _beacons = new List<IMyBeacon>();
        List<IMyLaserAntenna> _lasers = new List<IMyLaserAntenna>();
        List<IMySensorBlock> _sensors = new List<IMySensorBlock>();               // tagged only
        List<IMyOffensiveCombatBlock> _offensiveAI = new List<IMyOffensiveCombatBlock>(); // tagged only
        List<IMyTextSurfaceProvider> _screens = new List<IMyTextSurfaceProvider>();
        List<IMyTimerBlock> _hookTimers = new List<IMyTimerBlock>();               // tagged only

        void RefreshBlocks()
        {
            GridTerminalSystem.GetBlocksOfType(_allBlocks, b => b.IsSameConstructAs(Me));

            _controllers.Clear(); _producers.Clear(); _tanks.Clear(); _jumpDrives.Clear(); _cargo.Clear();
            _weapons.Clear(); _turrets.Clear(); _turretControllers.Clear(); _thrusters.Clear(); _gyros.Clear(); _connectors.Clear();
            _landingGear.Clear(); _radios.Clear(); _beacons.Clear(); _lasers.Clear(); _sensors.Clear();
            _offensiveAI.Clear(); _screens.Clear(); _hookTimers.Clear();

            foreach (var b in _allBlocks)
            {
                // A block can be several of these (a cockpit is a controller AND has screens)
                if (b is IMyShipController) _controllers.Add((IMyShipController)b);
                if (b is IMyPowerProducer) _producers.Add((IMyPowerProducer)b);
                if (b is IMyGasTank) _tanks.Add((IMyGasTank)b);
                if (b is IMyJumpDrive) _jumpDrives.Add((IMyJumpDrive)b);
                if (b is IMyCargoContainer) _cargo.Add((IMyCargoContainer)b);
                if (b is IMyUserControllableGun) _weapons.Add((IMyUserControllableGun)b);
                if (b is IMyLargeTurretBase) _turrets.Add((IMyLargeTurretBase)b);
                if (b is IMyTurretControlBlock) _turretControllers.Add((IMyTurretControlBlock)b);
                if (b is IMyThrust) _thrusters.Add((IMyThrust)b);
                if (b is IMyGyro) _gyros.Add((IMyGyro)b);
                if (b is IMyShipConnector) _connectors.Add((IMyShipConnector)b);
                if (b is IMyLandingGear) _landingGear.Add((IMyLandingGear)b);
                if (b is IMyRadioAntenna) _radios.Add((IMyRadioAntenna)b);
                if (b is IMyBeacon) _beacons.Add((IMyBeacon)b);
                if (b is IMyLaserAntenna) _lasers.Add((IMyLaserAntenna)b);
                if (b is IMyTextSurfaceProvider) _screens.Add((IMyTextSurfaceProvider)b);

                bool combatTag = b.CustomName.Contains(_cfg.TagCombat);
                if (b is IMySensorBlock && b.CustomName.Contains(_cfg.TagSensor)) _sensors.Add((IMySensorBlock)b);
                if (b is IMyOffensiveCombatBlock && combatTag) _offensiveAI.Add((IMyOffensiveCombatBlock)b);
                if (b is IMyTimerBlock && (b.CustomName.Contains(_cfg.TagHook) || b.CustomData.Contains(_cfg.TagHook)))
                    _hookTimers.Add((IMyTimerBlock)b);
            }

            PrepareTaggedBlocks();
            RefreshDisplays();
        }

        // =============================================
        // TAGGED BLOCKS: set up what C4 needs, so the player doesn't have to
        // =============================================
        // Each scan, only when [C4 Blocks] says AUTO; MANUAL leaves the blocks alone.
        //   Sensors:   on, maximum range in all six directions, detecting players (own,
        //              faction, enemy) and ships/stations.
        //   Offensive AI: on, Target Characters on, search interval = ScanInterval, target filter
        //              Enemies only. AI Behavior untouched: it searches without it.
        // Defensive AI blocks are never used or changed, even when tagged.
        List<string> _blockWarnings = new List<string>();
        const int BEACON_MAX = 1500;

        void PrepareTaggedBlocks()
        {
            _blockWarnings.Clear();
            _hooks.Clear();
            foreach (var t in _hookTimers) ReadHook(t);
            // A beacon shows on enemy HUDs; it must be shorter than the AI block's reach
            // minus reaction time, or enemies see it before EMCON switches it off
            if (_cfg.EmconBeacons == "OFF")
                foreach (var b in _beacons)
                    if (!Gone(b) && b.Radius > BEACON_MAX) _blockWarnings.Add($"{b.CustomName}: range over {BEACON_MAX} m");
            // DARK leaves only laser links: a grid without one drops off the mesh during EMCON
            if (_cfg.EmconRadio == "DARK")
            {
                bool laser = false, linked = false;
                foreach (var l in _lasers)
                    if (!Gone(l)) { laser = true; if (l.Status == MyLaserAntennaStatus.Connected) linked = true; }
                if (!laser) _blockWarnings.Add("No laser antenna: off the mesh during EMCON (Radio=DARK)");
                else if (!linked) _blockWarnings.Add("No laser link up: off the mesh during EMCON (Radio=DARK)");
            }
            if (_cfg.SensorSetup == "AUTO")
                foreach (var s in _sensors)
                {
                    if (Gone(s)) continue;
                    if (!(s.Enabled && s.DetectPlayers && s.DetectOwner && s.DetectFriendly && s.DetectEnemy
                          && s.DetectSmallShips && s.DetectLargeShips && s.DetectStations))
                        s.Enabled = s.DetectPlayers = s.DetectOwner = s.DetectFriendly = s.DetectEnemy
                                  = s.DetectSmallShips = s.DetectLargeShips = s.DetectStations = true;
                    float max = s.MaxRange;
                    if (s.LeftExtend != max || s.RightExtend != max || s.TopExtend != max
                        || s.BottomExtend != max || s.FrontExtend != max || s.BackExtend != max)
                        s.LeftExtend = s.RightExtend = s.TopExtend = s.BottomExtend = s.FrontExtend = s.BackExtend = max;
                    // Noise C4 never uses: asteroids, debris/dropped items, own rotor/piston parts
                    if (s.DetectAsteroids || s.DetectFloatingObjects || s.DetectSubgrids)
                        s.DetectAsteroids = s.DetectFloatingObjects = s.DetectSubgrids = false;
                }

            if (_cfg.CombatSetup != "AUTO") return;

            foreach (var ai in _offensiveAI)
            {
                if (Gone(ai)) continue;
                if (!ai.Enabled) ai.Enabled = true;
                if (ai.UpdateTargetInterval != _cfg.ScanInterval) ai.UpdateTargetInterval = _cfg.ScanInterval;
                SetSwitch(ai, "CanTargetCharacters", true);
                TargetEnemies(ai.SearchEnemyComponent);
            }
        }

        // A terminal on/off setting by its ID; a setup-screen note if the block has none
        void SetSwitch(IMyTerminalBlock b, string id, bool value)
        {
            var p = b.GetProperty(id)?.AsBool();
            if (p == null) _blockWarnings.Add($"{b.CustomName}: no {id} setting");
            else if (p.GetValue(b) != value) p.SetValue(b, value);
        }

        // The terminal calls this "Target lock", but it is the search's target filter: with no
        // Enemy flag the block finds nothing, and with Neutral a neutral grid would count as a
        // detection (and could trigger EMCON). Sensors and turrets only count enemies: so Enemies only.
        static void TargetEnemies(IMySearchEnemyComponent search)
        {
            if (search != null && search.TargetingLockOptions != MyGridTargetingRelationFiltering.Enemy)
                search.TargetingLockOptions = MyGridTargetingRelationFiltering.Enemy;
        }

        // Blocks can be ground down or destroyed between scans
        static bool Gone(IMyTerminalBlock b) { return b == null || b.Closed; }

        // =============================================
        // HOOKS: timer blocks the script triggers when EMCON starts or lifts
        // =============================================
        // The timer runs its own toolbar actions, so players chain any response they like.
        class Hook { public IMyTimerBlock Timer; public bool OnLift; }
        List<Hook> _hooks = new List<Hook>();
        MyIni _hookIni = new MyIni();

        void ReadHook(IMyTimerBlock timer)
        {
            string sec = _cfg.TagHook.Trim('[', ']');
            _hookIni.Clear();
            if (!_hookIni.TryParse(timer.CustomData))
            {
                _blockWarnings.Add($"{timer.CustomName}: Custom Data isn't INI, hook off");
                return;
            }
            bool pbDirty = _iniDirty;
            _cur = _hookIni; _warnOut = _blockWarnings; _where = timer.CustomName; _iniDirty = false;
            _keep.Clear();
            if (!_hookIni.ContainsSection(sec))
            {
                _hookIni.AddSection(sec);
                _hookIni.SetSectionComment(sec, "C4MeshISR hook: triggers this timer");
                _iniDirty = true;
            }
            string when = Choice(sec, "When", "ACTIVE", new[] { "ACTIVE", "LIFTED" }, "ACTIVE = EMCON starts, LIFTED = EMCON ends");
            if (_iniDirty) timer.CustomData = _hookIni.ToString();
            _iniDirty = pbDirty;
            _hooks.Add(new Hook { Timer = timer, OnLift = when == "LIFTED" });
        }

        void FireHooks(bool lifted)
        {
            foreach (var h in _hooks)
                if (!Gone(h.Timer) && h.OnLift == lifted)
                {
                    h.Timer.Trigger();
                    Log(SelfName(), "HOOK " + h.Timer.CustomName);
                }
        }
    }
}
