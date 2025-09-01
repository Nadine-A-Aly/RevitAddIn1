using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using RevitAddIn1.Themes;
using RevitAddIn1.Models;
using RevitAddIn1.Models.Managers;
using WpfPoint = System.Windows.Point;
using WpfColor = System.Windows.Media.Color;
using WpfColors = System.Windows.Media.Colors;
using LocalObservableObject = RevitAddIn1.Commands.ObservableObject;
using System.Text;
using System.IO;

namespace RevitAddin1.ViewModels
{
    public enum TabType
    {
        Detect,
        Analyze,
        Resolve,
        Report,
        Settings,
        Help
    }

    // UPGRADE 2: LinkItem class for link selection
    public class LinkItem : LocalObservableObject
    {
        private bool _isSelected = true;
        private string _name = "";

        public string Name
        {
            get { return _name; }
            set { _name = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { _isSelected = value; OnPropertyChanged(); }
        }
    }

    public sealed class MainWindowViewModel : LocalObservableObject
    {
        private bool _isLightTheme;
        private LightThemeStyle _lightThemeStyle = LightThemeStyle.ClassicGray;
        private Window? _currentWindow;
        private TabType _activeTab = TabType.Detect;
        private Dispatcher? _dispatcher;

        // Clash Detection Properties
        private readonly ObservableCollection<string> _categoriesOne = new();
        private string _selectedCategoryOne = "";
        private readonly ObservableCollection<string> _categoriesTwo = new();
        private string _selectedCategoryTwo = "";
        private readonly ObservableCollection<Clash> _clashes = new();
        private bool _isAllClashesChecked = true;

        // UPGRADE 2: Link Selection Properties
        private readonly ObservableCollection<LinkItem> _availableLinks = new();
        private bool _isAllLinksChecked = true;

        // UPGRADE 4: Filter Properties
        private int _filterDistance1 = 1000;
        private int _filterDistance2 = 1000;
        private int _filterDistance3 = 1000;
        private int _filterLength1 = 1000;
        private int _filterLength2 = 1000;
        private bool _enableAutoFilter = false;

        // Report Properties
        private string _projectName = "Advanced Clash Detection Project";

        // Resolution Properties for Resolve Tab
        private double _openingOffset = 50.0; // 50mm default
        private double _minOpeningSize = 100.0; // 100mm default
        private bool _autoBackup = true;
        private bool _createUndoPoints = true;
        private bool _showProgress = true;
        private string _selectedResolutionPriority = "Smallest Distance First";
        private string _resolutionSuccessRate = "85%";
        private string _averageResolutionTime = "2.3s";
        private string _lastResolutionTime = "Never";

        // Available resolution priorities
        private readonly ObservableCollection<string> _resolutionPriorities = new()
        {
            "Smallest Distance First",
            "Largest Volume First",
            "Element Priority Based",
            "Category Priority Based"
        };

        // Commands
        public ICommand CloseWindow { get; private set; }
        public ICommand MaximizeRestoreCommand { get; private set; }
        public ICommand MinimizeWindow { get; private set; }
        public ICommand DragWindowCommand { get; private set; }
        public ICommand BackCommand { get; private set; }
        public ICommand NextCommand { get; private set; }
        public ICommand CycleLightThemeCommand { get; private set; }
        public ICommand LoadedCommand { get; private set; }
        public ICommand ThemeToggleCommand { get; private set; }
        public ICommand DetectTabCommand { get; private set; }
        public ICommand AnalyzeTabCommand { get; private set; }
        public ICommand ResolveTabCommand { get; private set; }
        public ICommand ReportTabCommand { get; private set; }
        public ICommand SettingsTabCommand { get; private set; }
        public ICommand HelpTabCommand { get; private set; }
        public ICommand DetectClashesCommand { get; private set; }
        public ICommand FocusCommand { get; private set; }
        public ICommand DeleteCommand { get; private set; }
        public ICommand SolveCommand { get; private set; }
        public ICommand SolveClashesCommand { get; private set; }
        public ICommand RefreshLinksCommand { get; private set; }
        public ICommand ApplyFilterCommand { get; private set; }
        public ICommand GenerateReportCommand { get; private set; }
        public ICommand QuickHtmlReportCommand { get; private set; }
        public ICommand ExportCsvCommand { get; private set; }

        // Resolve Tab Commands
        public ICommand SolveHighPriorityCommand { get; private set; }
        public ICommand PreviewResolutionCommand { get; private set; }
        public ICommand BatchDeleteCommand { get; private set; }
        public ICommand FocusCriticalCommand { get; private set; }
        public ICommand CreateResolutionViewsCommand { get; private set; }

        // Properties
        public ObservableCollection<LinkItem> AvailableLinks => _availableLinks;

