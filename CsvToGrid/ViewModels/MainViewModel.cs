using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using CsvToGrid.Commands;
using CsvToGrid.Services;

namespace CsvToGrid;

public sealed class MainViewModel : ViewModelBase
{
    private const string UpdatedCsvFolder = @"C:\Users\Waseem\Desktop\csvgrid\csvtogrid\Updated CSV";
    private readonly CsvDataService _csvService = new CsvDataService();
    private readonly ImageService _imageService = new ImageService();
    private string? _folder;
    private DataView? _csvData;
    private DataRowView? _selectedRow;
    private string _filterText = string.Empty;
    private BitmapImage? _selectedImage;

    public MainViewModel()
    {
        LoadTargetDataCommand = new RelayCommand(LoadFolder);
        SaveUpdatedCsvCommand = new RelayCommand(SaveUpdatedCsv);
    }

    public ICommand LoadTargetDataCommand { get; }
    public ICommand SaveUpdatedCsvCommand { get; }
    public ObservableCollection<BitmapImage> SelectedShotImages { get; } = new ObservableCollection<BitmapImage>();
    public bool HasSingleShotImage { get { return SelectedShotImages.Count == 1; } }
    public bool HasMultipleShotImages { get { return SelectedShotImages.Count > 1; } }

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

    public BitmapImage? SelectedImage
    {
        get { return _selectedImage; }
        private set { SetProperty(ref _selectedImage, value, nameof(SelectedImage)); }
    }

    public void LoadImagesForRow(DataRow? row)
    {
        SelectedShotImages.Clear();
        if (row != null && !string.IsNullOrWhiteSpace(_folder))
        {
            List<string> imagePaths = _imageService.FindRowImages(_folder, row);
            foreach (string path in imagePaths)
            {
                BitmapImage? image = _imageService.TryLoadImage(path, out string errorMessage);
                if (image != null)
                {
                    SelectedShotImages.Add(image);
                }
                else
                {
                    string imageName = Path.GetFileName(path);
                    MessageBox.Show($"Could not open {imageName}.\n{errorMessage}",
                        "Image load failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        if (SelectedShotImages.Count == 1)
            SelectedImage = SelectedShotImages[0];
        else
            SelectedImage = null;

        OnPropertyChanged(nameof(HasSingleShotImage));
        OnPropertyChanged(nameof(HasMultipleShotImages));
    }

    private void LoadFolder()
    {
        OpenFolderDialog dialog = new OpenFolderDialog();
        dialog.Title = "Select a folder containing TargetData.csv";
        if (dialog.ShowDialog() != true)
            return;

        _folder = dialog.FolderName;
        string csvPath = Path.Combine(_folder, "TargetData.csv");
        SourceCsvPath = csvPath;
        SelectedRow = null;
        CsvData = null;
        LoadImagesForRow(null);

        if (!File.Exists(csvPath))
        {
            MessageBox.Show("TargetData.csv was not found in the selected folder.",
                "Target data file not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            DataTable table = _csvService.ReadTargetData(csvPath);
            CsvData = table.DefaultView;
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Could not load TargetData.csv.\n\n{exception.Message}",
                "Target data load failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveUpdatedCsv()
    {
        if (CsvData?.Table == null)
        {
            MessageBox.Show("Load TargetData.csv before saving.",
                "No target data", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string fileName = "TargetData_updated.csv";
        if (!string.IsNullOrWhiteSpace(SourceCsvPath))
            fileName = Path.GetFileNameWithoutExtension(SourceCsvPath) + "_updated.csv";

        if (!Directory.Exists(UpdatedCsvFolder))
        {
            MessageBox.Show($"The updated CSV folder was not found:\n{UpdatedCsvFolder}",
                "Output folder not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string outputPath = Path.Combine(UpdatedCsvFolder, fileName);

        try
        {
            _csvService.SaveTargetDataCopy(CsvData.Table, outputPath);
            MessageBox.Show($"Updated CSV saved to:\n{outputPath}",
                "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Could not save the updated CSV.\n\n{exception.Message}",
                "Save failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void FilterRows()
    {
        if (CsvData == null || CsvData.Table == null)
            return;

        if (string.IsNullOrWhiteSpace(FilterText))
        {
            CsvData.RowFilter = string.Empty;
        }
        else
        {
            string value = FilterText.Replace("'", "''");
            List<string> filters = new List<string>();
            foreach (DataColumn column in CsvData.Table.Columns)
            {
                string name = column.ColumnName.Replace("\\", "\\\\").Replace("]", "\\]");
                filters.Add($"[{name}] LIKE '%{value}%'");
            }

            CsvData.RowFilter = string.Join(" OR ", filters);
        }

        OnPropertyChanged(nameof(CsvData));
    }

}
