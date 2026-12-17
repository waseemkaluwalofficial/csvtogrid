using System.Windows;
using System.Windows.Controls;
using CsvToGrid.Models;
using CsvToGrid.ViewModels;

namespace CsvToGrid.Views;

public partial class TargetsView : UserControl
{
    public TargetsView()
    {
        InitializeComponent();
    }

    private void TargetRadioButton_Checked(object sender, RoutedEventArgs e)
    {
        MainViewModel? viewModel = DataContext as MainViewModel;
        RadioButton? button = sender as RadioButton;
        if (viewModel == null || button == null)
            return;

        string targetName = string.Empty;
        if (button.Tag != null)
            targetName = button.Tag.ToString() ?? string.Empty;

        viewModel.SelectTarget(targetName);
    }

    private void GChecked(object sender, RoutedEventArgs e)
    {
        HandleTargetChoiceChanged(sender);
    }

    private void GUnchecked(object sender, RoutedEventArgs e)
    {
        HandleTargetChoiceChanged(sender);
    }

    private void HandleTargetChoiceChanged(object sender)
    {
        MainViewModel? viewModel = DataContext as MainViewModel;
        if (viewModel == null)
            return;

        CheckBox? checkBox = sender as CheckBox;
        if (checkBox == null)
            return;

        TargetChoice? choice = checkBox.DataContext as TargetChoice;
        if (choice == null)
            return;

        viewModel.Targets.TargetChoiceChanged(choice);
    }
}
