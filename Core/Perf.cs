namespace IngameScript
{
    // =============================================
    // PERFORMANCE: average and peak over the last minute
    // =============================================
    // The game gives a run's time only on the NEXT run (LastRunTimeMs), so each run first files
    // the previous run's time under that run's label (its step, CMD or IGC), and at its end its
    // own instruction count. 60 one-second buckets; a bucket is cleared when its second comes round again.
    public partial class Program
    {
        class PerfSecond { public uint Sec; public double Sum, Max; public int Count, Instr; public string MaxWhat, InstrWhat; }
        PerfSecond[] _perf = new PerfSecond[60];
        string _runWhat = "";

        PerfSecond PerfNow()
        {
            uint now = Now();
            var b = _perf[now % 60] ?? (_perf[now % 60] = new PerfSecond());
            if (b.Sec != now)
            {
                b.Sec = now;
                b.Sum = b.Max = 0;
                b.Count = b.Instr = 0;
            }
            return b;
        }

        void PerfStart(string what)
        {
            var b = PerfNow();
            if (_runWhat != "")
            {
                double ms = Runtime.LastRunTimeMs;
                b.Sum += ms;
                b.Count++;
                if (ms >= b.Max) { b.Max = ms; b.MaxWhat = _runWhat; }
            }
            _runWhat = what;
        }

        void PerfEnd()
        {
            var b = PerfNow();
            int n = Runtime.CurrentInstructionCount;
            if (n >= b.Instr) { b.Instr = n; b.InstrWhat = _runWhat; }
        }

        // Last 60 s: "avg 0.030ms, peak 0.150ms (RENDER)" and "peak 8234 = 16% (RENDER)"
        void PerfText(out string time, out string instr)
        {
            uint now = Now();
            double sum = 0, max = 0;
            int count = 0, top = 0;
            string maxWhat = "-", topWhat = "-";
            foreach (var b in _perf)
            {
                if (b == null || now - b.Sec >= 60) continue;
                sum += b.Sum;
                count += b.Count;
                if (b.Count > 0 && b.Max >= max) { max = b.Max; maxWhat = b.MaxWhat; }
                if (b.Instr >= top && b.InstrWhat != null) { top = b.Instr; topWhat = b.InstrWhat; }
            }
            time = $"avg {(count > 0 ? sum / count : 0):0.000}ms, peak {max:0.000}ms ({maxWhat})";
            instr = $"peak {top} = {top * 100 / Runtime.MaxInstructionCount}% ({topWhat})";
        }
    }
}
