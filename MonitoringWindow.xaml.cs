using FACTOVA_MessageLogViewer.Models;
using System;
using System.Windows;
using System.Windows.Threading;

namespace FACTOVA_MessageLogViewer
{
    public partial class MonitoringWindow : Window
    {
        private readonly DispatcherTimer titleClockTimer = new DispatcherTimer();
        private DateTime selectedDate = DateTime.Today;

        public MonitoringWindow()
        {
            InitializeComponent();
            Loaded += MonitoringWindow_Loaded;

            titleClockTimer.Interval = TimeSpan.FromSeconds(1);
            titleClockTimer.Tick += TitleClockTimer_Tick;
        }

        private void MonitoringWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Right - Width - 12;
            Top = workArea.Top + 12;
            ApplyCompactMode();
            UpdateWindowTitle();
            titleClockTimer.Start();
        }

        private void TitleClockTimer_Tick(object? sender, EventArgs e)
        {
            UpdateWindowTitle();
        }

        private void UpdateWindowTitle()
        {
            Title = $"FACTOVA 모니터링 {selectedDate:yyyy-MM-dd} {DateTime.Now:HH:mm:ss}";
        }

        public async System.Threading.Tasks.Task InitializeAsync(MonitoringLaunchRequest request)
        {
            selectedDate = request.SelectedDate;
            UpdateWindowTitle();

            if (request.EventSettings != null)
            {
                await eventLogViewer.InitializeAsync(request.EventSettings);
            }

            if (request.DataSettings != null)
            {
                dataLogViewer.Initialize(request.DataSettings);
            }

            if (request.ExceptionSettings != null)
            {
                exceptionLogViewer.Initialize(request.ExceptionSettings);
            }

            if (request.StartFL)
            {
                await flLogViewer.InitializeAsync(request.EffectiveFLDirectory, request.SelectedDate, request.WatchFL);
            }

            ApplyCompactMode();
            SetSelectedTab(request.SelectedTabIndex);
        }

        public void SetSelectedTab(int index)
        {
            if (index >= 0 && index < monitoringTabControl.Items.Count)
            {
                monitoringTabControl.SelectedIndex = index;
            }
        }

        private void ApplyCompactMode()
        {
            eventLogViewer?.SetMonitoringCompactMode(true);
            dataLogViewer?.SetMonitoringCompactMode(true);
            exceptionLogViewer?.SetMonitoringCompactMode(true);
            flLogViewer?.SetMonitoringCompactMode(true);
        }

        protected override void OnClosed(EventArgs e)
        {
            titleClockTimer.Stop();
            eventLogViewer?.Cleanup();
            dataLogViewer?.Cleanup();
            exceptionLogViewer?.Cleanup();
            base.OnClosed(e);
        }

    }
}
