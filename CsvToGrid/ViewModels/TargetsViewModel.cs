using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Input;
using CsvToGrid.Commands;
using CsvToGrid.Models;
using CsvToGrid.Services;

namespace CsvToGrid.ViewModels;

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

    public ObservableCollection<TargetChoice> TargetChoices { get; } = new();
    public DataTable? SelectedTargetData { get; private set; }
    public string SelectedTargetName
    {
        get { return _targetName; }
    }
    public string SelectedResultName
    {
        get { return _resultName; }
    }
    public ICommand SelectAllCommand
    {
        get { return _selectAllCommand; }
    }
    public ICommand DeselectAllCommand
    {
        get { return _deselectAllCommand; }
    }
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
        if (name == "Target 1")
            _resultName = "Result 1";
        else
            _resultName = "Result 2";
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
        catch (Exception ex)
        {
            _updating = false;
            MessageBox.Show($"Could not load {name} target data.\n\n{ex.Message}",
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
        {
            choice.IsChecked = selected;
        }

        _updating = false;

        TargetChoice? firstChoice = null;
        if (selected && TargetChoices.Count > 0)
            firstChoice = TargetChoices[0];

        SelectionChanged?.Invoke(firstChoice, selected);
    }

    private void SelectAll()
    {
        SetAll(true);
    }

    private void DeselectAll()
    {
        SetAll(false);
    }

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
