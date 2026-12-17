using System.Collections.Generic;

namespace IngameScript
{
    // =============================================
    // EVENT LOG
    // =============================================
    // Newest first, capped. Shown on [C4-Logs] screens.
    public partial class Program
    {
        List<string> _eventLog = new List<string>();
        const int MAX_LOG_ENTRIES = 50;

        void Log(string who, string message)
        {
            if (who != null && who.Length > 12) who = who.Substring(0, 12);
            _eventLog.Insert(0, $"{LocalTime():HH:mm:ss} {who,-12} {message}");
            if (_eventLog.Count > MAX_LOG_ENTRIES) _eventLog.RemoveAt(_eventLog.Count - 1);
        }
    }
}
