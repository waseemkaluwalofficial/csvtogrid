using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using CsvToGrid.Commands;
using CsvToGrid.Models;
using CsvToGrid.Services;

namespace CsvToGrid;

public sealed class MainViewModel
{
    private readonly CsvDataService _csvService = new CsvDataService();
    private readonly ImageService _imageService = new ImageService();
    private readonly ICommand _loadTargetDataCommand;
    private string? _folder;

    public MainViewModel()
    {
        TargetData = new TargetDataViewModel(_csvService);
        Targets = new TargetsViewModel(_csvService);
        Results = new ResultsViewModel(_csvService);
        Images = new ImageViewModel(_imageService);
        _loadTargetDataCommand = new RelayCommand(LoadFolder);
        Targets.SelectionChanged += TargetSelectionChanged;
    }

    public TargetDataViewModel TargetData { get; }
    public TargetsViewModel Targets { get; }
    public ResultsViewModel Results { get; }
    public ImageViewModel Images { get; }
    public ICommand LoadTargetDataCommand { get { return _loadTargetDataCommand; } }

    public void LoadImagesForRow(DataRow row)
    {
        Images.Load(row, _folder);
    }

    public void SelectTarget(string name)
    {
        Targets.SelectTarget(name);
        Results.Load(_folder, Targets.SelectedTargetName, Targets.SelectedResultName);
        Results.ShowSelected(Targets.TargetChoices);
        TargetData.SelectMatchingRow(Targets.SelectedTargetData, Targets.TargetChoices, null, false);
    }

    private void LoadFolder()
    {
        OpenFolderDialog dialog = new OpenFolderDialog();
        dialog.Title = "Select a folder containing TargetData.csv";
        if (dialog.ShowDialog() != true)
            return;

        _folder = dialog.FolderName;
        TargetData.Load(_folder);
        Images.Load(null, _folder);
        Targets.Load(_folder);
        Results.Load(_folder, Targets.SelectedTargetName, Targets.SelectedResultName);
        Results.ShowSelected(Targets.TargetChoices);
    }

    private void TargetSelectionChanged(TargetChoice? changedChoice, bool isSelected)
    {
        Results.ShowSelected(Targets.TargetChoices);
        TargetData.SelectMatchingRow(Targets.SelectedTargetData, Targets.TargetChoices, changedChoice, isSelected);
    }
}

public sealed class ImageViewModel : ViewModelBase
{
    private readonly ImageService _imageService;
    private BitmapImage? _selectedImage;

    public ImageViewModel(ImageService imageService)
    {
        _imageService = imageService;
    }

    public ObservableCollection<ShotImage> SelectedShotImages { get; } = new ObservableCollection<ShotImage>();
    public bool HasSingleShotImage { get { return SelectedShotImages.Count == 1; } }
    public bool HasMultipleShotImages { get { return SelectedShotImages.Count > 1; } }
    public BitmapImage? SelectedImage
    {
        get { return _selectedImage; }
        private set { SetProperty(ref _selectedImage, value, nameof(SelectedImage)); }
    }