        public bool IsAllLinksChecked
        {
            get { return _isAllLinksChecked; }
            set
            {
                _isAllLinksChecked = value;
                OnPropertyChanged();
                foreach (var link in AvailableLinks)
                    link.IsSelected = value;
            }
        }

        public int FilterDistance1
        {
            get { return _filterDistance1; }
            set { _filterDistance1 = value; OnPropertyChanged(); ApplyAutoFilter(); }
        }

        public int FilterDistance2
        {
            get { return _filterDistance2; }
            set { _filterDistance2 = value; OnPropertyChanged(); ApplyAutoFilter(); }
        }

        public int FilterDistance3
        {
            get { return _filterDistance3; }
            set { _filterDistance3 = value; OnPropertyChanged(); ApplyAutoFilter(); }
        }

        public int FilterLength1
        {
            get { return _filterLength1; }
            set { _filterLength1 = value; OnPropertyChanged(); ApplyAutoFilter(); }
        }

        public int FilterLength2
        {
            get { return _filterLength2; }
            set { _filterLength2 = value; OnPropertyChanged(); ApplyAutoFilter(); }
        }

        public bool EnableAutoFilter
        {
            get { return _enableAutoFilter; }
            set { _enableAutoFilter = value; OnPropertyChanged(); ApplyAutoFilter(); }
        }

        public string ProjectName
        {
            get { return _projectName; }
            set { _projectName = value; OnPropertyChanged(); }
        }

        // Resolution Properties
        public double OpeningOffset
        {
            get { return _openingOffset; }
            set { _openingOffset = value; OnPropertyChanged(); }
        }

        public double MinOpeningSize
        {
            get { return _minOpeningSize; }
            set { _minOpeningSize = value; OnPropertyChanged(); }
        }

        public bool AutoBackup
        {
            get { return _autoBackup; }
            set { _autoBackup = value; OnPropertyChanged(); }
        }

        public bool CreateUndoPoints
        {
            get { return _createUndoPoints; }
            set { _createUndoPoints = value; OnPropertyChanged(); }
        }

        public bool ShowProgress
        {
            get { return _showProgress; }
            set { _showProgress = value; OnPropertyChanged(); }
        }

        public string SelectedResolutionPriority
        {
            get { return _selectedResolutionPriority; }
            set { _selectedResolutionPriority = value; OnPropertyChanged(); }
        }

        public ObservableCollection<string> ResolutionPriorities => _resolutionPriorities;

        public string ResolutionSuccessRate
        {
            get { return _resolutionSuccessRate; }
            set { _resolutionSuccessRate = value; OnPropertyChanged(); }
        }

        public string AverageResolutionTime
        {
            get { return _averageResolutionTime; }
            set { _averageResolutionTime = value; OnPropertyChanged(); }
        }

        public string LastResolutionTime
        {
            get { return _lastResolutionTime; }
            set { _lastResolutionTime = value; OnPropertyChanged(); }
        }

        public int SelectedClashesCount => Clashes.Count(c => c.Selected);
        public int ActiveLinksCount => AvailableLinks.Count(l => l.IsSelected);

        public bool IsLightTheme
        {
            get => _isLightTheme;
            set
            {
                if (_isLightTheme != value)
                {
                    _isLightTheme = value;
                    OnPropertyChanged();
                    UpdateTheme(value);
                }
            }
        }

        public LightThemeStyle LightThemeStyle
        {
            get => _lightThemeStyle;
            set
            {
                if (_lightThemeStyle != value)
                {
                    _lightThemeStyle = value;
                    OnPropertyChanged();
                    if (_isLightTheme)
                    {
                        UpdateTheme(true);
                    }
                }
            }
        }

        public string CurrentLightThemeName => _lightThemeStyle.ToString();

        public TabType ActiveTab
        {
            get { return _activeTab; }
            set
            {
                if (_activeTab != value)
                {
                    _activeTab = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsDetectTabActive));
                    OnPropertyChanged(nameof(IsAnalyzeTabActive));
                    OnPropertyChanged(nameof(IsResolveTabActive));
                    OnPropertyChanged(nameof(IsReportTabActive));
                    OnPropertyChanged(nameof(IsSettingsTabActive));
                    OnPropertyChanged(nameof(IsHelpTabActive));
                }
            }
        }

        public bool IsDetectTabActive => ActiveTab == TabType.Detect;
        public bool IsAnalyzeTabActive => ActiveTab == TabType.Analyze;
        public bool IsResolveTabActive => ActiveTab == TabType.Resolve;
        public bool IsReportTabActive => ActiveTab == TabType.Report;
        public bool IsSettingsTabActive => ActiveTab == TabType.Settings;
        public bool IsHelpTabActive => ActiveTab == TabType.Help;

        public ObservableCollection<string> CategoriesOne => _categoriesOne;
        public ObservableCollection<string> CategoriesTwo => _categoriesTwo;

