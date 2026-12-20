using System.IO;
using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using CsvToGrid;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace CsvToGrid.Views;

public partial class ImageViewerWindow : Window
{
    private const double MinimapPreviewWidth = 220;
    private const double MinimapPreviewHeight = 160;
    private const double ImageFitMargin = 24;
    private const double ZoomChangeTolerance = 0.0001;
    private readonly ImageViewerViewModel _viewModel;
    private readonly DataTable _workingCsvData;
    private readonly string? _sourceCsvPath;
    private readonly string? _motorConversionError;
    private DataRow? _targetRow;
    private readonly BitmapSource _sourceImage;
    private readonly ImageSaveService _imageSaveService = new ImageSaveService();
    private readonly Stack<Canvas> _undoStack = new Stack<Canvas>();
    private readonly Stack<CoordinateEditSnapshot> _coordinateEditUndoStack = new Stack<CoordinateEditSnapshot>();
    private TextBlock? _coordinatePreviewLabel;
    private bool _navigatingMinimap;
    private bool _isPanning;
    private Point _panStart;
    private double _panStartHorizontalOffset;
    private double _panStartVerticalOffset;
    private double _fitScale = 1;
    private double _appliedZoom = 1;
    private double CurrentScale
    {
        get { return _fitScale * _viewModel.Zoom; }
    }

    public ImageViewerWindow(BitmapSource imageSource, string imagePath, DataTable csvData,
        int targetRowIndex, string? sourceCsvPath)
    {
        InitializeComponent();
        _sourceImage = imageSource;
        _workingCsvData = csvData.Copy();
        _sourceCsvPath = sourceCsvPath;
        if (targetRowIndex >= 0 && targetRowIndex < _workingCsvData.Rows.Count)
            _targetRow = _workingCsvData.Rows[targetRowIndex];

        _viewModel = new ImageViewerViewModel(imagePath);
        bool motorValuesConverted = _viewModel.ConvertMotorValuesToMillimeters(
            _workingCsvData, out string conversionError);
        if (!motorValuesConverted)
            _motorConversionError = conversionError;
        DataContext = _viewModel;
        ViewerImage.Source = imageSource;
        MinimapImage.Source = imageSource;
        DrawingCanvas.Width = imageSource.PixelWidth;
        DrawingCanvas.Height = imageSource.PixelHeight;
        PointMarkerCanvas.Width = imageSource.PixelWidth;
        PointMarkerCanvas.Height = imageSource.PixelHeight;
        ViewerImage.Width = imageSource.PixelWidth;
        ViewerImage.Height = imageSource.PixelHeight;
        MinimapCanvas.Width = imageSource.PixelWidth;
        MinimapCanvas.Height = imageSource.PixelHeight;
        MinimapImage.Width = imageSource.PixelWidth;
        MinimapImage.Height = imageSource.PixelHeight;
        double minimapScale = Math.Min(
            MinimapPreviewWidth / imageSource.PixelWidth,
            MinimapPreviewHeight / imageSource.PixelHeight);
        MinimapCanvas.LayoutTransform = new ScaleTransform(minimapScale, minimapScale);
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdateDrawingCursor();
        Loaded += Window_Loaded;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        FitImageToWindow();
    }

