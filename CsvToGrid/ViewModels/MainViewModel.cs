using System.Collections.ObjectModel;
using System.ComponentModel;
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

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly CsvDataService _csvService = new CsvDataService();
    private readonly ImageService _imageService = new ImageService();
    private string? _folder;
    private DataView? _csvData;
    private DataRowView? _selectedRow;
    private string _filterText = string.Empty;
    private BitmapImage? _selectedImage;

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel()
    {
        LoadTargetDataCommand = new RelayCommand(LoadFolder);
    }

    public ICommand LoadTargetDataCommand { get; }
    public ObservableCollection<ShotImage> SelectedShotImages { get; } = new ObservableCollection<ShotImage>();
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
                    SelectedShotImages.Add(new ShotImage(path, image));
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
            SelectedImage = SelectedShotImages[0].Bitmap;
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

    private bool SetProperty<T>(ref T field, T value, string propertyName)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
