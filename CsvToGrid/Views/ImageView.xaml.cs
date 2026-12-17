using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CsvToGrid.Models;
using CsvToGrid.ViewModels;

namespace CsvToGrid.Views;

public partial class ImageView : UserControl
{
    public ImageView()
    {
        InitializeComponent();
    }

    private void OpenImageViewer(object sender, MouseButtonEventArgs e)
    {
        MainViewModel? viewModel = DataContext as MainViewModel;
        if (viewModel == null)
            return;

        DataRowView? selectedRow = viewModel.TargetData.SelectedRow;
        if (selectedRow == null)
            return;

        ShotImage? image = null;
        FrameworkElement? imageControl = sender as FrameworkElement;
        if (imageControl != null)
            image = imageControl.DataContext as ShotImage;

        if (image == null && viewModel.Images.SelectedShotImages.Count > 0)
            image = viewModel.Images.SelectedShotImages[0];

        if (image == null)
            return;

        ImageViewerWindow viewer = new ImageViewerWindow(image.Bitmap, image.Path,
            viewModel.TargetData, selectedRow.Row);
        viewer.Owner = Window.GetWindow(this);
        viewer.Show();
    }
}
