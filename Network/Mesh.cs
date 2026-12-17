using Sandbox.ModAPI.Ingame;
using System;
using System.Text;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // MESH PROTOCOL
    // =============================================
    // The IGC is one big switch; NodeID (IGC.Me) is the MAC address; trunks are the tags.
    //
    // Frame: C4M|<proto>|TYPE|SrcNodeID|Seq\n<payload>    (sealed first if COMSEC is on)
    //   GARP  broadcast  "still here" heartbeat, every GarpInterval   payload: ident
    //   AREQ  broadcast  "who's out there?", once at startup          payload: ident
    //   AREP  unicast    reply to an AREQ (allowed during EMCON)      payload: ident
    //   DATA  unicast    telemetry to every known node                payload: TelemetryData
    //
    // Checks on every frame: magic -> protocol -> DAI (sender ID = game-stamped Source)
    // -> not from self -> right channel -> sequence (replay/duplicate) -> learn -> handle.
    public partial class Program
    {
        public class Node
        {
            public long ID;
            public bool IsSelf;
            public string Name = "", Class = "";
            public HashSet<string> Trunks = new HashSet<string>();
            public uint LastSeen;
            public long SeqBcast, SeqUnicast;
            public bool Stale;          // last unicast to it failed (out of range right now)
            public bool Lost;           // silent longer than NodeTimeout
            public bool Restored;       // loaded from Storage: shown LOST, comes back without a REJOINED log
            public TelemetryData Data;  // null until its first DATA arrives
            public List<AlertItem> PrevAlerts = new List<AlertItem>();
        }

        const string MAGIC = "C4M", PROTO = "2", UNICAST_TAG = "C4M";

        Dictionary<long, Node> _nodes = new Dictionary<long, Node>();
        List<long> _removeIds = new List<long>();
        List<IMyBroadcastListener> _listeners = new List<IMyBroadcastListener>();
        COMSEC _comsec;
        long _seq;
        uint _lastGarp;
        bool _discoveryPending = true;
        int _framesDropped, _daiDrops, _foreignFrames;

        // Called by LoadConfig with the new settings: re-tunes listeners and COMSEC only if needed
        void ApplyConfig(Config c)
        {
            var old = _cfg;
            bool trunksChanged = _listeners.Count == 0 || string.Join(",", c.Trunks) != string.Join(",", old.Trunks);
            bool comsecChanged = (c.ComsecEnabled && _comsec == null) || c.ComsecEnabled != old.ComsecEnabled
                || c.ComsecKey != old.ComsecKey || c.ComsecSalt != old.ComsecSalt || c.FrameMaxAge != old.FrameMaxAge;
            _cfg = c;

            if (trunksChanged)
            {
                foreach (var l in _listeners) IGC.DisableBroadcastListener(l);
                _listeners.Clear();
                foreach (string trunk in c.Trunks)
                {
                    var listener = IGC.RegisterBroadcastListener(trunk);
                    listener.SetMessageCallback(trunk);
                    _listeners.Add(listener);
                }
                _discoveryPending = true;   // announce on the new trunks
            }
            IGC.UnicastListener.SetMessageCallback(UNICAST_TAG);

            if (comsecChanged)
                _comsec = c.ComsecEnabled ? new COMSEC(c.ComsecKey, c.ComsecSalt, 600, c.FrameMaxAge) : null;

            Node self;
            if (_nodes.TryGetValue(IGC.Me, out self))
            {
                self.Trunks.Clear();
                foreach (var t in c.Trunks) self.Trunks.Add(t);
            }
        }

        void AddSelfNode()
        {
            var self = new Node { ID = IGC.Me, IsSelf = true, Data = _self, LastSeen = Now() };
            foreach (var t in _cfg.Trunks) self.Trunks.Add(t);
            _nodes[IGC.Me] = self;
        }

        // =============================================
        // TRANSMIT
        // =============================================
        void TransmitTelemetry()
        {
            uint now = Now();
            Node self = _nodes[IGC.Me];
            self.Name = _self.Name;
            self.Class = _self.Class;
            self.LastSeen = now;

            // Discovery broadcasts are suppressed while EMCON is active
            if (!_emconActive)
            {
                if (_discoveryPending)
                {
                    Broadcast("AREQ", IdentPayload());
                    _discoveryPending = false;
                }
                if (now - _lastGarp >= _cfg.GarpInterval)
                {
                    Broadcast("GARP", IdentPayload());
                    _lastGarp = now;
                }
            }

            // Telemetry: build and seal once, unicast the same frame to every known node
            string wire = null;
            foreach (var node in _nodes.Values)
            {
                if (node.IsSelf) continue;
                if (wire == null) wire = Seal(BuildFrame("DATA", _self.ToString()));
                node.Stale = !(IGC.IsEndpointReachable(node.ID, TransmissionDistance.AntennaRelay)
                               && IGC.SendUnicastMessage(node.ID, UNICAST_TAG, wire));
            }
        }

        string IdentPayload()
        {
            return new WireWriter('|').S(_self.Class).S(_self.Callsign).S(_self.GridName).ToString();
        }

        string BuildFrame(string type, string payload)
        {
            return MAGIC + "|" + PROTO + "|" + type + "|" + IGC.Me + "|" + (++_seq) + "\n" + payload;
        }

        string Seal(string frame) { return _comsec != null ? _comsec.Seal(frame) : frame; }
        string Open(string wire) { return _comsec != null ? _comsec.Open(wire) : wire; }

        void Broadcast(string type, string payload)
        {
            string wire = Seal(BuildFrame(type, payload));
            foreach (string trunk in _cfg.Trunks)
                IGC.SendBroadcastMessage(trunk, wire);
        }

        void Unicast(long nodeId, string type, string payload)
        {
            if (IGC.IsEndpointReachable(nodeId, TransmissionDistance.AntennaRelay))
                IGC.SendUnicastMessage(nodeId, UNICAST_TAG, Seal(BuildFrame(type, payload)));
        }

        // =============================================
        // RECEIVE
        // =============================================
        void ProcessIncomingFrames()
        {
            foreach (var listener in _listeners)
                while (listener.HasPendingMessage)
                    HandleFrame(listener.AcceptMessage(), true);

            var unicast = IGC.UnicastListener;
            while (unicast.HasPendingMessage)
                HandleFrame(unicast.AcceptMessage(), false);
        }

        void HandleFrame(MyIGCMessage message, bool broadcast)
        {
            string wire = message.Data as string;
            if (wire == null) { _foreignFrames++; return; }

            string text = Open(wire);
            if (text == null) { _framesDropped++; return; }            // wrong key, tampered or too old
            if (!text.StartsWith(MAGIC + "|")) { _foreignFrames++; return; }   // another script on this tag

            int nl = text.IndexOf('\n');
            string[] h = nl < 0 ? new string[0] : text.Substring(0, nl).Split('|');
            long src, seq;
            if (h.Length < 5 || h[1] != PROTO || !long.TryParse(h[3], out src) || !long.TryParse(h[4], out seq))
            { _framesDropped++; return; }

            // DAI: the sender ID inside the frame must match the game-stamped source
            if (src != message.Source) { _daiDrops++; return; }
            if (src == IGC.Me) return;

            // GARP/AREQ only arrive by broadcast, AREP/DATA only by unicast
            string type = h[2];
            bool valid = broadcast ? (type == "GARP" || type == "AREQ") : (type == "AREP" || type == "DATA");
            if (!valid) { _framesDropped++; return; }

            Node node;
            bool isNew = !_nodes.TryGetValue(src, out node);
            if (isNew) node = new Node { ID = src };
            if (broadcast) node.Trunks.Add(message.Tag);

            // Replay / duplicate check (the same GARP arrives once per shared trunk).
            // The sequence number is only recorded once the payload is valid, so a bad frame
            // can't push it forward and lock the node out.
            if (seq <= (broadcast ? node.SeqBcast : node.SeqUnicast)) return;

            string payload = text.Substring(nl + 1);
            TelemetryData data = null;
            if (type == "DATA")
            {
                data = TelemetryData.FromString(payload);
                if (data.GridName == "") { _framesDropped++; return; }
            }
            if (broadcast) node.SeqBcast = seq; else node.SeqUnicast = seq;

            if (data != null)
            {
                node.Data = data;
                node.Name = data.Name;
                node.Class = data.Class;
                CompareAlerts(node.Name, node.PrevAlerts, data.Alerts);
                node.PrevAlerts = data.Alerts;
            }
            else
            {
                var r = new WireReader(payload, '|');
                string cls = r.S(), callsign = r.S(), gridName = r.S();
                if (gridName != "")
                {
                    node.Class = cls;
                    node.Name = callsign != "" ? callsign : gridName;
                }
                // Answering is unicast only, so it is allowed during EMCON
                if (type == "AREQ") Unicast(src, "AREP", IdentPayload());
            }

            // Any valid frame keeps a node alive (DATA keeps nodes alive during EMCON)
            node.LastSeen = Now();
            node.Stale = false;
            if (node.Lost)
            {
                node.Lost = false;
                if (!node.Restored) Log(node.Name, "NODE REJOINED");
            }
            node.Restored = false;
            if (isNew)
            {
                _nodes[src] = node;
                Log(node.Name != "" ? node.Name : src.ToString(), "NODE JOINED");
            }
        }

        // =============================================
        // NODE TABLE MAINTENANCE / PURGE
        // =============================================
        void MaintainNodes()
        {
            uint now = Now();
            _removeIds.Clear();
            foreach (var node in _nodes.Values)
            {
                if (node.IsSelf) continue;
                if (!node.Lost && now - node.LastSeen > _cfg.NodeTimeout)
                {
                    node.Lost = true;
                    Log(node.Name, "NODE LOST");
                }
                if (node.Lost && _cfg.PurgeMode == "AUTO" && now - node.LastSeen >= _cfg.NodeTimeout + _cfg.PurgeAfter) _removeIds.Add(node.ID);
            }
            foreach (long id in _removeIds) _nodes.Remove(id);
        }

        // Every grid we've had a report from survives a world reload or recompile: its F ID, and
        // its last report and position, shown LOST until it's heard again (or purged as usual).
        // One line each: node ID, F ID, last heard, LOST already (1/0), trunks, report
        string SaveNodes()
        {
            var sb = new StringBuilder().Append(_nextFriend);
            foreach (var node in _nodes.Values)
            {
                if (node.IsSelf || node.Data == null) continue;
                int fid;
                _friendIds.TryGetValue(node.ID, out fid);
                sb.Append('\n').Append(node.ID).Append('\t').Append(fid).Append('\t').Append(node.LastSeen).Append('\t').Append(node.Lost ? 1 : 0).Append('\t')
                  .Append(string.Join(",", node.Trunks)).Append('\t').Append(node.Data.ToString());
            }
            return sb.ToString();
        }

        void LoadNodes(string[] lines)
        {
            if (lines.Length < 3) return;
            int.TryParse(lines[2], out _nextFriend);
            if (_nextFriend < 1) _nextFriend = 1;
            for (int i = 3; i < lines.Length; i++)
            {
                var p = lines[i].Split(new[] { '\t' }, 6);
                long id;
                int fid;
                uint seen;
                if (p.Length < 6 || !long.TryParse(p[0], out id) || !int.TryParse(p[1], out fid) || !uint.TryParse(p[2], out seen)) continue;
                var data = TelemetryData.FromString(p[5]);
                if (data.GridName == "") continue;
                var node = new Node { ID = id, LastSeen = seen, Lost = true, Restored = p[3] != "1", Data = data, Name = data.Name, Class = data.Class };
                foreach (var t in p[4].Split(',')) if (t != "") node.Trunks.Add(t);
                _nodes[id] = node;
                if (fid > 0) _friendIds[id] = fid;
            }
        }

        void PurgeLostNodes()
        {
            _removeIds.Clear();
            foreach (var node in _nodes.Values)
                if (node.Lost) _removeIds.Add(node.ID);
            foreach (long id in _removeIds) _nodes.Remove(id);
            Log(SelfName(), $"PURGED {_removeIds.Count} LOST NODE(S)");
        }

        // Excludes self
        void CountNodes(out int active, out int stale, out int lost)
        {
            active = stale = lost = 0;
            foreach (var node in _nodes.Values)
            {
                if (node.IsSelf) continue;
                if (node.Lost) lost++;
                else if (node.Stale) stale++;
                else active++;
            }
        }

        // =============================================
        // EMCON
        // =============================================
        // Per grid: a grid that detects an enemy (or, with FleetRange, hears of one nearby) stops
        // its discovery broadcasts; unicast (telemetry, AREP) to known nodes continues. It can
        // also switch beacons off, shrink or silence its radio, and trigger hook timers.
        bool _emconActive;

        // What EMCON switched off, to put back when it lifts: "E;B:<id>;R:<id>:<radius>:<broadcasting 1/0>".
        // "" = nothing applied. Kept in Storage so a recompile or reload mid-EMCON still restores.
        string _emconSaved = "";

        void UpdateEmcon()
        {
            uint now = Now();
            var combat = _self.Combat;
            string why = combat.LastSeen != 0 && now - combat.LastSeen < _cfg.EmconClearDelay ? "own contact"
                       : _cfg.FleetRange > 0 ? FleetThreat(now) : null;
            bool active = _cfg.EmconMode == "ON" ? true
                        : _cfg.EmconMode == "OFF" ? false
                        : why != null;

            // Acts once when EMCON starts; after that the player may change blocks by hand.
            // Only SHRINK keeps adjusting, to follow the friendly grids it must still reach.
            if (active && _emconSaved == "") EmconHide();
            else if (!active && _emconSaved != "") EmconRestore();
            if (active) ApplyShrink();

            if (active == _emconActive) return;
            _emconActive = active;
            Log(SelfName(), active ? "EMCON ACTIVE" + (why != null && _cfg.EmconMode == "AUTO" ? $" ({why})" : "") : "EMCON CLEAR");

            // Leaving EMCON: announce on the next transmit step (gratuitous ARP on link-up)
            if (!active) _lastGarp = 0;
        }

        // Fleet EMCON: a friendly grid's recent contact within FleetRange of this grid.
        // Measured to the contact if its position is known, else to the grid that saw it.
        string FleetThreat(uint now)
        {
            foreach (var node in _nodes.Values)
            {
                if (node.IsSelf || node.Lost || node.Data == null) continue;
                var c = node.Data.Combat;
                if (c.LastSeen == 0 || now - c.LastSeen >= _cfg.EmconClearDelay) continue;
                double d = Vector3D.Distance(_self.Position, c.Distance >= 0 ? c.Position : node.Data.Position);
                if (d <= _cfg.FleetRange) return $"{node.Name} contact {FormatDistance(d)}";
            }
            return null;
        }

        void EmconHide()
        {
            var saved = new StringBuilder("E");
            int beacons = 0, radios = 0;
            if (_cfg.EmconBeacons == "OFF")
                foreach (var b in _beacons)
                    if (!Gone(b) && b.Enabled)
                    {
                        b.Enabled = false;
                        saved.Append(";B:").Append(b.EntityId);
                        beacons++;
                    }
            bool dark = _cfg.EmconRadio == "DARK";
            if (_cfg.EmconRadio != "KEEP")
                foreach (var r in _radios)
                {
                    if (Gone(r) || !r.EnableBroadcasting) continue;
                    saved.Append(";R:").Append(r.EntityId).Append(':').Append((int)Math.Round(r.Radius)).Append(":1");
                    if (dark) r.EnableBroadcasting = false;
                    radios++;
                }
            _emconSaved = saved.ToString();
            SaveStorage();
            ApplyShrink();
            if (beacons + radios > 0)
                Log(SelfName(), $"EMCON: {beacons} BEACON OFF, {radios} RADIO {(dark ? "DARK" : FormatDistance(ShrinkRange()))}");
            FireHooks(false);
        }

        // SHRINK: a connected laser link carries the mesh, so radio only needs the fixed Range.
        // Radio only: just reach the farthest friendly grid still up (+10%). No grids: Range.
        double ShrinkRange()
        {
            foreach (var l in _lasers)
                if (!Gone(l) && l.Status == MyLaserAntennaStatus.Connected) return _cfg.EmconRange;
            double far = 0;
            foreach (var node in _nodes.Values)
                if (!node.IsSelf && !node.Lost && node.Data != null)
                    far = Math.Max(far, Vector3D.Distance(_self.Position, node.Data.Position));
            return far > 0 ? Math.Max(100, far * 1.1) : _cfg.EmconRange;
        }

        // Never above the antenna's own range from before EMCON
        void ApplyShrink()
        {
            if (_cfg.EmconRadio != "SHRINK" || _emconSaved == "") return;
            double range = ShrinkRange();
            foreach (var item in _emconSaved.Split(';'))
            {
                var p = item.Split(':');
                long id;
                int original;
                if (p[0] != "R" || p.Length != 4 || !long.TryParse(p[1], out id) || !int.TryParse(p[2], out original)) continue;
                var radio = GridTerminalSystem.GetBlockWithId(id) as IMyRadioAntenna;
                float want = (float)Math.Min(original, range);
                if (radio != null && Math.Abs(radio.Radius - want) > 1) radio.Radius = want;
            }
        }

        // Puts back exactly what EmconHide changed; blocks removed since are skipped
        void EmconRestore()
        {
            foreach (var item in _emconSaved.Split(';'))
            {
                var p = item.Split(':');
                long id;
                if (p.Length < 2 || !long.TryParse(p[1], out id)) continue;
                var block = GridTerminalSystem.GetBlockWithId(id);
                var beacon = block as IMyBeacon;
                var radio = block as IMyRadioAntenna;
                int radius;
                if (p[0] == "B" && beacon != null) beacon.Enabled = true;
                else if (p[0] == "R" && radio != null && p.Length == 4 && int.TryParse(p[2], out radius))
                {
                    radio.Radius = radius;
                    if (p[3] == "1") radio.EnableBroadcasting = true;
                }
            }
            bool any = _emconSaved != "E";
            _emconSaved = "";
            SaveStorage();
            if (any) Log(SelfName(), "EMCON: BEACONS/RADIO RESTORED");
            FireHooks(true);
        }
    }
}
