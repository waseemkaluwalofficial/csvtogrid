using System.Globalization;
using System.Windows.Input;
using CsvToGrid.Commands;
using CsvToGrid.Models;

namespace CsvToGrid.ViewModels;

public sealed class ImageViewerViewModel : ViewModelBase
{
    private const double MinimumZoom = 1;
    private const double MaximumZoom = 8;
    private const double ZoomStep = 1.25;
    private const double ZoomChangeTolerance = 0.0001;

    private AnnotationTool _activeTool = AnnotationTool.Pan;
    private double _zoom = 1;
    private double? _coordinatePreviewX;
    private double? _coordinatePreviewY;

    public ImageViewerViewModel(string imagePath)
    {
        SourcePath = imagePath;
        SelectPointToolCommand = new RelayCommand(SelectPointTool);
        SelectPanToolCommand = new RelayCommand(SelectPanTool);
        ZoomInCommand = new RelayCommand(ZoomIn);
        ZoomOutCommand = new RelayCommand(ZoomOut);
    }

    public string SourcePath { get; }
    public string PointSummary
    {
        get
        {
            if (!_coordinatePreviewX.HasValue || !_coordinatePreviewY.HasValue)
                return string.Empty;

            string x = _coordinatePreviewX.Value.ToString("0.##", CultureInfo.InvariantCulture);
            string y = _coordinatePreviewY.Value.ToString("0.##", CultureInfo.InvariantCulture);
            return $"X={x}, Y={y}";
        }
    }
    public ICommand SelectPointToolCommand { get; }
    public ICommand SelectPanToolCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public AnnotationTool ActiveTool
    {
        get
        {
            return _activeTool;
        }
        private set
        {
            if (_activeTool == value)
                return;

            _activeTool = value;
            OnPropertyChanged(nameof(ActiveTool));
            OnPropertyChanged(nameof(ToolStatus));
        }
    }

    public string ToolStatus
    {
        get
        {
            return ActiveTool.ToString();
        }
    }

    public double Zoom
    {
        get
        {
            return _zoom;
        }
        set
        {
            double clamped = Math.Clamp(value, MinimumZoom, MaximumZoom);
            if (Math.Abs(_zoom - clamped) < ZoomChangeTolerance)
                return;

            _zoom = clamped;
            OnPropertyChanged(nameof(Zoom));
            OnPropertyChanged(nameof(ZoomLabel));
        }
    }

    public string ZoomLabel
    {
        get
        {
            return $"{Zoom:P0}";
        }
    }

    private void ToggleTool(AnnotationTool tool)
    {
        if (ActiveTool == tool)
            ActiveTool = AnnotationTool.None;
        else
            ActiveTool = tool;
    }

    private void SelectPointTool()
    {
        ToggleTool(AnnotationTool.Point);
    }

    private void SelectPanTool()
    {
        ToggleTool(AnnotationTool.Pan);
    }

    public void ActivatePanTool()
    {
        ActiveTool = AnnotationTool.Pan;
    }

    private void ZoomIn()
    {
        Zoom = Math.Min(MaximumZoom, Zoom * ZoomStep);
    }

    private void ZoomOut()
    {
        Zoom = Math.Max(MinimumZoom, Zoom / ZoomStep);
    }

    public void SetCoordinatePreview(double x, double y)
    {
        _coordinatePreviewX = x;
        _coordinatePreviewY = y;
        OnPropertyChanged(nameof(PointSummary));
    }

    public void ClearCoordinatePreview()
    {
        _coordinatePreviewX = null;
        _coordinatePreviewY = null;
        OnPropertyChanged(nameof(PointSummary));
    }
}
