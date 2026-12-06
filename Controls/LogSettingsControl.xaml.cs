using FACTOVA_MessageLogViewer.Models;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace FACTOVA_MessageLogViewer.Controls
{
    /// <summary>
    /// 공통 로그 설정 컨트롤
    /// EVENT/DATA 로그 뷰어에서 공유
    /// </summary>
    public partial class LogSettingsControl : UserControl
    {
        #region Dependency Properties

        public static readonly DependencyProperty LogTypeProperty =
            DependencyProperty.Register("LogType", typeof(LogType), typeof(LogSettingsControl),
                new PropertyMetadata(LogType.EVENT, OnLogTypeChanged));

        public static readonly DependencyProperty AccentColorProperty =
            DependencyProperty.Register("AccentColor", typeof(string), typeof(LogSettingsControl),
                new PropertyMetadata("#4CAF50", OnAccentColorChanged));

        public static readonly DependencyProperty ShowPresetPanelProperty =
            DependencyProperty.Register("ShowPresetPanel", typeof(bool), typeof(LogSettingsControl),
                new PropertyMetadata(true, OnShowPresetPanelChanged));

        public static readonly DependencyProperty ShowSlowQueryFilterProperty =
            DependencyProperty.Register("ShowSlowQueryFilter", typeof(bool), typeof(LogSettingsControl),
                new PropertyMetadata(false, OnShowSlowQueryFilterChanged));

        public LogType LogType
        {
            get => (LogType)GetValue(LogTypeProperty);
            set => SetValue(LogTypeProperty, value);
        }

        public string AccentColor
        {
            get => (string)GetValue(AccentColorProperty);
            set => SetValue(AccentColorProperty, value);
        }

        public bool ShowPresetPanel
        {
            get => (bool)GetValue(ShowPresetPanelProperty);
            set => SetValue(ShowPresetPanelProperty, value);
        }

        public bool ShowSlowQueryFilter
        {
            get => (bool)GetValue(ShowSlowQueryFilterProperty);
            set => SetValue(ShowSlowQueryFilterProperty, value);
        }

        #endregion

        #region Events

        public event EventHandler? StartViewerRequested;
        public event EventHandler? FolderChanged;
        public event EventHandler? DateRefreshRequested;
        public event EventHandler<string>? PresetChanged;
        public event EventHandler? PresetSettingsRequested;

        #endregion

        #region Properties

        private sealed class MultiTargetOption
        {
            public string Key { get; set; } = "";
            public string Label { get; set; } = "";
            public bool IsSelected { get; set; }
        }

        public string CurrentLogDirectory { get; private set; } = "";
        public bool IsDefaultFolder { get; private set; } = true;
        public ObservableCollection<AvailableDate> AvailableDates { get; } = new();
        private ObservableCollection<MultiTargetOption> StartTargetOptions { get; } = new();
        private ObservableCollection<MultiTargetOption> WatchTargetOptions { get; } = new();

        public AvailableDate? SelectedDate => cboAvailableDates.SelectedItem as AvailableDate;

        public LogLoadMode LoadMode
        {
            get
            {
                int index = cboLoadMode?.SelectedIndex ?? 0;
                return index switch
                {
                    1 => LogLoadMode.Recent,
                    2 => LogLoadMode.All,
                    _ => LogLoadMode.NewOnly
                };
            }
        }

        public int RecentCount =>
            AppSettingsManager.Settings.RecentLogCount > 0 ? AppSettingsManager.Settings.RecentLogCount : 1000;

        public TimeSpan FilterStartTime =>
            TimeSpan.TryParse(txtStartTime.Text + ":00", out var time) ? time : TimeSpan.Zero;

        public TimeSpan FilterEndTime =>
            TimeSpan.TryParse(txtEndTime.Text + ":59", out var time) ? time : new TimeSpan(23, 59, 59);

        public bool SlowQueryOnly => chkSlowQueryOnly.IsChecked == true;

        public bool WatchEventLog => WatchTargetOptions.FirstOrDefault(x => x.Key == "EVENT")?.IsSelected == true;
        public bool WatchDataLog => WatchTargetOptions.FirstOrDefault(x => x.Key == "DATA")?.IsSelected == true;
        public bool WatchExceptionLog => WatchTargetOptions.FirstOrDefault(x => x.Key == "EXCEPTION")?.IsSelected == true;
        public bool WatchFLLog => WatchTargetOptions.FirstOrDefault(x => x.Key == "FL")?.IsSelected == true;

        /// <summary>
        /// 뷰어 시작 대상
        /// </summary>
        public bool StartEvent => StartTargetOptions.FirstOrDefault(x => x.Key == "EVENT")?.IsSelected == true;
        public bool StartData => StartTargetOptions.FirstOrDefault(x => x.Key == "DATA")?.IsSelected == true;
        public bool StartException => StartTargetOptions.FirstOrDefault(x => x.Key == "EXCEPTION")?.IsSelected == true;
        public bool StartFL => StartTargetOptions.FirstOrDefault(x => x.Key == "FL")?.IsSelected == true;

        /// <summary>
        /// F/L 로그 별도 폴더 사용 여부
        /// </summary>
        public bool UseSeparateFLFolder => rbFLUseSeparateFolder.IsChecked == true;

        /// <summary>
        /// F/L 로그 폴더 경로 (별도 폴더 사용 시)
        /// </summary>
        public string FLLogFolderPath => txtFLLogFolder.Text?.Trim() ?? "";

        public string LogFolderPath
        {
            get => txtLogFolderPath.Text;
            set => txtLogFolderPath.Text = value;
        }

        #endregion

        public LogSettingsControl()
        {
            InitializeComponent();
            cboAvailableDates.ItemsSource = AvailableDates;
            InitializeTargetCombos();

            // Loaded 이벤트에서 저장된 설정 불러오기
            Loaded += LogSettingsControl_Loaded;
        }

        private void InitializeTargetCombos()
        {
            StartTargetOptions.Clear();
            StartTargetOptions.Add(new MultiTargetOption { Key = "EVENT", Label = "EVENT", IsSelected = true });
            StartTargetOptions.Add(new MultiTargetOption { Key = "DATA", Label = "DATA", IsSelected = true });
            StartTargetOptions.Add(new MultiTargetOption { Key = "EXCEPTION", Label = "EXCEPTION", IsSelected = true });
            StartTargetOptions.Add(new MultiTargetOption { Key = "FL", Label = "F/L", IsSelected = true });

            WatchTargetOptions.Clear();
            WatchTargetOptions.Add(new MultiTargetOption { Key = "EVENT", Label = "EVENT", IsSelected = true });
            WatchTargetOptions.Add(new MultiTargetOption { Key = "DATA", Label = "DATA", IsSelected = true });
            WatchTargetOptions.Add(new MultiTargetOption { Key = "EXCEPTION", Label = "EXCEPTION", IsSelected = true });
            WatchTargetOptions.Add(new MultiTargetOption { Key = "FL", Label = "F/L", IsSelected = false });

            cboStartTargets.ItemsSource = StartTargetOptions;
            cboWatchTargets.ItemsSource = WatchTargetOptions;
            UpdateTargetComboTexts();
            UpdateLoadModeControls();
        }

        private void UpdateTargetComboTexts()
        {
            if (cboStartTargets != null)
            {
                var selectedStart = string.Join(", ", StartTargetOptions.Where(x => x.IsSelected).Select(x => x.Label));
                cboStartTargets.Text = string.IsNullOrEmpty(selectedStart) ? "선택 없음" : selectedStart;
            }

            if (cboWatchTargets != null)
            {
                var selectedWatch = string.Join(", ", WatchTargetOptions.Where(x => x.IsSelected).Select(x => x.Label));
                cboWatchTargets.Text = string.IsNullOrEmpty(selectedWatch) ? "선택 없음" : selectedWatch;
            }
        }

        private void UpdateLoadModeControls()
        {
            bool useTimeRange = LoadMode == LogLoadMode.All;
            if (cboTimeRange != null) cboTimeRange.IsEnabled = useTimeRange;
            if (txtStartTime != null) txtStartTime.IsEnabled = useTimeRange;
            if (txtEndTime != null) txtEndTime.IsEnabled = useTimeRange;
        }

        private void LogSettingsControl_Loaded(object sender, RoutedEventArgs e)
        {
            LoadDisplaySettings();
        }

        #region 표시 옵션 저장/로드

        /// <summary>
        /// 저장된 표시 옵션 불러오기
        /// </summary>
        public void LoadDisplaySettings()
        {
            try
            {
                var settings = AppSettingsManager.Settings;
                
                // 로드 모드 설정
                cboLoadMode.SelectedIndex = settings.LogLoadMode >= 0 && settings.LogLoadMode <= 2 ? settings.LogLoadMode : 0;

                // 실시간 감지 설정
                var watchEvent = WatchTargetOptions.FirstOrDefault(x => x.Key == "EVENT");
                var watchData = WatchTargetOptions.FirstOrDefault(x => x.Key == "DATA");
                var watchException = WatchTargetOptions.FirstOrDefault(x => x.Key == "EXCEPTION");
                var watchFL = WatchTargetOptions.FirstOrDefault(x => x.Key == "FL");
                if (watchEvent != null) watchEvent.IsSelected = settings.WatchEventLog;
                if (watchData != null) watchData.IsSelected = settings.WatchDataLog;
                if (watchException != null) watchException.IsSelected = settings.WatchExceptionLog;
                if (watchFL != null) watchFL.IsSelected = settings.WatchFLLog;

                // 뷰어 시작 대상 설정
                var startEvent = StartTargetOptions.FirstOrDefault(x => x.Key == "EVENT");
                var startData = StartTargetOptions.FirstOrDefault(x => x.Key == "DATA");
                var startException = StartTargetOptions.FirstOrDefault(x => x.Key == "EXCEPTION");
                var startFL = StartTargetOptions.FirstOrDefault(x => x.Key == "FL");
                if (startEvent != null) startEvent.IsSelected = settings.StartEventViewer;
                if (startData != null) startData.IsSelected = settings.StartDataViewer;
                if (startException != null) startException.IsSelected = settings.StartExceptionViewer;
                if (startFL != null) startFL.IsSelected = settings.StartFLViewer;

                // F/L 로그 설정
                rbFLUseLogFolder.IsChecked = !settings.UseSeparateFLFolder;
                rbFLUseSeparateFolder.IsChecked = settings.UseSeparateFLFolder;
                txtFLLogFolder.Text = settings.FLLogFolder ?? "";

                UpdateTargetComboTexts();
                UpdateLoadModeControls();

                System.Diagnostics.Debug.WriteLine($"📋 표시 옵션 로드: LoadMode={settings.LogLoadMode}, Watch=[E:{settings.WatchEventLog}, D:{settings.WatchDataLog}, X:{settings.WatchExceptionLog}, FL:{settings.WatchFLLog}]");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 표시 옵션 로드 실패: {ex.Message}");
                
                // 기본값 설정
                cboLoadMode.SelectedIndex = 0;
                foreach (var item in StartTargetOptions)
                {
                    item.IsSelected = true;
                }
                foreach (var item in WatchTargetOptions)
                {
                    item.IsSelected = item.Key != "FL";
                }
                rbFLUseLogFolder.IsChecked = true;
                UpdateTargetComboTexts();
                UpdateLoadModeControls();
            }
        }

        /// <summary>
        /// 현재 표시 옵션 저장
        /// </summary>
        public void SaveDisplaySettings()
        {
            try
            {
                var settings = AppSettingsManager.Settings;
                
                // 로드 모드 저장
                settings.LogLoadMode = cboLoadMode?.SelectedIndex >= 0 ? cboLoadMode.SelectedIndex : 0;

                if (settings.RecentLogCount <= 0)
                {
                    settings.RecentLogCount = 1000;
                }

                // 실시간 감지 설정 저장
                settings.WatchEventLog = WatchEventLog;
                settings.WatchDataLog = WatchDataLog;
                settings.WatchExceptionLog = WatchExceptionLog;

                // 뷰어 시작 대상 저장
                settings.StartEventViewer = StartEvent;
                settings.StartDataViewer = StartData;
                settings.StartExceptionViewer = StartException;
                settings.StartFLViewer = StartFL;

                // F/L 로그 설정 저장
                settings.UseSeparateFLFolder = rbFLUseSeparateFolder.IsChecked == true;
                settings.FLLogFolder = txtFLLogFolder.Text?.Trim() ?? "";
                settings.WatchFLLog = WatchFLLog;
                
                AppSettingsManager.SaveCurrent();
                
                System.Diagnostics.Debug.WriteLine($"💾 표시 옵션 저장: LoadMode={settings.LogLoadMode}, Watch=[E:{settings.WatchEventLog}, D:{settings.WatchDataLog}, X:{settings.WatchExceptionLog}, FL:{settings.WatchFLLog}]");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 표시 옵션 저장 실패: {ex.Message}");
            }
        }

        #endregion

        #region Property Changed Callbacks

        private static void OnLogTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is LogSettingsControl ctrl)
            {
                ctrl.UpdateForLogType();
            }
        }

        private static void OnAccentColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is LogSettingsControl ctrl && e.NewValue is string color)
            {
                try
                {
                    var brush = new System.Windows.Media.BrushConverter().ConvertFromString(color) as System.Windows.Media.Brush;
                    if (brush != null)
                    {
                        ctrl.btnStartViewer.Background = brush;
                    }
                }
                catch { }
            }
        }

        private static void OnShowPresetPanelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is LogSettingsControl ctrl)
            {
                ctrl.presetPanel.Visibility = (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void OnShowSlowQueryFilterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is LogSettingsControl ctrl)
            {
                //ctrl.chkSlowQueryOnly.Visibility = (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void UpdateForLogType()
        {
            // 로그 타입에 따른 UI 조정 - 프리셋 패널은 헤더/설정창에서만 사용
            ShowPresetPanel = false;
            
            if (LogType == LogType.DATA)
            {
                ShowSlowQueryFilter = true;
                AccentColor = "#FF6B00";
                UpdatePresetButtonColor("#FF6B00"); // 주황색
            }
            else if (LogType == LogType.EXCEPTION)
            {
                ShowSlowQueryFilter = false;
                AccentColor = "#D32F2F";
                UpdatePresetButtonColor("#D32F2F"); // 빨간색
            }
            else if (LogType == LogType.FL)
            {
                ShowSlowQueryFilter = false;
                AccentColor = "#9C27B0";
                UpdatePresetButtonColor("#9C27B0"); // 보라색
            }
            else
            {
                ShowSlowQueryFilter = false;
                AccentColor = "#1976D2"; // 파란색 (EVENT 기본)
                UpdatePresetButtonColor("#1976D2"); // 파란색 (EVENT 기본)
            }
        }

        /// <summary>
        /// 프리셋 설정 버튼 배경색 업데이트
        /// </summary>
        private void UpdatePresetButtonColor(string colorHex)
        {
            try
            {
                var brush = new System.Windows.Media.BrushConverter().ConvertFromString(colorHex) as System.Windows.Media.Brush;
                if (brush != null && btnPresetSettings != null)
                {
                    btnPresetSettings.Background = brush;
                }
            }
            catch { }
        }

        #endregion

        #region Public Methods

        public void SetDefaultFolder(string defaultFolder)
        {
            CurrentLogDirectory = defaultFolder;
            IsDefaultFolder = true;
            txtLogFolderPath.Text = defaultFolder;
        }

        public void SetCustomFolder(string folder)
        {
            CurrentLogDirectory = folder;
            IsDefaultFolder = false;
            txtLogFolderPath.Text = folder;
        }

        public void RefreshAvailableDates()
        {
            AvailableDates.Clear();
            if (string.IsNullOrEmpty(CurrentLogDirectory)) return;

            var dates = IsDefaultFolder
                ? FindDatesInDefaultFolder(CurrentLogDirectory)
                : FindDatesInCustomFolder(CurrentLogDirectory);

            foreach (var d in dates.OrderByDescending(x => x.Date))
                AvailableDates.Add(d);

            if (AvailableDates.Count > 0)
            {
                cboAvailableDates.SelectedIndex = 0;
                txtDateInfo.Text = $"총 {AvailableDates.Count}개 날짜의 로그 파일";
            }
            else
            {
                txtDateInfo.Text = "로그 파일을 찾을 수 없습니다.";
            }
        }


        /// <summary>
        /// 프리셋 목록 로드 (통합 프리셋)
        /// </summary>
        public void LoadPresetList()
        {
            try
            {
                cboPresets.Items.Clear();
                cboPresets.Items.Add("Default");

                // 통합 프리셋 목록 가져오기
                var presetNames = UnifiedPresetManager.GetPresetNames();
                System.Diagnostics.Debug.WriteLine($"🎨 프리셋 목록 로드: {presetNames.Count}개 발견");
                
                foreach (var name in presetNames)
                {
                    System.Diagnostics.Debug.WriteLine($"   - {name}");
                    cboPresets.Items.Add(name);
                }

                // 저장된 프리셋 이름 선택
                var savedPresetName = AppSettingsManager.Settings.CurrentPresetName;
                System.Diagnostics.Debug.WriteLine($"🎨 저장된 프리셋: {savedPresetName}");
                
                int matchIndex = 0;

                if (!string.IsNullOrEmpty(savedPresetName))
                {
                    for (int i = 0; i < cboPresets.Items.Count; i++)
                    {
                        if (cboPresets.Items[i]?.ToString() == savedPresetName)
                        {
                            matchIndex = i;
                            break;
                        }
                    }
                }

                cboPresets.SelectedIndex = matchIndex;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 프리셋 목록 로드 실패: {ex.Message}");
            }
        }

        public void LoadPresets(System.Collections.IEnumerable presets)
        {
            cboPresets.ItemsSource = presets;
        }

        public void SelectPreset(string presetName)
        {
            foreach (var item in cboPresets.Items)
            {
                if (item?.ToString() == presetName)
                {
                    cboPresets.SelectedItem = item;
                    break;
                }
            }
        }

        /// <summary>
        /// 현재 선택된 프리셋 이름
        /// </summary>
        public string SelectedPresetName => cboPresets.SelectedItem?.ToString() ?? "Default";

        public void CollapseExpander()
        {
            expanderSettings.IsExpanded = false;
        }

        public void ExpandExpander()
        {
            expanderSettings.IsExpanded = true;
        }

        public void ApplyDefaultFolderFromSettings()
        {
            var defaultFolder = AppSettingsManager.Settings.DefaultLogFolder;
            if (!string.IsNullOrEmpty(defaultFolder) && Directory.Exists(defaultFolder))
            {
                SetDefaultFolder(defaultFolder);
                RefreshAvailableDates();
                FolderChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool BrowseAndSetFolder()
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "로그 폴더를 선택하세요",
                InitialDirectory = CurrentLogDirectory
            };

            if (dialog.ShowDialog() == true)
            {
                SetCustomFolder(dialog.FolderName);
                RefreshAvailableDates();
                FolderChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }

            return false;
        }

        public void OpenCurrentFolderInExplorer()
        {
            OpenCurrentFolder();
        }

        public bool UseLogFolderForFL()
        {
            rbFLUseLogFolder.IsChecked = true;
            return true;
        }

        public bool BrowseAndSetFLFolder()
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "F/L 로그 폴더를 선택하세요",
                InitialDirectory = !string.IsNullOrEmpty(txtFLLogFolder.Text) && Directory.Exists(txtFLLogFolder.Text)
                    ? txtFLLogFolder.Text
                    : CurrentLogDirectory
            };

            if (dialog.ShowDialog() == true)
            {
                rbFLUseSeparateFolder.IsChecked = true;
                txtFLLogFolder.Text = dialog.FolderName;
                return true;
            }

            return false;
        }

        public string GetEffectiveFLFolderPath()
        {
            return UseSeparateFLFolder && !string.IsNullOrWhiteSpace(txtFLLogFolder.Text)
                ? txtFLLogFolder.Text.Trim()
                : CurrentLogDirectory;
        }

        public void TriggerDateRefresh()
        {
            RefreshAvailableDates();
            DateRefreshRequested?.Invoke(this, EventArgs.Empty);
        }

        public void TriggerStartViewer()
        {
            BtnStartViewer_Click(this, new RoutedEventArgs());
        }

        #endregion

        #region Event Handlers

        private void BtnSetDefaultFolder_Click(object sender, RoutedEventArgs e)
        {
            ApplyDefaultFolderFromSettings();
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            BrowseAndSetFolder();
        }

        private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            OpenCurrentFolderInExplorer();
        }

        private void TxtLogFolderPath_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            OpenCurrentFolder();
        }

        private void OpenCurrentFolder()
        {
            var folderPath = txtLogFolderPath.Text;
            if (string.IsNullOrEmpty(folderPath))
                return;

            try
            {
                if (Directory.Exists(folderPath))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = folderPath,
                        UseShellExecute = true
                    });
                }
                else
                {
                    MessageBox.Show($"폴더가 존재하지 않습니다:\n{folderPath}", "알림", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"폴더를 열 수 없습니다:\n{ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRefreshDates_Click(object sender, RoutedEventArgs e)
        {
            TriggerDateRefresh();
        }

        private void CboPresets_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cboPresets.SelectedItem != null)
            {
                PresetChanged?.Invoke(this, cboPresets.SelectedItem.ToString() ?? "");
            }
        }

        private void BtnColumnSettings_Click(object sender, RoutedEventArgs e)
        {
            PresetSettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void CboLoadMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateLoadModeControls();
        }

        private void StartTargetCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            UpdateTargetComboTexts();
        }

        private void WatchTargetCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            UpdateTargetComboTexts();
        }

        private void CboTimeRange_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (txtStartTime == null || txtEndTime == null) return;
            if (cboTimeRange.SelectedItem is ComboBoxItem item)
            {
                var content = item.Content?.ToString() ?? "";
                (txtStartTime.Text, txtEndTime.Text) = content switch
                {
                    "오전" => ("06:00", "11:59"),
                    "오후" => ("12:00", "17:59"),
                    "잔업" => ("18:00", "23:59"),
                    var h when h.EndsWith("시") && int.TryParse(h.Replace("시", ""), out int hour) =>
                        ($"{hour:D2}:00", $"{hour:D2}:59"),
                    _ => ("00:00", "23:59")
                };
            }
        }

        private void BtnStartViewer_Click(object sender, RoutedEventArgs e)
        {
            // 유효성 검사
            if (SelectedDate == null)
            {
                MessageBox.Show("날짜를 선택해주세요.", "오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!File.Exists(SelectedDate.FilePath))
            {
                MessageBox.Show($"로그 파일이 존재하지 않습니다:\n{SelectedDate.FilePath}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            StartViewerRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnBrowseFLFolder_Click(object sender, RoutedEventArgs e)
        {
            BrowseAndSetFLFolder();
        }

        private void RbFLFolder_Checked(object sender, RoutedEventArgs e)
        {
            // F/L 폴더 옵션 변경 시 처리 (필요 시)
        }

        #endregion

        #region Private Methods - Date Finding

        private System.Collections.Generic.List<AvailableDate> FindDatesInDefaultFolder(string baseDir)
        {
            var result = new System.Collections.Generic.List<AvailableDate>();
            if (!Directory.Exists(baseDir)) return result;

            // F/L 로그는 별도 처리 (_MMDDYY.log 형식, 년도 정보 없음)
            if (LogType == LogType.FL)
            {
                return FindFLDatesInFolder(baseDir);
            }

            // 모든 LGE GMES 로그 타입을 찾는 패턴 (EVENT, DATA, DEBUG, EXCEPTION)
            var filePattern = new Regex(@"LGE GMES_(?:EVENT|DATA|DEBUG|EXCEPTION)_(\d{2})(\d{2})(\d{4})\.log$", RegexOptions.IgnoreCase);
            // F/L 로그 파일명 패턴: _MMDDYY.log (MM=월, DD=일, YY=시간)
            var flPattern = new Regex(@"_(\d{2})(\d{2})(\d{2})\.log$", RegexOptions.IgnoreCase);
            var dateSet = new System.Collections.Generic.HashSet<DateTime>();

            try
            {
                foreach (var yearDir in Directory.GetDirectories(baseDir))
                {
                    if (!int.TryParse(Path.GetFileName(yearDir), out int year) || year < 2000 || year > 2100) continue;

                    foreach (var monthDir in Directory.GetDirectories(yearDir))
                    {
                        if (!int.TryParse(Path.GetFileName(monthDir), out int month) || month < 1 || month > 12) continue;

                        foreach (var file in Directory.GetFiles(monthDir, "*.log"))
                        {
                            var fileName = Path.GetFileName(file);

                            // EVENT/DATA/EXCEPTION 로그 매칭
                            var match = filePattern.Match(fileName);
                            if (match.Success)
                            {
                                try
                                {
                                    var date = new DateTime(
                                        int.Parse(match.Groups[3].Value),
                                        int.Parse(match.Groups[1].Value),
                                        int.Parse(match.Groups[2].Value));

                                    // 중복 날짜 제거 (같은 날짜의 여러 로그 타입 파일이 있으므로)
                                    if (!dateSet.Contains(date))
                                    {
                                        dateSet.Add(date);
                                        result.Add(new AvailableDate { Date = date, FilePath = file });
                                    }
                                }
                                catch { }
                            }
                            // F/L 로그 매칭 (LGE로 시작하지 않는 파일)
                            else if (!fileName.StartsWith("LGE", StringComparison.OrdinalIgnoreCase))
                            {
                                var flMatch = flPattern.Match(fileName);
                                if (flMatch.Success)
                                {
                                    try
                                    {
                                        int flMonth = int.Parse(flMatch.Groups[1].Value);
                                        int flDay = int.Parse(flMatch.Groups[2].Value);

                                        if (flMonth >= 1 && flMonth <= 12 && flDay >= 1 && flDay <= 31)
                                        {
                                            // 파일 수정 날짜에서 년도 추출
                                            var fileInfo = new FileInfo(file);
                                            int flYear = fileInfo.LastWriteTime.Year;

                                            var date = new DateTime(flYear, flMonth, flDay);

                                            if (!dateSet.Contains(date))
                                            {
                                                dateSet.Add(date);
                                                result.Add(new AvailableDate { Date = date, FilePath = file });
                                            }
                                        }
                                    }
                                    catch { }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return result;
        }


        private System.Collections.Generic.List<AvailableDate> FindDatesInCustomFolder(string folder)
        {
            var result = new System.Collections.Generic.List<AvailableDate>();
            System.Diagnostics.Debug.WriteLine($"📂 FindDatesInCustomFolder: {folder}, LogType: {LogType}");

            if (!Directory.Exists(folder))
            {
                System.Diagnostics.Debug.WriteLine($"❌ 폴더가 존재하지 않음: {folder}");
                return result;
            }

            // F/L 로그는 별도 처리 (_MMDDYY.log 형식, 년도 정보 없음)
            if (LogType == LogType.FL)
            {
                return FindFLDatesInFolder(folder);
            }

            // 모든 LGE GMES 로그 타입을 찾는 패턴 (EVENT, DATA, DEBUG, EXCEPTION)
            var filePattern = new Regex(@"LGE GMES_(?:EVENT|DATA|DEBUG|EXCEPTION)_(\d{2})(\d{2})(\d{4})\.log$", RegexOptions.IgnoreCase);
            // F/L 로그 파일명 패턴: _MMDDYY.log (MM=월, DD=일, YY=시간)
            var flPattern = new Regex(@"_(\d{2})(\d{2})(\d{2})\.log$", RegexOptions.IgnoreCase);
            var dateSet = new System.Collections.Generic.HashSet<DateTime>();

            try
            {
                var files = Directory.GetFiles(folder, "*.log", SearchOption.AllDirectories);
                System.Diagnostics.Debug.WriteLine($"📄 검색된 .log 파일 수: {files.Length}");

                foreach (var file in files)
                {
                    var fileName = Path.GetFileName(file);

                    // EVENT/DATA/EXCEPTION 로그 매칭
                    var match = filePattern.Match(fileName);
                    System.Diagnostics.Debug.WriteLine($"   파일: {fileName}, EVENT/DATA 매치: {match.Success}");

                    if (match.Success)
                    {
                        try
                        {
                            var date = new DateTime(
                                int.Parse(match.Groups[3].Value),
                                int.Parse(match.Groups[1].Value),
                                int.Parse(match.Groups[2].Value));

                            System.Diagnostics.Debug.WriteLine($"   ✅ 파싱된 날짜: {date:yyyy-MM-dd}");

                            // 중복 날짜 제거 (같은 날짜의 여러 로그 타입 파일이 있으므로)
                            if (!dateSet.Contains(date))
                            {
                                dateSet.Add(date);
                                result.Add(new AvailableDate { Date = date, FilePath = file });
                            }
                        }
                        catch { }
                    }
                    // F/L 로그 매칭 (LGE로 시작하지 않는 파일)
                    else if (!fileName.StartsWith("LGE", StringComparison.OrdinalIgnoreCase))
                    {
                        var flMatch = flPattern.Match(fileName);
                        System.Diagnostics.Debug.WriteLine($"   파일: {fileName}, F/L 매치: {flMatch.Success}");

                        if (flMatch.Success)
                        {
                            try
                            {
                                int flMonth = int.Parse(flMatch.Groups[1].Value);
                                int flDay = int.Parse(flMatch.Groups[2].Value);

                                if (flMonth >= 1 && flMonth <= 12 && flDay >= 1 && flDay <= 31)
                                {
                                    // 파일 수정 날짜에서 년도 추출
                                    var fileInfo = new FileInfo(file);
                                    int flYear = fileInfo.LastWriteTime.Year;

                                    var date = new DateTime(flYear, flMonth, flDay);
                                    System.Diagnostics.Debug.WriteLine($"   ✅ F/L 파싱된 날짜: {date:yyyy-MM-dd} (파일 수정일 기준 년도: {flYear})");

                                    if (!dateSet.Contains(date))
                                    {
                                        dateSet.Add(date);
                                        result.Add(new AvailableDate { Date = date, FilePath = file });
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }

                System.Diagnostics.Debug.WriteLine($"📊 최종 결과: {result.Count}개 날짜");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 예외: {ex.Message}");
            }
            return result;
        }

        /// <summary>
        /// F/L 로그 폴더에서 사용 가능한 날짜 찾기
        /// F/L 로그 파일명은 _MMDDYY.log 형식 (YY는 시간, 년도 정보 없음)
        /// 파일 수정 날짜에서 년도를 추출
        /// </summary>
        private System.Collections.Generic.List<AvailableDate> FindFLDatesInFolder(string folder)
        {
            var result = new System.Collections.Generic.List<AvailableDate>();
            if (!Directory.Exists(folder)) return result;

            // F/L 로그 파일명 패턴: _MMDDYY.log (MM=월, DD=일, YY=시간)
            var flPattern = new Regex(@"_(\d{2})(\d{2})(\d{2})\.log$", RegexOptions.IgnoreCase);
            var dateSet = new System.Collections.Generic.HashSet<DateTime>();

            try
            {
                // AllDirectories로 변경하여 하위 폴더도 검색
                foreach (var file in Directory.GetFiles(folder, "*.log", SearchOption.AllDirectories))
                {
                    var fileName = Path.GetFileName(file);

                    // LGE로 시작하는 파일은 제외 (DATA/EVENT 로그)
                    if (fileName.StartsWith("LGE", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var match = flPattern.Match(fileName);
                    if (match.Success)
                    {
                        try
                        {
                            int month = int.Parse(match.Groups[1].Value);
                            int day = int.Parse(match.Groups[2].Value);

                            if (month < 1 || month > 12 || day < 1 || day > 31)
                                continue;

                            // 파일 수정 날짜에서 년도 추출
                            var fileInfo = new FileInfo(file);
                            int year = fileInfo.LastWriteTime.Year;

                            var date = new DateTime(year, month, day);

                            System.Diagnostics.Debug.WriteLine($"📅 F/L 파일 발견: {fileName} → {date:yyyy-MM-dd} (년도: {year}, 경로: {Path.GetDirectoryName(file)})");

                            // 중복 날짜 제거 (같은 날짜의 여러 시간대 파일이 있으므로)
                            if (!dateSet.Contains(date))
                            {
                                dateSet.Add(date);
                                result.Add(new AvailableDate { Date = date, FilePath = file });
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"❌ F/L 파일 파싱 실패: {fileName} - {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ F/L 폴더 검색 실패: {ex.Message}");
            }

            System.Diagnostics.Debug.WriteLine($"📊 F/L 날짜 검색 결과: {result.Count}개");
            return result;
        }

        #endregion
    }
}