    public void Load(DataRow? row, string? folder)
    {
        SelectedShotImages.Clear();
        if (row != null && !string.IsNullOrWhiteSpace(folder))
        {
            List<string> imagePaths = _imageService.FindRowImages(folder, row);
            List<string> unreadableImages = new List<string>();
            foreach (string path in imagePaths)
            {
                string errorMessage;
                BitmapImage? bitmap = _imageService.TryLoadImage(path, out errorMessage);
                if (bitmap != null)
                {
                    SelectedShotImages.Add(new ShotImage(path, bitmap));
                }
                else
                {
                    string imageName = Path.GetFileName(path);
                    unreadableImages.Add($"{imageName}: {errorMessage}");
                }
            }

            if (unreadableImages.Count > 0)
            {
                string errorList = string.Join(Environment.NewLine, unreadableImages);
                MessageBox.Show($"Some images could not be opened:\n{errorList}",
                    "Image load warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        if (SelectedShotImages.Count == 1)
            SelectedImage = SelectedShotImages[0].Bitmap;
        else
            SelectedImage = null;

        OnPropertyChanged(nameof(HasSingleShotImage));
        OnPropertyChanged(nameof(HasMultipleShotImages));
    }
}

public sealed class ResultsViewModel : ViewModelBase
{
    private readonly CsvDataService _csvService;
    private DataTable? _source;
    private DataView? _csvData;
    private string _label = string.Empty;

    public ResultsViewModel(CsvDataService csvService)
    {
        _csvService = csvService;
    }

    public DataView? CsvData
    {
        get { return _csvData; }
        private set { SetProperty(ref _csvData, value, nameof(CsvData)); }
    }

    public string ResultsLabel
    {
        get { return _label; }
        private set { SetProperty(ref _label, value, nameof(ResultsLabel)); }
    }

    public void Load(string? folder, string targetName, string resultName)
    {
        ResultsLabel = $"Showing results for {targetName} ({resultName})";
        _source = null;
        CsvData = null;
        if (string.IsNullOrWhiteSpace(folder))
            return;

        string? path = _csvService.FindDataFile(folder, resultName, includePluralName: true);
        if (path == null)
        {
            MessageBox.Show($"{resultName} data file was not found in the selected folder.",
                "Results file not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _source = _csvService.ReadResult(path);
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Could not load {Path.GetFileName(path)}.\n\n{exception.Message}",
                "Results load failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void ShowSelected(IEnumerable<TargetChoice> choices)
    {
        if (_source == null)
        {
            CsvData = null;
            return;
        }

        DataColumn? inspectionColumn = CsvDataService.FindColumn(_source, "InspectionTarget");
        DataColumn? specificColumn = CsvDataService.FindColumn(_source, "Specific No");
        if (inspectionColumn == null)
        {
            CsvData = _source.Clone().DefaultView;
            return;
        }

        DataTable result = _source.Clone();
        foreach (DataRow row in _source.Rows)
        {
            string inspection = CsvDataService.Text(row[inspectionColumn]);
            string specific = string.Empty;
            if (specificColumn != null)
                specific = CsvDataService.Text(row[specificColumn]);

            foreach (TargetChoice choice in choices)
            {
                if (!choice.IsChecked)
                    continue;

                bool matches;
                if (specificColumn != null && !string.IsNullOrWhiteSpace(choice.SpecificNo))
                    matches = CsvDataService.SameText(choice.SpecificNo, specific);
                else
                    matches = CsvDataService.SameText(choice.InspectionTarget, inspection);

                if (!matches)
                    continue;

                result.ImportRow(row);
                break;
            }
        }

        CsvData = result.DefaultView;
    }
}

public sealed class TargetDataViewModel : ViewModelBase
{
    private readonly CsvDataService _csvService;
    private DataView? _csvData;
    private DataRowView? _selectedRow;
    private string _filterText = string.Empty;

    public TargetDataViewModel(CsvDataService csvService)
    {
        _csvService = csvService;
    }

    public DataView? CsvData
    {
        get { return _csvData; }
        private set { SetProperty(ref _csvData, value, nameof(CsvData)); }
    }

    public DataRowView? SelectedRow
    {
        get { return _selectedRow; }
        set { SetProperty(ref _selectedRow, value, nameof(SelectedRow)); }
    }

    public string FilterText
    {
        get { return _filterText; }
        set
        {
            if (SetProperty(ref _filterText, value, nameof(FilterText)))
                FilterRows();
        }
    }

    public string? SourceCsvPath { get; private set; }

    public void Load(string folder)
    {
        string path = Path.Combine(folder, "TargetData.csv");
        SourceCsvPath = path;
        SelectedRow = null;
        CsvData = null;

        if (!File.Exists(path))
        {
            MessageBox.Show("TargetData.csv was not found in the selected folder.",
                "Target data file not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            DataTable table = _csvService.ReadTargetData(path);
            CsvData = table.DefaultView;
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Could not load TargetData.csv.\n\n{exception.Message}",
                "Target data load failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void SelectMatchingRow(DataTable? inspectionData, IEnumerable<TargetChoice> choices,
        TargetChoice? changedChoice, bool isSelected)
    {
        DataView? targetView = CsvData;
        if (inspectionData == null || targetView == null || targetView.Table == null)
        {
            SelectedRow = null;
            return;
        }

        DataTable targetTable = targetView.Table;
        DataColumn? inspectionColumn = CsvDataService.FindColumn(inspectionData, "InspectionTarget");
        DataColumn? specificColumn = CsvDataService.FindColumn(inspectionData, "Specific No");
        DataColumn? shotColumn = CsvDataService.FindColumn(targetTable, "Shot Number");
        DataColumn? coordinateColumn = CsvDataService.FindColumn(targetTable, "Coordinate ID");
        if (inspectionColumn == null || shotColumn == null || coordinateColumn == null)
        {
            SelectedRow = null;
            return;
        }

        List<TargetChoice> selected = new List<TargetChoice>();
        foreach (TargetChoice choice in choices)
        {
            if (choice.IsChecked && !ReferenceEquals(choice, changedChoice))
                selected.Add(choice);
        }

        if (isSelected && changedChoice != null)
            selected.Insert(0, changedChoice);

        foreach (TargetChoice choice in selected)
        {
            DataRow? target = FindInspectionRow(inspectionData, inspectionColumn, specificColumn, choice);
            if (target == null)
                continue;

            foreach (DataColumn shot in inspectionData.Columns)
            {
                if (!shot.ColumnName.StartsWith("Shotid", StringComparison.OrdinalIgnoreCase))
                    continue;

                string suffix = shot.ColumnName.Substring("Shotid".Length);
                DataColumn? coordinate = CsvDataService.FindColumn(inspectionData, $"CoordId{suffix}");
                if (coordinate == null)
                    continue;

                string shotText = CsvDataService.Text(target[shot]);
                string coordinateText = CsvDataService.Text(target[coordinate]);
                bool hasShotNumber = int.TryParse(shotText, out int shotId);
                bool hasCoordinateId = int.TryParse(coordinateText, out int coordinateId);
                if (!hasShotNumber || !hasCoordinateId)
                    continue;

                DataRow? row = FindTargetRow(targetTable, shotColumn, coordinateColumn, shotId + 1, coordinateId);
                if (row == null)
                    row = FindTargetRow(targetTable, shotColumn, coordinateColumn, shotId, coordinateId);
                if (row == null)
                    continue;

                DataRowView? visible = FindVisibleRow(targetView, row);
                if (visible == null)
                {
                    FilterText = string.Empty;
                    visible = FindVisibleRow(targetView, row);
                }

                SelectedRow = visible;
                return;
            }
        }

        SelectedRow = null;
    }

    private void FilterRows()
    {
        if (CsvData == null || CsvData.Table == null)
            return;

        DataTable table = CsvData.Table;
        if (string.IsNullOrWhiteSpace(FilterText))
        {
            CsvData.RowFilter = string.Empty;
        }
        else
        {
            string value = FilterText.Replace("'", "''");
            List<string> filters = new List<string>();
            foreach (DataColumn column in table.Columns)
            {
                string name = column.ColumnName.Replace("\\", "\\\\").Replace("]", "\\]");
                filters.Add($"[{name}] LIKE '%{value}%'");
            }

            CsvData.RowFilter = string.Join(" OR ", filters);
        }

        OnPropertyChanged(nameof(CsvData));
    }

    private static DataRow? FindTargetRow(DataTable table, DataColumn shot, DataColumn coordinate,
        int shotNumber, int coordinateId)
    {
        foreach (DataRow row in table.Rows)
        {
            bool hasShotNumber = int.TryParse(CsvDataService.Text(row[shot]), out int currentShot);
            bool hasCoordinateId = int.TryParse(CsvDataService.Text(row[coordinate]), out int currentCoordinate);
            if (hasShotNumber && currentShot == shotNumber && hasCoordinateId && currentCoordinate == coordinateId)
                return row;
        }

        return null;
    }

    private static DataRow? FindInspectionRow(DataTable table, DataColumn inspectionColumn,
        DataColumn? specificColumn, TargetChoice choice)
    {
        foreach (DataRow row in table.Rows)
        {
            string rowTargetName = CsvDataService.Text(row[inspectionColumn]);
            if (!CsvDataService.SameText(rowTargetName, choice.InspectionTarget))
                continue;

            if (specificColumn == null || string.IsNullOrWhiteSpace(choice.SpecificNo))
                return row;

            string rowSpecificNumber = CsvDataService.Text(row[specificColumn]);
            if (CsvDataService.SameText(rowSpecificNumber, choice.SpecificNo))
                return row;
        }

        return null;
    }

    private static DataRowView? FindVisibleRow(DataView view, DataRow row)
    {
        foreach (DataRowView visibleRow in view)
        {
            if (ReferenceEquals(visibleRow.Row, row))
                return visibleRow;
        }

        return null;
    }
}

public sealed class TargetsViewModel
{
    private readonly CsvDataService _csvService;
    private bool _updating;
    private string? _folder;
    private string _targetName = "Target 1";
    private string _resultName = "Result 1";
    private readonly ICommand _selectAllCommand;
    private readonly ICommand _deselectAllCommand;

    public TargetsViewModel(CsvDataService csvService)
    {
        _csvService = csvService;
        _selectAllCommand = new RelayCommand(SelectAll);
        _deselectAllCommand = new RelayCommand(DeselectAll);
    }

    public ObservableCollection<TargetChoice> TargetChoices { get; } = new ObservableCollection<TargetChoice>();
    public DataTable? SelectedTargetData { get; private set; }
    public string SelectedTargetName { get { return _targetName; } }
    public string SelectedResultName { get { return _resultName; } }
    public ICommand SelectAllCommand { get { return _selectAllCommand; } }
    public ICommand DeselectAllCommand { get { return _deselectAllCommand; } }
    public event Action<TargetChoice?, bool>? SelectionChanged;

    public void Load(string folder)
    {
        _folder = folder;
        SelectTarget(_targetName);
    }

    public void SelectTarget(string name)
    {
        if (name != "Target 1" && name != "Target 2")
            return;

        _targetName = name;
        _resultName = name == "Target 1" ? "Result 1" : "Result 2";
        TargetChoices.Clear();
        SelectedTargetData = null;
        if (string.IsNullOrWhiteSpace(_folder))
            return;

        string? path = _csvService.FindDataFile(_folder, name);
        if (path == null)
        {
            MessageBox.Show($"{name}.csv was not found in the selected folder:\n{_folder}",
                "Target file not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            DataTable data = _csvService.ReadTargetDefinition(path);
            DataColumn? inspection = CsvDataService.FindColumn(data, "InspectionTarget");
            DataColumn? specific = CsvDataService.FindColumn(data, "Specific No");
            if (inspection == null || specific == null)
                throw new InvalidDataException("Target data is missing InspectionTarget or Specific No.");

            SelectedTargetData = data;
            _updating = true;
            foreach (DataRow row in data.Rows)
            {
                string targetName = CsvDataService.Text(row[inspection]);
                string specificNo = CsvDataService.Text(row[specific]);
                if (string.IsNullOrWhiteSpace(targetName) || ChoiceExists(targetName))
                    continue;

                TargetChoices.Add(new TargetChoice(targetName, specificNo));
            }

            _updating = false;
            SelectionChanged?.Invoke(null, false);
        }
        catch (Exception exception)
        {
            _updating = false;
            MessageBox.Show($"Could not load {name} target data.\n\n{exception.Message}",
                "Target load failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void TargetChoiceChanged(TargetChoice choice)
    {
        if (!_updating)
            SelectionChanged?.Invoke(choice, choice.IsChecked);
    }

    private void SetAll(bool selected)
    {
        _updating = true;
        foreach (TargetChoice choice in TargetChoices)
            choice.IsChecked = selected;
        _updating = false;

        TargetChoice? firstChoice = null;
        if (selected && TargetChoices.Count > 0)
            firstChoice = TargetChoices[0];
        SelectionChanged?.Invoke(firstChoice, selected);
    }

    private void SelectAll() { SetAll(true); }
    private void DeselectAll() { SetAll(false); }

    private bool ChoiceExists(string name)
    {
        foreach (TargetChoice choice in TargetChoices)
        {
            if (string.Equals(choice.InspectionTarget, name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
