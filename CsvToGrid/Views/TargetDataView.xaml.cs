using System.ComponentModel;
using System.Data;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows;
using CsvToGrid.ViewModels;

namespace CsvToGrid.Views;

public partial class TargetDataView : UserControl
{
    public TargetDataView()
    {
        InitializeComponent();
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
}
