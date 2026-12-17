namespace IngameScript
{
    // =============================================
    // HULL: structure, thrust, gyros
    // =============================================
    public partial class Program
    {
        // Most blocks / thrusters / gyros this ship has had. Destroyed blocks vanish from the
        // block lists at the next re-scan, so health is measured against these baselines
        // instead. Saved across reloads; reset with RELOAD after removing blocks on purpose.
        int _hullBaseline, _thrustBaseline, _gyroBaseline;

        void CollectHull()
        {
            var t = _self;

            // Blocks that are merely switched off still count as intact
            int ok = 0;
            foreach (var b in _allBlocks)
                if (b != null && !b.Closed && b.IsFunctional) ok++;
            if (_allBlocks.Count > _hullBaseline) _hullBaseline = _allBlocks.Count;
            t.HullPct = _hullBaseline > 0 ? ok * 100f / _hullBaseline : -1;

            t.ThrustOK = 0;
            foreach (var th in _thrusters)
                if (!Gone(th) && th.IsFunctional) t.ThrustOK++;
            if (_thrusters.Count > _thrustBaseline) _thrustBaseline = _thrusters.Count;
            t.ThrustAll = _thrustBaseline;

            t.GyroOK = 0;
            foreach (var g in _gyros)
                if (!Gone(g) && g.IsFunctional) t.GyroOK++;
            if (_gyros.Count > _gyroBaseline) _gyroBaseline = _gyros.Count;
            t.GyroAll = _gyroBaseline;
        }

        void ResetBaselines()
        {
            _hullBaseline = _allBlocks.Count;
            _thrustBaseline = _thrusters.Count;
            _gyroBaseline = _gyros.Count;
        }

        // Storage line 1: baselines "blocks,thrusters,gyros"; line 2: EMCON restore list;
        // line 3: next friendly ID; then one line per known grid (see SaveNodes)
        void LoadStorage()
        {
            var lines = Storage.Split('\n');
            if (lines.Length > 1) _emconSaved = lines[1];
            LoadNodes(lines);
            var p = lines[0].Split(',');
            if (p.Length != 3) return;
            int.TryParse(p[0], out _hullBaseline);
            int.TryParse(p[1], out _thrustBaseline);
            int.TryParse(p[2], out _gyroBaseline);
        }

        void SaveStorage()
        {
            Storage = _hullBaseline + "," + _thrustBaseline + "," + _gyroBaseline + "\n" + _emconSaved + "\n" + SaveNodes();
        }
    }
}