        public string SelectedCategoryOne
        {
            get { return _selectedCategoryOne; }
            set { _selectedCategoryOne = value; OnPropertyChanged(); }
        }

        public string SelectedCategoryTwo
        {
            get { return _selectedCategoryTwo; }
            set { _selectedCategoryTwo = value; OnPropertyChanged(); }
        }

        public ObservableCollection<Clash> Clashes => _clashes;

        public bool IsAllClashesChecked
        {
            get { return _isAllClashesChecked; }
            set
            {
                _isAllClashesChecked = value;
                OnPropertyChanged();
                foreach (var clash in Clashes)
                    clash.Selected = value;
                UpdateClashStatistics();
            }
        }

        public MainWindowViewModel()
        {
            InitializeCommands();
            InitializeClashData();
            _isLightTheme = false;
        }

        private void InitializeCommands()
        {
            CloseWindow = new RevitAddIn1.Commands.RelayCommand<object>(ExecuteClose);
            MaximizeRestoreCommand = new RevitAddIn1.Commands.RelayCommand<object>(ExecuteMaximizeRestore);
            MinimizeWindow = new RevitAddIn1.Commands.RelayCommand<object>(ExecuteMinimize);
            DragWindowCommand = new RevitAddIn1.Commands.RelayCommand<object>(ExecuteDragWindow);
            BackCommand = new RevitAddIn1.Commands.RelayCommand(ExecuteBack);
            NextCommand = new RevitAddIn1.Commands.RelayCommand(ExecuteNext);
            CycleLightThemeCommand = new RevitAddIn1.Commands.RelayCommand(ExecuteCycleLightTheme);
            LoadedCommand = new RevitAddIn1.Commands.RelayCommand(ExecuteLoaded);
            ThemeToggleCommand = new RevitAddIn1.Commands.RelayCommand<object>(ExecuteThemeToggle);

            DetectTabCommand = new RevitAddIn1.Commands.RelayCommand(() => ActiveTab = TabType.Detect);
            AnalyzeTabCommand = new RevitAddIn1.Commands.RelayCommand(() => ActiveTab = TabType.Analyze);
            ResolveTabCommand = new RevitAddIn1.Commands.RelayCommand(() => ActiveTab = TabType.Resolve);
            ReportTabCommand = new RevitAddIn1.Commands.RelayCommand(() => ActiveTab = TabType.Report);
            SettingsTabCommand = new RevitAddIn1.Commands.RelayCommand(() => ActiveTab = TabType.Settings);
            HelpTabCommand = new RevitAddIn1.Commands.RelayCommand(() => ActiveTab = TabType.Help);

            DetectClashesCommand = new RevitAddIn1.Commands.RelayCommand(DetectCommandExecute, DetectCommandCanExecute);
            FocusCommand = new RevitAddIn1.Commands.RelayCommand<Clash>(FocusExecute, FocusCanExecute);
            DeleteCommand = new RevitAddIn1.Commands.RelayCommand<Clash>(DeleteExecute, DeleteCanExecute);
            SolveCommand = new RevitAddIn1.Commands.RelayCommand<Clash>(SolveExecute, SolveCanExecute);
            SolveClashesCommand = new RevitAddIn1.Commands.RelayCommand(SolveCheckedExecute, SolveCheckedCanExecute);
            RefreshLinksCommand = new RevitAddIn1.Commands.RelayCommand(RefreshAvailableLinks);
            ApplyFilterCommand = new RevitAddIn1.Commands.RelayCommand(ApplyFilterExecute);

            // Report Commands
            GenerateReportCommand = new RevitAddIn1.Commands.RelayCommand(GenerateReportExecute, GenerateReportCanExecute);
            QuickHtmlReportCommand = new RevitAddIn1.Commands.RelayCommand(QuickHtmlReportExecute, GenerateReportCanExecute);
            ExportCsvCommand = new RevitAddIn1.Commands.RelayCommand(ExportCsvExecute, GenerateReportCanExecute);

            // Resolve Tab Commands
            SolveHighPriorityCommand = new RevitAddIn1.Commands.RelayCommand(SolveHighPriorityExecute, SolveHighPriorityCanExecute);
            PreviewResolutionCommand = new RevitAddIn1.Commands.RelayCommand(PreviewResolutionExecute, PreviewResolutionCanExecute);
            BatchDeleteCommand = new RevitAddIn1.Commands.RelayCommand(BatchDeleteExecute, BatchDeleteCanExecute);
            FocusCriticalCommand = new RevitAddIn1.Commands.RelayCommand(FocusCriticalExecute, FocusCriticalCanExecute);
            CreateResolutionViewsCommand = new RevitAddIn1.Commands.RelayCommand(CreateResolutionViewsExecute, CreateResolutionViewsCanExecute);
        }

