using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CsvToGrid.Models;
using CsvToGrid.Services;

namespace CsvToGrid.ViewModels;

public sealed class ImageViewModel : ViewModelBase
{
    private readonly ImageService _imageService;
    private BitmapImage? _selectedImage;

    public ImageViewModel(ImageService imageService)
    {
        _imageService = imageService;
    }

    public ObservableCollection<ShotImage> SelectedShotImages { get; } = new();
    public bool HasSingleShotImage
    {
        get { return SelectedShotImages.Count == 1; }
    }

    public bool HasMultipleShotImages
    {
        get { return SelectedShotImages.Count > 1; }
    }
    public BitmapImage? SelectedImage
    {
        get
        {
            return _selectedImage;
        }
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
