using System.Data;
using System.Windows.Input;
using Microsoft.Win32;
using CsvToGrid.Commands;
using CsvToGrid.Models;
using CsvToGrid.Services;

namespace CsvToGrid.ViewModels;

public sealed class MainViewModel
{
    private readonly CsvDataService _csvService = new CsvDataService();
    private readonly ImageService _imageService = new ImageService();
    private readonly ICommand _loadTargetDataCommand;
    private string? _folder;

    public MainViewModel()
    {
        TargetData = new TargetDataViewModel(_csvService);
        // Temporarily disabled with coordinate ID lookup in the image viewer:
        // TargetData = new TargetDataViewModel(_csvService, _imageService);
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
    public ICommand LoadTargetDataCommand
    {
        get { return _loadTargetDataCommand; }
    }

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
