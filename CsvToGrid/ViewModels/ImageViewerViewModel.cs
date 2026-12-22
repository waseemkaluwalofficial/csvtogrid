using System.Globalization;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CsvToGrid.Commands;

namespace CsvToGrid
{

// Shared by the application's view models to notify WPF when a bound value changes.
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, string propertyName)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public enum AnnotationTool
{
    None,
    Point,
    Pan
}

public sealed class ImageViewerViewModel : ViewModelBase
{
    private const double MinimumZoom = 1;
    private const double MaximumZoom = 8;
    private const double ZoomStep = 1.25;
    private const double ZoomChangeTolerance = 0.0001;
    private const double HorizontalFieldOfViewMm = 42.5;
    private const double VerticalFieldOfViewMm = 34.0;

    private AnnotationTool _activeTool = AnnotationTool.Pan;
    private double _zoom = 1;
    private double? _coordinatePreviewX;
    private double? _coordinatePreviewY;

    public ImageViewerViewModel()
    {
        SelectPointToolCommand = new RelayCommand(SelectPointTool);
        SelectPanToolCommand = new RelayCommand(SelectPanTool);
        ZoomInCommand = new RelayCommand(ZoomIn);
        ZoomOutCommand = new RelayCommand(ZoomOut);
    }

    public string PointSummary
    {
        get
        {
            if (!_coordinatePreviewX.HasValue || !_coordinatePreviewY.HasValue)
                return string.Empty;

            string x = _coordinatePreviewX.Value.ToString("0.##", CultureInfo.InvariantCulture);
            string y = _coordinatePreviewY.Value.ToString("0.##", CultureInfo.InvariantCulture);
            return $"Xpixel: {x}    YPixel: {y}";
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

    private void ZoomIn()
    {
        Zoom = Math.Min(MaximumZoom, Zoom * ZoomStep);
    }

    private void ZoomOut()
    {
        Zoom = Math.Max(MinimumZoom, Zoom / ZoomStep);
    }

    public static DataColumn? FindColumn(DataTable table, string columnName)
    {
        foreach (DataColumn column in table.Columns)
        {
            if (string.Equals(column.ColumnName.Trim(), columnName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                return column;
        }

        return null;
    }

    public static string Text(object? value)
    {
        string? text = Convert.ToString(value, CultureInfo.InvariantCulture);
        if (text == null)
            return string.Empty;

        return text.Trim();
    }

    public bool TryUpdateCoordinates(DataRow row, double xPixel, double yPixel,
        double imageWidthPixels, double imageHeightPixels,
        out CoordinateEditSnapshot? snapshot, out string error)
    {
        DataColumn? xPixelColumn = FindColumn(row.Table, "Xpixel");
        DataColumn? yPixelColumn = FindColumn(row.Table, "YPixel");
        DataColumn? xMillimeterColumn = FindMillimeterColumn(row.Table, "X");
        DataColumn? yMillimeterColumn = FindMillimeterColumn(row.Table, "Y");
        if (xPixelColumn == null || yPixelColumn == null ||
            xMillimeterColumn == null || yMillimeterColumn == null)
        {
            snapshot = null;
            error = "TargetData.csv must contain Xpixel, YPixel, Xmm, and Ymm columns.";
            return false;
        }

        if (imageWidthPixels <= 0 || imageHeightPixels <= 0)
        {
            snapshot = null;
            error = "The image dimensions are invalid.";
            return false;
        }

        snapshot = new CoordinateEditSnapshot(row, row[xPixelColumn], row[yPixelColumn],
            row[xMillimeterColumn], row[yMillimeterColumn]);
        row[xPixelColumn] = xPixel.ToString("0.##", CultureInfo.InvariantCulture);
        row[yPixelColumn] = yPixel.ToString("0.##", CultureInfo.InvariantCulture);
        double xMillimeters = PixelToMillimeters(xPixel, imageWidthPixels, HorizontalFieldOfViewMm);
        double yMillimeters = PixelToMillimeters(yPixel, imageHeightPixels, VerticalFieldOfViewMm);
        row[xMillimeterColumn] = xMillimeters.ToString("0.#########", CultureInfo.InvariantCulture);
        row[yMillimeterColumn] = yMillimeters.ToString("0.#########", CultureInfo.InvariantCulture);

        error = string.Empty;
        return true;
    }

    public void RestoreCoordinates(CoordinateEditSnapshot snapshot)
    {
        DataColumn? xPixelColumn = FindColumn(snapshot.Row.Table, "Xpixel");
        DataColumn? yPixelColumn = FindColumn(snapshot.Row.Table, "YPixel");
        DataColumn? xMillimeterColumn = FindMillimeterColumn(snapshot.Row.Table, "X");
        DataColumn? yMillimeterColumn = FindMillimeterColumn(snapshot.Row.Table, "Y");
        if (xPixelColumn != null)
            snapshot.Row[xPixelColumn] = snapshot.PreviousX;
        if (yPixelColumn != null)
            snapshot.Row[yPixelColumn] = snapshot.PreviousY;
        if (xMillimeterColumn != null)
            snapshot.Row[xMillimeterColumn] = snapshot.PreviousXmm;
        if (yMillimeterColumn != null)
            snapshot.Row[yMillimeterColumn] = snapshot.PreviousYmm;
    }

    private static DataColumn? FindMillimeterColumn(DataTable table, string axis)
    {
        return FindColumn(table, axis + "mm");
    }

    private static double PixelToMillimeters(double pixels, double imagePixels, double fieldOfViewMm)
    {
        return pixels / imagePixels * fieldOfViewMm;
    }

}

public sealed class CoordinateEditSnapshot
{
    public CoordinateEditSnapshot(DataRow row, object previousX, object previousY,
        object previousXmm, object previousYmm)
    {
        Row = row;
        PreviousX = previousX;
        PreviousY = previousY;
        PreviousXmm = previousXmm;
        PreviousYmm = previousYmm;
    }

    public DataRow Row { get; }
    public object PreviousX { get; }
    public object PreviousY { get; }
    public object PreviousXmm { get; }
    public object PreviousYmm { get; }
}

public sealed class ImageSaveService
{
    public void SaveAnnotatedImage(BitmapSource sourceImage, double x, double y,
        string coordId, string filePath)
    {
        int imageWidth = sourceImage.PixelWidth;
        int imageHeight = sourceImage.PixelHeight;
        if (imageWidth <= 0 || imageHeight <= 0)
            throw new InvalidOperationException("The image has no size.");

        DrawingVisual annotatedImage = new DrawingVisual();
        using (DrawingContext drawingContext = annotatedImage.RenderOpen())
        {
            double scaleX = sourceImage.Width / imageWidth;
            double scaleY = sourceImage.Height / imageHeight;
            drawingContext.PushTransform(new ScaleTransform(scaleX, scaleY));
            drawingContext.DrawImage(sourceImage, new Rect(0, 0, imageWidth, imageHeight));

            Pen crossPen = new Pen(Brushes.Red, 2);
            drawingContext.DrawLine(crossPen, new Point(x - 9, y), new Point(x + 9, y));
            drawingContext.DrawLine(crossPen, new Point(x, y - 9), new Point(x, y + 9));

            FormattedText label = new FormattedText(
                coordId, CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 18,
                Brushes.Yellow, 1.0);
            Point labelPosition = new Point(x + 20, y - 9);
            Geometry labelGeometry = label.BuildGeometry(labelPosition);
            drawingContext.DrawGeometry(null, new Pen(Brushes.Black, 2), labelGeometry);
            drawingContext.DrawGeometry(Brushes.Yellow, null, labelGeometry);
            drawingContext.Pop();
        }

        RenderTargetBitmap fullImage = new RenderTargetBitmap(
            imageWidth, imageHeight, sourceImage.DpiX,
            sourceImage.DpiY, PixelFormats.Pbgra32);
        fullImage.Render(annotatedImage);
        SavePng(fullImage, filePath);
    }

    private static void SavePng(BitmapSource bitmap, string filePath)
    {
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using (FileStream stream = File.Create(filePath))
        {
            encoder.Save(stream);
        }
    }
}
}
