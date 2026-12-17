namespace IngameScript
{
    // =============================================
    // FORMATTING (display only; telemetry stays raw)
    // =============================================
    public partial class Program
    {
        // m/s with no unit; k = km/s, M = Mm/s
        static string FormatSpeedShort(double ms)
        {
            return ms < 1000 ? $"{ms:0}" : ms < 1e6 ? $"{ms / 1000:0.0}k" : $"{ms / 1e6:0.0}M";
        }

        // m -> km -> Mm -> Gm
        static string FormatDistance(double m)
        {
            if (m >= 1e9) return $"{m / 1e9:0.0}Gm";
            if (m >= 1e6) return $"{m / 1e6:0.0}Mm";
            if (m >= 1e4) return $"{m / 1e3:0}km";
            if (m >= 1e3) return $"{m / 1e3:0.0}km";
            return $"{m:0}m";
        }

        // MW -> W/kW/MW/GW
        static string FormatPower(float mw)
        {
            if (mw >= 1000) return $"{mw / 1000:0.0}GW";
            if (mw >= 1) return $"{mw:0.0}MW";
            if (mw >= 0.001f) return $"{mw * 1000:0}kW";
            return $"{mw * 1e6:0}W";
        }

        // kg -> t -> kt -> Mt
        static string FormatMass(float kg)
        {
            if (kg >= 1e9f) return $"{kg / 1e9f:0.0}Mt";
            if (kg >= 1e6f) return $"{kg / 1e6f:0.0}kt";
            if (kg >= 1e3f) return $"{kg / 1e3f:0}t";
            return $"{kg:0}kg";
        }

        // Seconds -> 45s, 12m, 3h, 2d
        static string FormatAge(uint s)
        {
            if (s < 60) return s + "s";
            if (s < 3600) return s / 60 + "m";
            if (s < 86400) return s / 3600 + "h";
            return s / 86400 + "d";
        }
    }
}
