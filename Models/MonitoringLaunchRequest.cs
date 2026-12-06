using System;

namespace FACTOVA_MessageLogViewer.Models
{
    public sealed class MonitoringLaunchRequest
    {
        public int SelectedTabIndex { get; init; }
        public DateTime SelectedDate { get; init; }
        public string CurrentLogDirectory { get; init; } = "";
        public string EffectiveFLDirectory { get; init; } = "";
        public LogViewerSettings? EventSettings { get; init; }
        public LogViewerSettings? DataSettings { get; init; }
        public LogViewerSettings? ExceptionSettings { get; init; }
        public bool StartFL { get; init; }
        public bool WatchFL { get; init; }
    }
}
