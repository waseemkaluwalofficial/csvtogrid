using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CsvToGrid;
using CsvToGrid.Models;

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

    private void TargetDataGrid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        DataGrid? grid = sender as DataGrid;
        MainViewModel? viewModel = DataContext as MainViewModel;
        DataView? data = viewModel?.TargetData.CsvData;
        if (grid == null || data == null)
        {
            e.Handled = true;
            return;
        }

        ListSortDirection? currentDirection = e.Column.SortDirection;
        foreach (DataGridColumn column in grid.Columns)
        {
            if (!ReferenceEquals(column, e.Column))
                column.SortDirection = null;
        }

        if (currentDirection == null)
        {
            SetSort(data, e.Column, ListSortDirection.Ascending);
            e.Column.SortDirection = ListSortDirection.Ascending;
        }
        else if (currentDirection == ListSortDirection.Ascending)
        {
            SetSort(data, e.Column, ListSortDirection.Descending);
            e.Column.SortDirection = ListSortDirection.Descending;
        }
        else
        {
            data.Sort = string.Empty;
            e.Column.SortDirection = null;
        }

        e.Handled = true;
    }

    private static void SetSort(DataView data, DataGridColumn column, ListSortDirection direction)
    {
        string columnName = column.SortMemberPath.Replace("]", "\\]");
        string sortDirection = direction == ListSortDirection.Ascending ? "ASC" : "DESC";
        data.Sort = $"[{columnName}] {sortDirection}";
    }

    private void OpenImageViewer(object sender, MouseButtonEventArgs e)
    {
        MainViewModel? viewModel = DataContext as MainViewModel;
        if (viewModel == null)
            return;

        DataRowView? selectedRow = viewModel.TargetData.SelectedRow;
        DataTable? csvData = viewModel.TargetData.CsvData?.Table;
        if (selectedRow == null || csvData == null)
            return;

        int targetRowIndex = csvData.Rows.IndexOf(selectedRow.Row);
        if (targetRowIndex < 0)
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
            csvData, targetRowIndex, selectedRow.Row, viewModel.TargetData.SourceCsvPath);
        viewer.Owner = this;
        viewer.Show();
    }
}
