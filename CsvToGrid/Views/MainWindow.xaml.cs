using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CsvToGrid;

namespace CsvToGrid.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    private void TargetDataGrid_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        MainViewModel? viewModel = DataContext as MainViewModel;
        DependencyObject? element = e.OriginalSource as DependencyObject;
        if (viewModel == null)
            return;

        while (element != null)
        {
            if (element is DataGridRow clickedRow && clickedRow.Item is DataRowView row)
            {
                viewModel.LoadImagesForRow(row.Row);
                return;
            }

            element = VisualTreeHelper.GetParent(element);
        }
    }

    private void OpenImageViewer(object sender, MouseButtonEventArgs e)
    {
        MainViewModel? viewModel = DataContext as MainViewModel;
        if (viewModel == null)
            return;

        DataRowView? selectedRow = viewModel.SelectedRow;
        DataTable? csvData = viewModel.CsvData?.Table;
        if (selectedRow == null || csvData == null)
            return;

        int targetRowIndex = csvData.Rows.IndexOf(selectedRow.Row);
        if (targetRowIndex < 0)
            return;

        MainViewModel.ShotImage? image = null;
        FrameworkElement? imageControl = sender as FrameworkElement;
        if (imageControl != null)
            image = imageControl.DataContext as MainViewModel.ShotImage;

        if (image == null && viewModel.SelectedShotImages.Count > 0)
            image = viewModel.SelectedShotImages[0];

        if (image == null)
            return;

        ImageViewerWindow viewer = new ImageViewerWindow(image.Bitmap, image.Path,
            csvData, targetRowIndex, selectedRow.Row, viewModel.SourceCsvPath);
        viewer.Owner = this;
        viewer.Show();
    }
}
