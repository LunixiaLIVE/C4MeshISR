using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;
using VRage.Game;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // COMBAT (SALUTE)
    // =============================================
    // Three tiers, cheapest first:
    //   1. Tagged AI Offensive blocks: early warning only (they see far, but give no detail)
    //   2. Tagged sensors: size, type, name and position of every hostile in range
    //   3. Turrets and custom turret controllers (all, untagged, read only): a hostile target
    //      = ENGAGING, plus that target's name, type and position
    public partial class Program
    {
        List<MyDetectedEntityInfo> _detected = new List<MyDetectedEntityInfo>();
        bool _friendlyNear;
        HashSet<long> _hostileGrids = new HashSet<long>(), _hostilePlayers = new HashSet<long>();

        void CollectCombat()
        {
            var c = new CombatData();
            var previous = _self.Combat;
            Vector3D me = Me.GetPosition();
            _hostileGrids.Clear();
            _hostilePlayers.Clear();
            _friendlyNear = false;

            // ---- Tier 1: AI Offensive blocks (early warning) ----
            // Read whenever on and intact: they search with AI Behavior off (the game then
            // calls them "not working"). Their FoundEnemyId is one targeted BLOCK, not the grid,
            // and changes as they re-pick, so it isn't used as the contact's ID
            foreach (var ai in _offensiveAI)
                if (!Gone(ai) && ai.IsFunctional && ai.Enabled && ai.SearchEnemyComponent != null && ai.SearchEnemyComponent.FoundEnemyId != null)
                    c.Detected = true;

            // ---- Tier 2: sensors (detail) ----
            foreach (var sensor in _sensors)
            {
                if (Gone(sensor) || !sensor.IsWorking) continue;
                _detected.Clear();
                sensor.DetectedEntities(_detected);
                foreach (var e in _detected)
                {
                    var rel = e.Relationship;
                    if (rel == MyRelationsBetweenPlayerAndBlock.Enemies) AddContact(c, e, me);
                    else if (e.Type == MyDetectedEntityType.CharacterHuman && (rel == MyRelationsBetweenPlayerAndBlock.Owner
                             || rel == MyRelationsBetweenPlayerAndBlock.FactionShare || rel == MyRelationsBetweenPlayerAndBlock.Friends))
                        _friendlyNear = true;   // CREW = PROX
                }
            }

            // ---- Tier 3: turrets and custom turret controllers (engagement) ----
            foreach (var t in _turrets)
                if (!Gone(t) && t.IsWorking && t.HasTarget) Engage(c, t.GetTargetedEntity(), me);
            foreach (var t in _turretControllers)
                if (!Gone(t) && t.IsWorking && t.HasTarget) Engage(c, t.GetTargetedEntity(), me);

            // Only the AI block saw it: no position, but it's within the AI search range
            if (c.Detected && c.Distance < 0) c.Within = _cfg.AiRange;

            c.Ships = _hostileGrids.Count;
            c.Players = _hostilePlayers.Count;

            // T: keep the last time anything hostile was seen, even after contact is lost
            if (c.Detected) c.LastSeen = Now();
            else
            {
                c.LastSeen = previous.LastSeen;
                // Last known position/contact stay visible until the next detection
                c.Position = previous.Position;
                c.Distance = previous.Distance >= 0 ? Vector3D.Distance(me, previous.Position) : -1;
                c.Within = previous.Within;
                c.Contact = previous.Contact;
                c.Type = previous.Type;
                c.ContactId = previous.ContactId;
            }

            _self.Combat = c;
        }

        void Engage(CombatData c, MyDetectedEntityInfo target, Vector3D me)
        {
            if (target.IsEmpty() || target.Relationship != MyRelationsBetweenPlayerAndBlock.Enemies) return;
            c.Engaging = true;
            AddContact(c, target, me);
        }

        // Counts one hostile and keeps it if it's the nearest so far
        void AddContact(CombatData c, MyDetectedEntityInfo e, Vector3D me)
        {
            string type;
            if (e.Type == MyDetectedEntityType.LargeGrid) { type = "LG"; _hostileGrids.Add(e.EntityId); }
            else if (e.Type == MyDetectedEntityType.SmallGrid) { type = "SG"; _hostileGrids.Add(e.EntityId); }
            else if (e.Type == MyDetectedEntityType.CharacterHuman) { type = "PLR"; _hostilePlayers.Add(e.EntityId); }
            else return;

            c.Detected = true;
            double distance = Vector3D.Distance(me, e.Position);
            if (c.Distance < 0 || distance < c.Distance)
            {
                c.Distance = distance;
                c.Position = e.Position;
                c.Contact = e.Name ?? "";
                c.Type = type;
                c.ContactId = e.EntityId;   // the grid's or character's ID, the same from sensors and turrets
            }
        }
    }
}
