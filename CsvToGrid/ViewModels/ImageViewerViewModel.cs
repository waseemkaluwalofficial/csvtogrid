using System.Globalization;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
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
    public const double ImageDpi = 96;
    private const int SavedColumnCount = 15;
    private const double MotorToleranceMm = 0.5;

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

    public bool ConvertMotorValuesToMillimeters(DataTable table, out string error)
    {
        DataColumn? motorXColumn = FindMotorColumn(table, "X");
        DataColumn? motorYColumn = FindMotorColumn(table, "Y");
        if (motorXColumn == null || motorYColumn == null)
        {
            error = "TargetData.csv must contain X Motor and Y Motor columns.";
            return false;
        }

        bool motorXAlreadyMillimeters = IsMillimeterColumn(motorXColumn);
        bool motorYAlreadyMillimeters = IsMillimeterColumn(motorYColumn);
        foreach (DataRow row in table.Rows)
        {
            string motorXText = Text(row[motorXColumn]);
            string motorYText = Text(row[motorYColumn]);
            bool hasMotorX = string.IsNullOrWhiteSpace(motorXText) ||
                double.TryParse(motorXText, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
            bool hasMotorY = string.IsNullOrWhiteSpace(motorYText) ||
                double.TryParse(motorYText, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

            if (!hasMotorX || !hasMotorY)
            {
                error = "Motor X/Y values must be numeric pixels or empty before conversion.";
                return false;
            }
        }

        foreach (DataRow row in table.Rows)
        {
            string motorXText = Text(row[motorXColumn]);
            string motorYText = Text(row[motorYColumn]);
            if (!motorXAlreadyMillimeters && !string.IsNullOrWhiteSpace(motorXText) &&
                double.TryParse(motorXText, NumberStyles.Float, CultureInfo.InvariantCulture, out double motorX))
                row[motorXColumn] = PixelToMillimeters(motorX).ToString("0.#########", CultureInfo.InvariantCulture);

            if (!motorYAlreadyMillimeters && !string.IsNullOrWhiteSpace(motorYText) &&
                double.TryParse(motorYText, NumberStyles.Float, CultureInfo.InvariantCulture, out double motorY))
                row[motorYColumn] = PixelToMillimeters(motorY).ToString("0.#########", CultureInfo.InvariantCulture);
        }

        if (!motorXAlreadyMillimeters)
            motorXColumn.ColumnName = "X Motor (mm)";
        if (!motorYAlreadyMillimeters)
            motorYColumn.ColumnName = "Y Motor (mm)";

        error = string.Empty;
        return true;
    }

    public bool TryUpdateCoordinates(DataRow row, double cameraX, double cameraY,
        out CoordinateEditSnapshot? snapshot, out string error)
    {
        DataColumn? cameraXColumn = FindColumn(row.Table, "X Camera");
        DataColumn? cameraYColumn = FindColumn(row.Table, "Y Camera");
        DataColumn? motorXColumn = FindMotorColumn(row.Table, "X");
        DataColumn? motorYColumn = FindMotorColumn(row.Table, "Y");
        if (cameraXColumn == null || cameraYColumn == null || motorXColumn == null || motorYColumn == null)
        {
            snapshot = null;
            error = "TargetData.csv must contain Camera X/Y and Motor X/Y columns.";
            return false;
        }

        bool hasMotorX = double.TryParse(Text(row[motorXColumn]), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double motorX);
        bool hasMotorY = double.TryParse(Text(row[motorYColumn]), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double motorY);
        if (!hasMotorX || !hasMotorY)
        {
            snapshot = null;
            error = "The selected row must contain numeric X Motor and Y Motor values in mm.";
            return false;
        }

        double expectedMotorX = PixelToMillimeters(cameraX);
        double expectedMotorY = PixelToMillimeters(cameraY);
        bool motorValuesAreZero = motorX == 0 && motorY == 0;
        if (!motorValuesAreZero &&
            (Math.Abs(expectedMotorX - motorX) > MotorToleranceMm ||
             Math.Abs(expectedMotorY - motorY) > MotorToleranceMm))
        {
            snapshot = null;
            error = $"Clicked position does not match the row's motor position within {MotorToleranceMm:0.0} mm. " +
                $"Expected X/Y: {expectedMotorX:0.###}, {expectedMotorY:0.###} mm. " +
                $"CSV X/Y: {motorX:0.###}, {motorY:0.###} mm.";
            return false;
        }

        snapshot = new CoordinateEditSnapshot(row, row[cameraXColumn], row[cameraYColumn],
            row[motorXColumn], row[motorYColumn]);
        row[cameraXColumn] = cameraX.ToString("0.##", CultureInfo.InvariantCulture);
        row[cameraYColumn] = cameraY.ToString("0.##", CultureInfo.InvariantCulture);
        if (motorValuesAreZero)
        {
            row[motorXColumn] = expectedMotorX.ToString("0.#########", CultureInfo.InvariantCulture);
            row[motorYColumn] = expectedMotorY.ToString("0.#########", CultureInfo.InvariantCulture);
        }

        error = string.Empty;
        return true;
    }

    public void RestoreCoordinates(CoordinateEditSnapshot snapshot)
    {
        DataColumn? cameraXColumn = FindColumn(snapshot.Row.Table, "X Camera");
        DataColumn? cameraYColumn = FindColumn(snapshot.Row.Table, "Y Camera");
        DataColumn? motorXColumn = FindMotorColumn(snapshot.Row.Table, "X");
        DataColumn? motorYColumn = FindMotorColumn(snapshot.Row.Table, "Y");
        if (cameraXColumn != null)
            snapshot.Row[cameraXColumn] = snapshot.PreviousX;
        if (cameraYColumn != null)
            snapshot.Row[cameraYColumn] = snapshot.PreviousY;
        if (motorXColumn != null)
            snapshot.Row[motorXColumn] = snapshot.PreviousMotorX;
        if (motorYColumn != null)
            snapshot.Row[motorYColumn] = snapshot.PreviousMotorY;
    }

    private static DataColumn? FindMotorColumn(DataTable table, string axis)
    {
        DataColumn? millimeterColumn = FindColumn(table, axis + " Motor (mm)");
        if (millimeterColumn != null)
            return millimeterColumn;

        return FindColumn(table, axis + " Motor");
    }

    private static bool IsMillimeterColumn(DataColumn column)
    {
        return string.Equals(column.ColumnName.Trim(), "X Motor (mm)", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(column.ColumnName.Trim(), "Y Motor (mm)", StringComparison.OrdinalIgnoreCase);
    }

    private static double PixelToMillimeters(double pixels)
    {
        return pixels * 25.4 / ImageDpi;
    }

    public void SaveCsvCopy(DataTable table, string filePath)
    {
        using StreamWriter writer = new StreamWriter(filePath, false, new UTF8Encoding(true));
        int columnCount = Math.Min(table.Columns.Count, SavedColumnCount);

        foreach (DataRow row in table.Rows)
        {
            List<string> values = new List<string>();
            for (int columnIndex = 0; columnIndex < columnCount; columnIndex++)
            {
                object? value = row[columnIndex];
                string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                values.Add(text);
            }

            WriteCsvRecord(writer, values);
        }
    }

    private static void WriteCsvRecord(TextWriter writer, List<string> fields)
    {
        List<string> escapedFields = new List<string>();
        foreach (string field in fields)
            escapedFields.Add(EscapeCsvField(field));

        writer.WriteLine(string.Join(",", escapedFields));
    }

    private static string EscapeCsvField(string value)
    {
        bool needsQuotes = value.Contains(',') || value.Contains('"') ||
            value.Contains('\r') || value.Contains('\n');
        if (!needsQuotes)
            return value;

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

}

public sealed class CoordinateEditSnapshot
{
    public CoordinateEditSnapshot(DataRow row, object previousX, object previousY,
        object previousMotorX, object previousMotorY)
    {
        Row = row;
        PreviousX = previousX;
        PreviousY = previousY;
        PreviousMotorX = previousMotorX;
        PreviousMotorY = previousMotorY;
    }

    public DataRow Row { get; }
    public object PreviousX { get; }
    public object PreviousY { get; }
    public object PreviousMotorX { get; }
    public object PreviousMotorY { get; }
}

public sealed class ImageSaveService
{
    public void SaveAnnotatedImage(BitmapSource sourceImage, Canvas markerCanvas, string filePath)
    {
        int imageWidth = sourceImage.PixelWidth;
        int imageHeight = sourceImage.PixelHeight;
        if (imageWidth <= 0 || imageHeight <= 0)
            throw new InvalidOperationException("The image has no size.");

        Transform originalTransform = markerCanvas.LayoutTransform;
        try
        {
            markerCanvas.LayoutTransform = Transform.Identity;
            markerCanvas.Measure(new Size(imageWidth, imageHeight));
            markerCanvas.Arrange(new Rect(0, 0, imageWidth, imageHeight));
            markerCanvas.UpdateLayout();

            RenderTargetBitmap markerImage = new RenderTargetBitmap(
                imageWidth, imageHeight, ImageViewerViewModel.ImageDpi,
                ImageViewerViewModel.ImageDpi, PixelFormats.Pbgra32);
            markerImage.Render(markerCanvas);

            DrawingVisual fullImageVisual = new DrawingVisual();
            using (DrawingContext drawingContext = fullImageVisual.RenderOpen())
            {
                drawingContext.DrawImage(sourceImage, new Rect(0, 0, imageWidth, imageHeight));
                drawingContext.DrawImage(markerImage, new Rect(0, 0, imageWidth, imageHeight));
            }

            RenderTargetBitmap fullImage = new RenderTargetBitmap(
                imageWidth, imageHeight, ImageViewerViewModel.ImageDpi,
                ImageViewerViewModel.ImageDpi, PixelFormats.Pbgra32);
            fullImage.Render(fullImageVisual);
            SavePng(fullImage, filePath);
        }
        finally
        {
            markerCanvas.LayoutTransform = originalTransform;
            markerCanvas.UpdateLayout();
        }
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
