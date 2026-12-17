using System.ComponentModel;

namespace CsvToGrid.Models;

public sealed class TargetChoice : INotifyPropertyChanged
{
    private bool _isChecked;

    public string InspectionTarget { get; }
    public string SpecificNo { get; }

    public bool IsChecked
    {
        get
        {
            return _isChecked;
        }
        set
        {
            if (_isChecked == value)
                return;

            _isChecked = value;

            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(nameof(IsChecked)));
        }
    }

    public TargetChoice(string inspectionTarget, string specificNo)
    {
        InspectionTarget = inspectionTarget;
        SpecificNo = specificNo;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