    private void FitImageToWindow()
    {
        _fitScale = Math.Min(
            Math.Max(1, ImageScrollViewer.ViewportWidth - ImageFitMargin) / DrawingCanvas.Width,
            Math.Max(1, ImageScrollViewer.ViewportHeight - ImageFitMargin) / DrawingCanvas.Height);
        _viewModel.Zoom = 1;
        ApplyZoom();

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ResetScrollOffsets));
    }

    private void ResetScrollOffsets()
    {
        ImageScrollViewer.ScrollToHorizontalOffset(0);
        ImageScrollViewer.ScrollToVerticalOffset(0);
        UpdateMinimapViewport();
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ImageViewerViewModel.Zoom))
            ApplyZoom();
        else if (e.PropertyName == nameof(ImageViewerViewModel.ActiveTool))
        {
            UpdateDrawingCursor();
            if (_viewModel.ActiveTool != AnnotationTool.Point)
            {
                RemoveCoordinatePreviewLabel();
                _viewModel.ClearCoordinatePreview();
            }
        }
    }

    private void UpdateDrawingCursor()
    {
        if (_viewModel.ActiveTool == AnnotationTool.Pan)
            DrawingCanvas.Cursor = Cursors.Hand;
        else if (_viewModel.ActiveTool == AnnotationTool.None)
            DrawingCanvas.Cursor = Cursors.Arrow;
        else
            DrawingCanvas.Cursor = Cursors.Cross;
    }

    private void ApplyZoom()
    {
        double previousZoom = _appliedZoom;
        double oldImageOffsetX = GetCenteredImageOffsetX(previousZoom);
        double oldImageOffsetY = GetCenteredImageOffsetY(previousZoom);
        double focusX = (ImageScrollViewer.HorizontalOffset + ImageScrollViewer.ViewportWidth / 2 - oldImageOffsetX) / previousZoom;
        double focusY = (ImageScrollViewer.VerticalOffset + ImageScrollViewer.ViewportHeight / 2 - oldImageOffsetY) / previousZoom;
        _appliedZoom = CurrentScale;
        double newZoom = _appliedZoom;
        DrawingCanvas.LayoutTransform = new ScaleTransform(newZoom, newZoom);

        // Wait for WPF to lay out the resized canvas before restoring the scroll position.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,
            new Action(() => RestoreZoomFocus(focusX, focusY, newZoom)));
    }

    private void RestoreZoomFocus(double focusX, double focusY, double newZoom)
    {
        if (Math.Abs(CurrentScale - newZoom) > ZoomChangeTolerance)
            return;

        double newImageOffsetX = GetCenteredImageOffsetX(newZoom);
        double newImageOffsetY = GetCenteredImageOffsetY(newZoom);
        ImageScrollViewer.ScrollToHorizontalOffset(focusX * newZoom + newImageOffsetX - ImageScrollViewer.ViewportWidth / 2);
        ImageScrollViewer.ScrollToVerticalOffset(focusY * newZoom + newImageOffsetY - ImageScrollViewer.ViewportHeight / 2);
        UpdateMinimapViewport();
    }

    private double GetCenteredImageOffsetX(double zoom)
    {
        return Math.Max(0, (ImageScrollViewer.ViewportWidth - DrawingCanvas.Width * zoom) / 2);
    }

    private double GetCenteredImageOffsetY(double zoom)
    {
        return Math.Max(0, (ImageScrollViewer.ViewportHeight - DrawingCanvas.Height * zoom) / 2);
    }

    private void DrawingCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.ActiveTool == AnnotationTool.None)
            return;

        if (_viewModel.ActiveTool == AnnotationTool.Pan)
        {
            _isPanning = true;
            _panStart = e.GetPosition(ImageScrollViewer);
            _panStartHorizontalOffset = ImageScrollViewer.HorizontalOffset;
            _panStartVerticalOffset = ImageScrollViewer.VerticalOffset;
            DrawingCanvas.CaptureMouse();
            DrawingCanvas.Cursor = Cursors.SizeAll;
            e.Handled = true;
            return;
        }

        if (_viewModel.ActiveTool != AnnotationTool.Point)
            return;

        Point point = e.GetPosition(DrawingCanvas);
        _viewModel.SetCoordinatePreview(point.X, point.Y);
        RemoveCoordinatePreviewLabel();
        if (e.ClickCount != 2)
        {
            _coordinatePreviewLabel = CreateCoordinateLabel(point.X, point.Y);
            DrawingCanvas.Children.Add(_coordinatePreviewLabel);
            e.Handled = true;
            return;
        }

        if (_targetRow == null)
        {
            MessageBox.Show(this, "Select a matching row.", "No row", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
            return;
        }

        DataColumn? coordinateColumn = ImageViewerViewModel.FindColumn(_targetRow.Table, "Coordinate ID");
        if (coordinateColumn == null)
        {
            MessageBox.Show(this, "TargetData.csv must contain a Coordinate ID column.",
                "Coordinate ID not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
            return;
        }

        string coordinateId = ImageViewerViewModel.Text(_targetRow[coordinateColumn]);
        if (string.IsNullOrWhiteSpace(coordinateId))
        {
            MessageBox.Show(this, "The selected CSV row has no Coordinate ID.",
                "Coordinate ID missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
            return;
        }

        if (_motorConversionError != null)
        {
            MessageBox.Show(this, _motorConversionError, "Motor conversion failed",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
            return;
        }

        if (!_viewModel.CheckMotorPosition(_targetRow, point.X, point.Y, out string motorError))
        {
            MessageBox.Show(this, motorError, "Motor position check failed",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
            return;
        }

        CoordinateEditSnapshot? coordinateEdit;
        string coordinateError;
        bool coordinatesUpdated = TryUpdateCoordinates(
            _targetRow, point.X, point.Y, out coordinateEdit, out coordinateError);
        if (!coordinatesUpdated)
        {
            MessageBox.Show(this, coordinateError, "Point not saved", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
            return;
        }
        if (coordinateEdit == null)
            return;
        _coordinateEditUndoStack.Push(coordinateEdit);

        Canvas pointMarker = AddPointMarker(point.X, point.Y, coordinateId);
        _undoStack.Push(pointMarker);
        _coordinatePreviewLabel = CreateCoordinateLabel(point.X, point.Y);
        DrawingCanvas.Children.Add(_coordinatePreviewLabel);
        e.Handled = true;
    }

    private Canvas AddPointMarker(double x, double y, string coordinateId)
    {
        Canvas marker = new Canvas
        {
            Width = 150,
            Height = 24,
            IsHitTestVisible = false
        };

        Line horizontalLine = new Line
        {
            X1 = 0,
            Y1 = 9,
            X2 = 18,
            Y2 = 9,
            Stroke = Brushes.Red,
            StrokeThickness = 2
        };
        Line verticalLine = new Line
        {
            X1 = 9,
            Y1 = 0,
            X2 = 9,
            Y2 = 18,
            Stroke = Brushes.Red,
            StrokeThickness = 2
        };
        TextBlock label = new TextBlock
        {
            Text = $"ID {coordinateId}",
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromArgb(210, 0, 0, 0)),
            Padding = new Thickness(3),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(label, 24);
        Canvas.SetTop(label, 0);
        marker.Children.Add(label);

        marker.Children.Add(horizontalLine);
        marker.Children.Add(verticalLine);
        Canvas.SetLeft(marker, x - 9);
        Canvas.SetTop(marker, y - 9);
        PointMarkerCanvas.Children.Add(marker);
        return marker;
    }

    private bool TryUpdateCoordinates(DataRow row, double x, double y,
        out CoordinateEditSnapshot? snapshot, out string error)
    {
        DataColumn? xColumn = ImageViewerViewModel.FindColumn(row.Table, "X Camera");
        DataColumn? yColumn = ImageViewerViewModel.FindColumn(row.Table, "Y Camera");
        if (xColumn == null || yColumn == null)
        {
            snapshot = null;
            error = "The CSV must contain X Camera and Y Camera columns.";
            return false;
        }

        snapshot = new CoordinateEditSnapshot(row, row[xColumn], row[yColumn]);
        row[xColumn] = x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        row[yColumn] = y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        error = string.Empty;
        return true;
    }

    private static void RestoreCoordinates(CoordinateEditSnapshot snapshot)
    {
        DataColumn? xColumn = ImageViewerViewModel.FindColumn(snapshot.Row.Table, "X Camera");
        DataColumn? yColumn = ImageViewerViewModel.FindColumn(snapshot.Row.Table, "Y Camera");
        if (xColumn != null)
            snapshot.Row[xColumn] = snapshot.PreviousX;

        if (yColumn != null)
            snapshot.Row[yColumn] = snapshot.PreviousY;
    }

    private void DrawingCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_isPanning && DrawingCanvas.IsMouseCaptured)
        {
            Point panCurrent = e.GetPosition(ImageScrollViewer);
            ImageScrollViewer.ScrollToHorizontalOffset(_panStartHorizontalOffset - (panCurrent.X - _panStart.X));
            ImageScrollViewer.ScrollToVerticalOffset(_panStartVerticalOffset - (panCurrent.Y - _panStart.Y));
        }
    }

    private void DrawingCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            DrawingCanvas.ReleaseMouseCapture();
            UpdateDrawingCursor();
            e.Handled = true;
        }
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_undoStack.Count == 0)
            return;

        Canvas pointMarker = _undoStack.Pop();
        PointMarkerCanvas.Children.Remove(pointMarker);
        RemoveCoordinatePreviewLabel();
        _viewModel.ClearCoordinatePreview();

        RestoreCoordinates(_coordinateEditUndoStack.Pop());
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string csvBaseName = "data";
        if (!string.IsNullOrWhiteSpace(_sourceCsvPath))
            csvBaseName = IOPath.GetFileNameWithoutExtension(_sourceCsvPath);

        SaveFileDialog dialog = new SaveFileDialog();
        dialog.Title = "Save updated CSV";
        dialog.FileName = $"{csvBaseName}_updated.csv";
        dialog.DefaultExt = ".csv";
        dialog.AddExtension = true;
        dialog.Filter = "CSV files (*.csv)|*.csv";
        dialog.OverwritePrompt = true;
        if (dialog.ShowDialog(this) != true)
            return;

        if (!string.IsNullOrWhiteSpace(_sourceCsvPath))
        {
            string sourcePath = IOPath.GetFullPath(_sourceCsvPath);
            string outputPath = IOPath.GetFullPath(dialog.FileName);
            bool isSameFile = string.Equals(sourcePath, outputPath, StringComparison.OrdinalIgnoreCase);
            if (isSameFile)
            {
                MessageBox.Show(this, "Choose another CSV name.", "Input file", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        string csvOutputPath = dialog.FileName;
        string? csvOutputFolder = IOPath.GetDirectoryName(csvOutputPath);
        if (csvOutputFolder == null)
        {
            MessageBox.Show(this, "Choose a valid folder for the updated CSV.", "Invalid folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string imageBaseName = IOPath.GetFileNameWithoutExtension(_viewModel.SourcePath);
        string imageOutputPath = GetAvailableImagePath(csvOutputFolder, imageBaseName);
        TextBlock? coordinatePreview = _coordinatePreviewLabel;
        try
        {
            RemoveCoordinatePreviewLabel();
            SaveOriginalSizeImage(imageOutputPath);
            _viewModel.SaveCsvCopy(_workingCsvData, csvOutputPath);
            string savedCsvPath = csvOutputPath;
            string message = $"Saved.\nCSV: {savedCsvPath}\nImage: {imageOutputPath}";
            MessageBox.Show(this, message, "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, $"Save failed: {exception.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (coordinatePreview != null && _viewModel.ActiveTool == AnnotationTool.Point)
            {
                _coordinatePreviewLabel = coordinatePreview;
                DrawingCanvas.Children.Add(coordinatePreview);
            }
        }
    }

    private void SaveOriginalSizeImage(string imagePath)
    {
        DrawingCanvas.Children.Remove(PointMarkerCanvas);

        try
        {
            _imageSaveService.SaveAnnotatedImage(_sourceImage, PointMarkerCanvas, imagePath);
        }
        finally
        {
            DrawingCanvas.Children.Add(PointMarkerCanvas);
        }
    }

    private static string GetAvailableImagePath(string folder, string baseName)
    {
        string path = IOPath.Combine(folder, $"{baseName}_edited.png");
        int suffix = 2;
        while (File.Exists(path))
        {
            path = IOPath.Combine(folder, $"{baseName}_edited_{suffix}.png");
            suffix++;
        }

        return path;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        while (_coordinateEditUndoStack.Count > 0)
            RestoreCoordinates(_coordinateEditUndoStack.Pop());

        RemoveCoordinatePreviewLabel();
        _undoStack.Clear();
        PointMarkerCanvas.Children.Clear();
        _isPanning = false;
        _viewModel.ClearCoordinatePreview();
        DrawingCanvas.ReleaseMouseCapture();
        _viewModel.ActivatePanTool();
        FitImageToWindow();
    }

    private TextBlock CreateCoordinateLabel(double x, double y, double offset = 4)
    {
        TextBlock label = new TextBlock
        {
            Text = $"X: {x:0.##}, Y: {y:0.##}",
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(4),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(label, x + offset);
        Canvas.SetTop(label, y + offset);
        return label;
    }

    private void RemoveCoordinatePreviewLabel()
    {
        if (_coordinatePreviewLabel == null)
            return;

        DrawingCanvas.Children.Remove(_coordinatePreviewLabel);
        _coordinatePreviewLabel = null;
    }

    private void ViewportChanged(object sender, RoutedEventArgs e)
    {
        UpdateMinimapViewport();
    }

    private void UpdateMinimapViewport()
    {
        double zoom = CurrentScale;
        if (DrawingCanvas.Width <= 0 || DrawingCanvas.Height <= 0 || zoom <= 0)
            return;

        double left = (ImageScrollViewer.HorizontalOffset - GetCenteredImageOffsetX(zoom)) / zoom;
        double top = (ImageScrollViewer.VerticalOffset - GetCenteredImageOffsetY(zoom)) / zoom;
        double width = Math.Min(DrawingCanvas.Width, ImageScrollViewer.ViewportWidth / zoom);
        double height = Math.Min(DrawingCanvas.Height, ImageScrollViewer.ViewportHeight / zoom);

        Canvas.SetLeft(MinimapViewport, Math.Clamp(left, 0, DrawingCanvas.Width));
        Canvas.SetTop(MinimapViewport, Math.Clamp(top, 0, DrawingCanvas.Height));
        MinimapViewport.Width = Math.Max(1, width);
        MinimapViewport.Height = Math.Max(1, height);
    }

    private void MinimapCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _navigatingMinimap = true;
        MinimapCanvas.CaptureMouse();
        NavigateFromMinimap(e.GetPosition(MinimapCanvas));
        e.Handled = true;
    }

    private void MinimapCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_navigatingMinimap)
            NavigateFromMinimap(e.GetPosition(MinimapCanvas));
    }

    private void MinimapCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _navigatingMinimap = false;
        MinimapCanvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void NavigateFromMinimap(Point point)
    {
        ImageScrollViewer.ScrollToHorizontalOffset(point.X * CurrentScale + GetCenteredImageOffsetX(CurrentScale) - ImageScrollViewer.ViewportWidth / 2);
        ImageScrollViewer.ScrollToVerticalOffset(point.Y * CurrentScale + GetCenteredImageOffsetY(CurrentScale) - ImageScrollViewer.ViewportHeight / 2);
    }

}