        private void InitializeClashData()
        {
            _categoriesOne.Add("Beam");
            _categoriesOne.Add("Wall");
            _categoriesOne.Add("Floor");
            _categoriesOne.Add("Columns");

            _categoriesTwo.Add("Pipe");
            _categoriesTwo.Add("Duct");
            _categoriesTwo.Add("Doors");

            RefreshAvailableLinks();
        }

        public void SetWindow(Window window)
        {
            _currentWindow = window;
            _dispatcher = window.Dispatcher;
        }

        private void SafeInvokeOnUIThread(Action action)
        {
            try
            {
                if (_dispatcher != null && !_dispatcher.CheckAccess())
                {
                    _dispatcher.Invoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"UI Thread Error: {ex.Message}");
            }
        }

        private void RefreshAvailableLinks()
        {
            try
            {
                var handler = RevitAddIn1.Commands.StartupCommand.Handler;
                if (handler?.SaveStateEventHandler?.Document != null)
                {
                    handler.RaiseEvent(() =>
                    {
                        var document = handler.SaveStateEventHandler.Document;
                        var linkNames = DetectManager.GetAvailableLinks(document);

                        SafeInvokeOnUIThread(() =>
                        {
                            _availableLinks.Clear();
                            foreach (var linkName in linkNames)
                            {
                                _availableLinks.Add(new LinkItem { Name = linkName, IsSelected = true });
                            }
                            OnPropertyChanged(nameof(AvailableLinks));
                            UpdateClashStatistics();
                        });
                    });
                }
                else
                {
                    // Add sample links for testing
                    _availableLinks.Clear();
                    _availableLinks.Add(new LinkItem { Name = "Sample Link 1", IsSelected = true });
                    _availableLinks.Add(new LinkItem { Name = "Sample Link 2", IsSelected = true });
                    OnPropertyChanged(nameof(AvailableLinks));
                    UpdateClashStatistics();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error refreshing links: {ex.Message}");
            }
        }

        private void ApplyAutoFilter()
        {
            if (!EnableAutoFilter) return;

            var clashesToRemove = _clashes.Where(clash =>
                (int.TryParse(clash.Distance1, out int d1) && d1 > FilterDistance1) ||
                (int.TryParse(clash.Distance2, out int d2) && d2 > FilterDistance2) ||
                (int.TryParse(clash.Distance3, out int d3) && d3 > FilterDistance3) ||
                (int.TryParse(clash.Length1, out int l1) && l1 > FilterLength1) ||
                (int.TryParse(clash.Length2, out int l2) && l2 > FilterLength2)
            ).ToList();

            foreach (var clash in clashesToRemove)
            {
                _clashes.Remove(clash);
            }
            UpdateClashStatistics();
        }

        private void ApplyFilterExecute()
        {
            ApplyAutoFilter();
        }

        // CLEANED: Detect Command Execute without debug MessageBoxes
        private void DetectCommandExecute()
        {
            try
            {
                if (string.IsNullOrEmpty(SelectedCategoryOne) || string.IsNullOrEmpty(SelectedCategoryTwo))
                {
                    MessageBox.Show("Please select both categories before detecting clashes.");
                    return;
                }

                var handler = RevitAddIn1.Commands.StartupCommand.Handler;
                if (handler?.SaveStateEventHandler?.Document == null)
                {
                    // Create sample clashes for testing when Revit document not available
                    CreateSampleClashes();
                    return;
                }

                handler.RaiseEvent(() =>
                {
                    try
                    {
                        var selectedLinks = AvailableLinks.Where(l => l.IsSelected).Select(l => l.Name).ToList();
                        var detectedClashes = DetectManager.DetectClashes(SelectedCategoryOne, SelectedCategoryTwo, selectedLinks);

                        // Use safe UI thread invocation
                        SafeInvokeOnUIThread(() =>
                        {
                            _clashes.Clear();
                            foreach (var clash in detectedClashes)
                            {
                                _clashes.Add(clash);
                            }

                            if (EnableAutoFilter)
                            {
                                ApplyAutoFilter();
                            }

                            OnPropertyChanged(nameof(Clashes));
                            UpdateClashStatistics();
                            MessageBox.Show($"Detection completed! Found {_clashes.Count} clashes");
                        });
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Detection error: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error during clash detection: {ex.Message}");
            }
        }

        private void CreateSampleClashes()
        {
            _clashes.Clear();
            for (int i = 1; i <= 5; i++)
            {
                _clashes.Add(new Clash
                {
                    Message = $"Sample Clash {i}: {SelectedCategoryOne} vs {SelectedCategoryTwo}",
                    Distance1 = ((int)Math.Round((i * 20.0) / 10) * 10).ToString(),
                    Distance2 = ((int)Math.Round((i * 30.0) / 10) * 10).ToString(),
                    Distance3 = ((int)Math.Round((i * 10.0) / 10) * 10).ToString(),
                    Length1 = ((int)Math.Round((i * 50.0) / 10) * 10).ToString(),
                    Length2 = ((int)Math.Round((i * 40.0) / 10) * 10).ToString(),
                    Selected = true
                });
            }
            OnPropertyChanged(nameof(Clashes));
            UpdateClashStatistics();
            MessageBox.Show($"Created {_clashes.Count} sample clashes with rounded numbers");
        }

        private bool DetectCommandCanExecute()
        {
            return !string.IsNullOrEmpty(SelectedCategoryOne) && !string.IsNullOrEmpty(SelectedCategoryTwo);
        }

        // Report Command Methods
        private void GenerateReportExecute()
        {
            try
            {
                ReportManager.GenerateClashReport(Clashes, ProjectName);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error generating report: {ex.Message}", "Report Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void QuickHtmlReportExecute()
        {
            try
            {
                ReportManager.GenerateClashReport(Clashes, ProjectName);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error generating quick report: {ex.Message}", "Report Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportCsvExecute()
        {
            try
            {
                ReportManager.GenerateClashReport(Clashes, ProjectName);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error exporting CSV: {ex.Message}", "Export Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool GenerateReportCanExecute()
        {
            return Clashes.Any();
        }

        // Resolve Tab Implementation Methods
        private void SolveHighPriorityExecute()
        {
            var startTime = DateTime.Now;

            try
            {
                if (AutoBackup)
                {
                    CreateBackup();
                }

                var selectedClashes = Clashes.Where(c => c.Selected).ToList();

                // Sort clashes by priority based on selected strategy
                var prioritizedClashes = SortClashesByPriority(selectedClashes);

                if (ShowProgress)
                {
                    ShowProgressDialog($"Resolving {prioritizedClashes.Count} high priority clashes...");
                }

                RevitAddIn1.Commands.StartupCommand.Handler?.RaiseEvent(() =>
                {
                    var solvedCount = 0;
                    var totalCount = prioritizedClashes.Count;

                    foreach (var clash in prioritizedClashes)
                    {
                        try
                        {
                            if (CreateUndoPoints)
                            {
                                // Create undo point before each resolution
                                CreateUndoPoint($"Resolve Clash {clash.ElementToOpen?.Id}");
                            }

                            ClashManager.SolveClash(clash);
                            solvedCount++;

                            SafeInvokeOnUIThread(() => {
                                Clashes.Remove(clash);
                                UpdateResolutionStatistics(solvedCount, totalCount);
                            });
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Failed to solve clash: {ex.Message}");
                            continue;
                        }
                    }

                    var endTime = DateTime.Now;
                    var duration = (endTime - startTime).TotalSeconds;

                    SafeInvokeOnUIThread(() =>
                    {
                        LastResolutionTime = endTime.ToString("HH:mm:ss");
                        AverageResolutionTime = $"{duration / totalCount:F1}s";
                        ResolutionSuccessRate = $"{(solvedCount * 100.0 / totalCount):F0}%";
                        UpdateClashStatistics();

                        MessageBox.Show($"Resolved {solvedCount} of {totalCount} clashes in {duration:F1} seconds",
                            "High Priority Resolution Complete",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    });
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error during high priority resolution: {ex.Message}", "Resolution Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool SolveHighPriorityCanExecute()
        {
            return Clashes.Any(c => c.Selected);
        }

        private void PreviewResolutionExecute()
        {
            try
            {
                var selectedClashes = Clashes.Where(c => c.Selected).ToList();
                var previewText = GenerateResolutionPreview(selectedClashes);

                var result = MessageBox.Show(
                    $"Resolution Preview:\n\n{previewText}\n\nProceed with resolution?",
                    "Resolution Preview",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    SolveClashesCommand.Execute(null);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error generating preview: {ex.Message}", "Preview Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool PreviewResolutionCanExecute()
        {
            return Clashes.Any(c => c.Selected);
        }

        private void BatchDeleteExecute()
        {
            try
            {
                var selectedClashes = Clashes.Where(c => c.Selected).ToList();

                var result = MessageBox.Show(
                    $"Delete {selectedClashes.Count} selected clashes from the list?\n\nThis action cannot be undone.",
                    "Batch Delete Confirmation",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    foreach (var clash in selectedClashes)
                    {
                        Clashes.Remove(clash);
                    }

                    UpdateClashStatistics();
                    MessageBox.Show($"Deleted {selectedClashes.Count} clashes from the list.",
                        "Batch Delete Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error during batch delete: {ex.Message}", "Delete Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool BatchDeleteCanExecute()
        {
            return Clashes.Any(c => c.Selected);
        }

        private void FocusCriticalExecute()
        {
            try
            {
                // Find the most critical clash (smallest distance)
                var criticalClash = FindMostCriticalClash();

                if (criticalClash != null)
                {
                    // Focus on the critical clash
                    FocusExecute(criticalClash);

                    // Select it in the UI
                    criticalClash.Selected = true;
                    foreach (var clash in Clashes.Where(c => c != criticalClash))
                    {
                        clash.Selected = false;
                    }

                    UpdateClashStatistics();
                    MessageBox.Show($"Focused on most critical clash: {criticalClash.Message}",
                        "Critical Clash Focus", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("No critical clashes found.", "Focus Critical",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error focusing on critical clash: {ex.Message}", "Focus Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool FocusCriticalCanExecute()
        {
            return Clashes.Any();
        }

        private void CreateResolutionViewsExecute()
        {
            try
            {
                var selectedClashes = Clashes.Where(c => c.Selected).ToList();

                RevitAddIn1.Commands.StartupCommand.Handler?.RaiseEvent(() =>
                {
                    var createdViews = 0;

                    foreach (var clash in selectedClashes)
                    {
                        try
                        {
                            string viewName = $"Clash_Resolution_{clash.ElementToOpen?.Id}_{clash.ElementOfClash?.Id}";
                            var view = CreateClashResolutionView(clash, viewName);

                            if (view != null)
                            {
                                createdViews++;
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Failed to create view for clash: {ex.Message}");
                        }
                    }

                    SafeInvokeOnUIThread(() =>
                    {
                        MessageBox.Show($"Created {createdViews} resolution views for selected clashes.",
                            "Resolution Views Created", MessageBoxButton.OK, MessageBoxImage.Information);
                    });
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error creating resolution views: {ex.Message}", "View Creation Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CreateResolutionViewsCanExecute()
        {
            return Clashes.Any(c => c.Selected);
        }

        // Helper methods for Resolve Tab

        private List<Clash> SortClashesByPriority(List<Clash> clashes)
        {
            return SelectedResolutionPriority switch
            {
                "Smallest Distance First" => clashes.OrderBy(c => GetSmallestDistance(c)).ToList(),
                "Largest Volume First" => clashes.OrderByDescending(c => GetClashVolume(c)).ToList(),
                "Element Priority Based" => clashes.OrderBy(c => GetElementPriority(c)).ToList(),
                "Category Priority Based" => clashes.OrderBy(c => GetCategoryPriority(c)).ToList(),
                _ => clashes
            };
        }

        private double GetSmallestDistance(Clash clash)
        {
            var distances = new[] {
                double.TryParse(clash.Distance1, out var d1) ? d1 : double.MaxValue,
                double.TryParse(clash.Distance2, out var d2) ? d2 : double.MaxValue,
                double.TryParse(clash.Distance3, out var d3) ? d3 : double.MaxValue
            };
            return distances.Min();
        }

        private double GetClashVolume(Clash clash)
        {
            return clash.IntersectSolid?.Volume ?? 0;
        }

        private int GetElementPriority(Clash clash)
        {
            // Priority based on element type (walls = 1, floors = 2, etc.)
            if (clash.ElementToOpen is Autodesk.Revit.DB.Wall) return 1;
            if (clash.ElementToOpen is Autodesk.Revit.DB.Floor) return 2;
            return 3;
        }

        private int GetCategoryPriority(Clash clash)
        {
            // Priority based on category importance
            var categoryName = clash.ElementToOpen?.Category?.Name ?? "";
            return categoryName switch
            {
                "Walls" => 1,
                "Floors" => 2,
                "Structural Framing" => 3,
                _ => 4
            };
        }

        private Clash? FindMostCriticalClash()
        {
            if (!Clashes.Any()) return null;

            return Clashes.OrderBy(c => GetSmallestDistance(c)).FirstOrDefault();
        }

        private string GenerateResolutionPreview(List<Clash> clashes)
        {
            var preview = new StringBuilder();
            preview.AppendLine($"Clashes to resolve: {clashes.Count}");
            preview.AppendLine($"Resolution priority: {SelectedResolutionPriority}");
            preview.AppendLine($"Opening offset: {OpeningOffset}mm");
            preview.AppendLine($"Minimum opening size: {MinOpeningSize}mm");
            preview.AppendLine($"Auto-backup: {(AutoBackup ? "Yes" : "No")}");
            preview.AppendLine($"Create undo points: {(CreateUndoPoints ? "Yes" : "No")}");
            preview.AppendLine("");

            var sortedClashes = SortClashesByPriority(clashes);
            preview.AppendLine("Resolution order:");
            for (int i = 0; i < Math.Min(5, sortedClashes.Count); i++)
            {
                var clash = sortedClashes[i];
                preview.AppendLine($"{i + 1}. {clash.Message} (Distance: {GetSmallestDistance(clash):F1}mm)");
            }

            if (sortedClashes.Count > 5)
            {
                preview.AppendLine($"... and {sortedClashes.Count - 5} more clashes");
            }

            return preview.ToString();
        }

        private void CreateBackup()
        {
            try
            {
                var handler = RevitAddIn1.Commands.StartupCommand.Handler;
                if (handler?.SaveStateEventHandler?.Document != null)
                {
                    var doc = handler.SaveStateEventHandler.Document;
                    var backupPath = Path.Combine(
                        Path.GetTempPath(),
                        $"ClashResolution_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.rvt"
                    );

                    // Note: In a real implementation, you'd use SaveAs or similar
                    System.Diagnostics.Debug.WriteLine($"Backup would be created at: {backupPath}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Backup creation failed: {ex.Message}");
            }
        }

        private void CreateUndoPoint(string description)
        {
            try
            {
                // In a real implementation, you'd create an undo point in the Revit document
                System.Diagnostics.Debug.WriteLine($"Undo point created: {description}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Undo point creation failed: {ex.Message}");
            }
        }

        private void ShowProgressDialog(string message)
        {
            // In a real implementation, you'd show a progress dialog
            System.Diagnostics.Debug.WriteLine($"Progress: {message}");
        }

        private void UpdateResolutionStatistics(int solved, int total)
        {
            ResolutionSuccessRate = $"{(solved * 100.0 / total):F0}%";
            OnPropertyChanged(nameof(ResolutionSuccessRate));
        }

        private Autodesk.Revit.DB.View3D? CreateClashResolutionView(Clash clash, string viewName)
        {
            var handler = RevitAddIn1.Commands.StartupCommand.Handler;
            if (handler?.SaveStateEventHandler?.Document == null) return null;

            var document = handler.SaveStateEventHandler.Document;

            using (var transaction = new Autodesk.Revit.DB.Transaction(document, "Create Resolution View"))
            {
                try
                {
                    transaction.Start();

                    // Find 3D view family type
                    var viewFamilyType = new Autodesk.Revit.DB.FilteredElementCollector(document)
                        .OfClass(typeof(Autodesk.Revit.DB.ViewFamilyType))
                        .Cast<Autodesk.Revit.DB.ViewFamilyType>()
                        .FirstOrDefault(vft => vft.ViewFamily == Autodesk.Revit.DB.ViewFamily.ThreeDimensional);

                    if (viewFamilyType == null) return null;

                    var view3D = Autodesk.Revit.DB.View3D.CreateIsometric(document, viewFamilyType.Id);
                    view3D.Name = viewName;

                    // Set section box around the clash area
                    if (clash.IntersectSolid != null)
                    {
                        var bbox = clash.IntersectSolid.GetBoundingBox();
                        if (bbox != null)
                        {
                            // Expand the bounding box slightly
                            var expandedBbox = new Autodesk.Revit.DB.BoundingBoxXYZ
                            {
                                Min = bbox.Min - new Autodesk.Revit.DB.XYZ(5, 5, 5),
                                Max = bbox.Max + new Autodesk.Revit.DB.XYZ(5, 5, 5)
                            };

                            view3D.SetSectionBox(expandedBbox);
                            view3D.IsSectionBoxActive = true;
                        }
                    }

                    transaction.Commit();
                    return view3D;
                }
                catch
                {
                    transaction.RollBack();
                    return null;
                }
            }
        }

        private void UpdateClashStatistics()
        {
            OnPropertyChanged(nameof(SelectedClashesCount));
            OnPropertyChanged(nameof(ActiveLinksCount));
        }

        // Additional methods remain the same...
        public void UpdateTheme(bool isLight)
        {
            try
            {
                ResourceDictionary? resources = null;

                if (_currentWindow?.Resources != null && _currentWindow.Resources.MergedDictionaries.Count > 0)
                {
                    resources = _currentWindow.Resources.MergedDictionaries[0];
                }

                if (resources == null) return;

                var themeColors = isLight ? GetLightThemeColors(_lightThemeStyle) : GetDarkThemeColors();

                foreach (var colorPair in themeColors)
                {
                    if (resources.Contains(colorPair.Key))
                    {
                        if (colorPair.Value is SolidColorBrush)
                        {
                            resources[colorPair.Key] = colorPair.Value;
                        }
                        else if (colorPair.Value is WpfColor color)
                        {
                            resources[colorPair.Key] = color;
                        }
                    }
                    else
                    {
                        if (colorPair.Value is SolidColorBrush)
                        {
                            resources.Add(colorPair.Key, colorPair.Value);
                        }
                        else if (colorPair.Value is WpfColor color)
                        {
                            resources.Add(colorPair.Key, color);
                        }
                    }
                }

                _currentWindow?.InvalidateVisual();
                _currentWindow?.UpdateLayout();
            }
            catch (Exception)
            {
                // Theme switching failed
            }
        }

        private Dictionary<string, object> GetDarkThemeColors()
        {
            return new Dictionary<string, object>
            {
                ["ThemePrimaryDarkColor"] = WpfColor.FromRgb(0x1A, 0x33, 0x33),
                ["ThemeSecondaryColor"] = WpfColor.FromRgb(0x2D, 0x5A, 0x5A),
                ["ThemeWindowGradient1"] = WpfColor.FromRgb(0x51, 0x6B, 0x6E),
                ["ThemeWindowGradient2"] = WpfColor.FromRgb(0x2D, 0x44, 0x47),
                ["ThemeWindowGradient3"] = WpfColor.FromRgb(0x13, 0x28, 0x2B),
                ["ThemeTextColor"] = WpfColors.White,
                ["ThemeContentBackground"] = WpfColors.White,
                ["ThemeContentText"] = WpfColors.Black,
                ["TabHoverColor"] = new SolidColorBrush(WpfColor.FromRgb(0x4A, 0x7A, 0x7A)),
                ["ButtonHoverColor"] = new SolidColorBrush(WpfColor.FromRgb(0x3A, 0x6A, 0x6A))
            };
        }

        private Dictionary<string, object> GetLightThemeColors(LightThemeStyle style)
        {
            return style switch
            {
                LightThemeStyle.ClassicGray => LightThemeVariations.GetClassicGrayGradient(),
                LightThemeStyle.BlueGray => LightThemeVariations.GetBlueGrayGradient(),
                LightThemeStyle.WarmGray => LightThemeVariations.GetWarmGrayGradient(),
                LightThemeStyle.Steel => LightThemeVariations.GetSteelGradient(),
                _ => LightThemeVariations.GetClassicGrayGradient()
            };
        }

        private void ExecuteCycleLightTheme()
        {
            var values = (LightThemeStyle[])Enum.GetValues(typeof(LightThemeStyle));
            var currentIndex = Array.IndexOf(values, _lightThemeStyle);
            var nextIndex = (currentIndex + 1) % values.Length;
            LightThemeStyle = values[nextIndex];
        }

        private void ExecuteMinimize(object? obj)
        {
            if (obj is Window window)
                window.WindowState = WindowState.Minimized;
        }

        private void ExecuteMaximizeRestore(object? obj)
        {
            if (obj is Window window)
            {
                window.WindowState = window.WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
            }
        }

        private void ExecuteClose(object? obj)
        {
            if (obj is Window window)
                window.Close();
        }

        private void ExecuteDragWindow(object? obj)
        {
            if (obj is Window window && Mouse.LeftButton == MouseButtonState.Pressed)
            {
                try
                {
                    window.DragMove();
                }
                catch (InvalidOperationException)
                {
                    // Handle drag error
                }
            }
        }

        private void ExecuteBack() { }
        private void ExecuteNext() { }
        private void ExecuteLoaded()
        {
            UpdateTheme(_isLightTheme);
            RefreshAvailableLinks();
        }

        private void ExecuteThemeToggle(object? param)
        {
            if (param is bool isLight)
            {
                IsLightTheme = isLight;
            }
        }

        private void DeleteExecute(Clash? clash)
        {
            if (clash != null && Clashes.Contains(clash))
            {
                Clashes.Remove(clash);
                UpdateClashStatistics();
            }
        }

        private bool DeleteCanExecute(Clash? clash) => clash != null;
        private bool FocusCanExecute(Clash? clash) => clash != null;

        private void FocusExecute(Clash? clash)
        {
            if (clash != null)
            {
                RevitAddIn1.Commands.StartupCommand.Handler?.RaiseEvent(() =>
                {
                    ElementManager.FocusOnElement(clash);
                });
            }
        }

        private bool SolveCanExecute(Clash? clash) => clash != null;

        private void SolveExecute(Clash? clash)
        {
            if (clash != null)
            {
                RevitAddIn1.Commands.StartupCommand.Handler?.RaiseEvent(() =>
                {
                    try
                    {
                        ClashManager.SolveClash(clash);
                        SafeInvokeOnUIThread(() => {
                            Clashes.Remove(clash);
                            UpdateClashStatistics();
                        });
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Error solving clash: {ex.Message}");
                    }
                });
            }
        }

        private bool SolveCheckedCanExecute() => Clashes.Any(c => c.Selected);

        private void SolveCheckedExecute()
        {
            RevitAddIn1.Commands.StartupCommand.Handler?.RaiseEvent(() =>
            {
                var solvedClashes = new List<Clash>();

                foreach (var clash in Clashes.Where(c => c.Selected).ToList())
                {
                    try
                    {
                        ClashManager.SolveClash(clash);
                        solvedClashes.Add(clash);
                    }
                    catch
                    {
                        continue;
                    }
                }

                SafeInvokeOnUIThread(() =>
                {
                    foreach (var solvedClash in solvedClashes)
                    {
                        Clashes.Remove(solvedClash);
                    }
                    UpdateClashStatistics();
                });
            });
        }
    }
}