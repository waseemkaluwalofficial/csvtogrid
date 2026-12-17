using System.Data;
using System.IO;
using System.Windows;
using CsvToGrid.Models;
using CsvToGrid.Services;

namespace CsvToGrid.ViewModels;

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
        catch (Exception ex)
        {
            MessageBox.Show($"Could not load {Path.GetFileName(path)}.\n\n{ex.Message}",
                "Results load failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void ShowSelected(IEnumerable<TargetChoice> choices)
    {
        if (_source is null)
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

                bool matches = false;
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
