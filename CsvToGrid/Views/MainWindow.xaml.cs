using System.Windows;
using CsvToGrid.ViewModels;

namespace CsvToGrid.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
