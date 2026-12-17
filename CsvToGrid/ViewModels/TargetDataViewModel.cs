using System.Data;
// Temporarily disabled with coordinate editing: using System.Globalization;
using System.IO;
using System.Windows;
using CsvToGrid.Models;
using CsvToGrid.Services;

namespace CsvToGrid.ViewModels;

public sealed class TargetDataViewModel : ViewModelBase
{
    private readonly CsvDataService _csvService;
    // Temporarily disabled with image viewer CSV lookup:
    // private readonly ImageService _imageService;
    private DataView? _csvData;
    private DataRowView? _selectedRow;
    private string _filterText = string.Empty;

    public TargetDataViewModel(CsvDataService csvService)
    {
        _csvService = csvService;
        // Temporarily disabled with image viewer CSV lookup:
        // _imageService = imageService;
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
    // Temporarily disabled with updated CSV saving:
    // public string? SourceCsvPath { get; private set; }
    public void Load(string folder)
    {
        string path = Path.Combine(folder, "TargetData.csv");
        // Temporarily disabled with updated CSV saving: SourceCsvPath = path;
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
            {
                selected.Add(choice);
            }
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
                {
                    continue;
                }

                string suffix = shot.ColumnName.Substring("Shotid".Length);
                DataColumn? coordinate = CsvDataService.FindColumn(inspectionData, $"CoordId{suffix}");
                if (coordinate == null)
                    continue;

                string shotText = CsvDataService.Text(target[shot]);
                string coordinateText = CsvDataService.Text(target[coordinate]);
                int shotId;
                bool hasShotNumber = int.TryParse(shotText, out shotId);
                int coordinateId;
                bool hasCoordinateId = int.TryParse(coordinateText, out coordinateId);
                if (!hasShotNumber || !hasCoordinateId)
                    continue;

                // Try the next shot number first because the two CSV files can number shots differently.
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

    // Temporarily disabled: viewer CSV lookup, coordinate editing, undo, and updated CSV saving.
    // public bool ImageMatches(string imageName, DataRow row)
    // {
        // return _imageService.MatchesShotNumber(imageName, row);
    // }
    //
    // public bool TryUpdateCoordinates(DataRow row, double x, double y,
        // out CoordinateEditSnapshot? snapshot, out string error)
    // {
        // DataColumn? xColumn = CsvDataService.FindColumn(row.Table, "X Camera");
        // DataColumn? yColumn = CsvDataService.FindColumn(row.Table, "Y Camera");
        // if (xColumn == null || yColumn == null)
        // {
            // snapshot = null;
            // error = "The CSV must contain X Camera and Y Camera columns.";
            // return false;
        // }
    //
        // snapshot = new CoordinateEditSnapshot(row, row[xColumn], row[yColumn]);
        // row[xColumn] = x.ToString("0.##", CultureInfo.InvariantCulture);
        // row[yColumn] = y.ToString("0.##", CultureInfo.InvariantCulture);
        // error = string.Empty;
        // return true;
    // }
    //
    // public void RestoreCoordinates(CoordinateEditSnapshot snapshot)
    // {
        // DataColumn? x = CsvDataService.FindColumn(snapshot.Row.Table, "X Camera");
        // DataColumn? y = CsvDataService.FindColumn(snapshot.Row.Table, "Y Camera");
        // if (x != null)
        // {
            // snapshot.Row[x] = snapshot.PreviousX;
        // }
    //
        // if (y != null)
        // {
            // snapshot.Row[y] = snapshot.PreviousY;
        // }
    // }
    //
    // public string SaveUpdatedCsv(string outputPath)
    // {
        // if (CsvData == null || CsvData.Table == null)
        // {
            // throw new InvalidOperationException("Load TargetData.csv before saving.");
        // }
    //
        // _csvService.SaveTargetData(CsvData.Table, outputPath);
        // return outputPath;
    // }
    //
    private void FilterRows()
    {
        if (CsvData == null || CsvData.Table == null)
        {
            return;
        }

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

    private static DataRow? FindTargetRow(DataTable table, DataColumn shot, DataColumn coordinate, int shotNumber, int coordinateId)
    {
        foreach (DataRow row in table.Rows)
        {
            string rowShot = CsvDataService.Text(row[shot]);
            string rowCoordinate = CsvDataService.Text(row[coordinate]);
            int currentShot;
            bool hasShotNumber = int.TryParse(rowShot, out currentShot);
            int currentCoordinate;
            bool hasCoordinateId = int.TryParse(rowCoordinate, out currentCoordinate);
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

            if (specificColumn == null)
                return row;

            if (string.IsNullOrWhiteSpace(choice.SpecificNo))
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
