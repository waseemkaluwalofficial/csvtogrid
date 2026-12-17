// Temporarily disabled with file saving: using System.IO;
using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using CsvToGrid.Models;
// Temporarily disabled with CSV and image saving: using CsvToGrid.Services;
using CsvToGrid.ViewModels;
// Temporarily disabled with CSV and image saving: using Microsoft.Win32;
// Temporarily disabled with CSV and image saving: using IOPath = System.IO.Path;

namespace CsvToGrid.Views;

public partial class ImageViewerWindow : Window
{
    private const double MinimapPreviewWidth = 220;
    private const double MinimapPreviewHeight = 160;
    private const double ImageFitMargin = 24;
    private const double ZoomChangeTolerance = 0.0001;
    private readonly ImageViewerViewModel _viewModel;
    // Temporarily disabled: CSV row lookup for coordinate IDs and CSV editing.
    // private readonly TargetDataViewModel _csvViewModel;
    // private DataRow? _targetRow;
    // private readonly string _imageGroupKey;
    // Temporarily disabled with annotated image saving: private readonly BitmapSource _sourceImage;
    // Temporarily disabled with annotated image saving: private readonly ImageSaveService _imageSaveService = new ImageSaveService();
    private readonly Stack<Canvas> _undoStack = new Stack<Canvas>();
    // Temporarily disabled with CSV coordinate editing:
    // private readonly Stack<CoordinateEditSnapshot> _coordinateEditUndoStack = new Stack<CoordinateEditSnapshot>();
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

    public ImageViewerWindow(BitmapSource imageSource, string imagePath, TargetDataViewModel csvViewModel, DataRow targetRow)
    {
        InitializeComponent();
        // Temporarily disabled with annotated image saving: _sourceImage = imageSource;
        // Temporarily disabled with the CSV coordinate ID feature:
        // _csvViewModel = csvViewModel;
        // _targetRow = targetRow;
        // _imageGroupKey = IOPath.GetFileNameWithoutExtension(imagePath);
        _viewModel = new ImageViewerViewModel(imagePath);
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
        // Temporarily disabled with CSV coordinate editing:
        // _csvViewModel.PropertyChanged += CsvViewModel_PropertyChanged;
        // Closed += Window_Closed;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdateDrawingCursor();
        Loaded += Window_Loaded;
    }

    // Temporarily disabled with CSV coordinate editing:
    // private void Window_Closed(object? sender, EventArgs e)
    // {
        // _csvViewModel.PropertyChanged -= CsvViewModel_PropertyChanged;
    // }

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

    // Temporarily disabled with CSV coordinate editing:
    // private void CsvViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    // {
        // if (e.PropertyName != nameof(TargetDataViewModel.SelectedRow))
            // return;
        // DataRow? selectedRow = null;
        // if (_csvViewModel.SelectedRow != null)
            // selectedRow = _csvViewModel.SelectedRow.Row;
        // _targetRow = null;
        // if (selectedRow != null && _csvViewModel.ImageMatches(_imageGroupKey, selectedRow))
            // _targetRow = selectedRow;
    // }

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

        // Temporarily disabled: reading and displaying the selected CSV Coordinate ID,
        // and writing the clicked X/Y values to TargetData.csv.
        // Uncomment this block when those features are needed again.
        // if (_targetRow == null)
        // {
            // MessageBox.Show(this, "Select a matching row.", "No row", MessageBoxButton.OK, MessageBoxImage.Warning);
            // e.Handled = true;
            // return;
        // }
        // DataColumn? coordinateColumn = CsvDataService.FindColumn(_targetRow.Table, "Coordinate ID");
        // if (coordinateColumn == null)
        // {
            // MessageBox.Show(this, "TargetData.csv must contain a Coordinate ID column.",
                // "Coordinate ID not found", MessageBoxButton.OK, MessageBoxImage.Warning);
            // e.Handled = true;
            // return;
        // }
        // string coordinateId = CsvDataService.Text(_targetRow[coordinateColumn]);
        // if (string.IsNullOrWhiteSpace(coordinateId))
        // {
            // MessageBox.Show(this, "The selected CSV row has no Coordinate ID.",
                // "Coordinate ID missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            // e.Handled = true;
            // return;
        // }
        // CoordinateEditSnapshot? coordinateEdit;
        // string coordinateError;
        // bool coordinatesUpdated = _csvViewModel.TryUpdateCoordinates(
            // _targetRow, point.X, point.Y, out coordinateEdit, out coordinateError);
        // if (!coordinatesUpdated)
        // {
            // MessageBox.Show(this, coordinateError, "Point not saved", MessageBoxButton.OK, MessageBoxImage.Warning);
            // e.Handled = true;
            // return;
        // }
        // if (coordinateEdit == null)
            // return;
        // _coordinateEditUndoStack.Push(coordinateEdit);

        Canvas pointMarker = AddPointMarker(point.X, point.Y);
        _undoStack.Push(pointMarker);
        _coordinatePreviewLabel = CreateCoordinateLabel(point.X, point.Y);
        DrawingCanvas.Children.Add(_coordinatePreviewLabel);
        e.Handled = true;
    }

    private Canvas AddPointMarker(double x, double y)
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
        // Temporarily disabled: show the selected CSV Coordinate ID by the cross.
        // TextBlock label = new TextBlock
        // {
            // Text = $"ID {coordinateId}",
            // Foreground = Brushes.White,
            // Background = new SolidColorBrush(Color.FromArgb(210, 0, 0, 0)),
            // Padding = new Thickness(3),
            // IsHitTestVisible = false
        // };
        // Canvas.SetLeft(label, 24);
        // Canvas.SetTop(label, 0);
        // marker.Children.Add(label);

        marker.Children.Add(horizontalLine);
        marker.Children.Add(verticalLine);
        Canvas.SetLeft(marker, x - 9);
        Canvas.SetTop(marker, y - 9);
        PointMarkerCanvas.Children.Add(marker);
        return marker;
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

        // Uncomment when CSV coordinate editing is enabled again:
        // _csvViewModel.RestoreCoordinates(_coordinateEditUndoStack.Pop());
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        // Temporarily disabled: saving the updated CSV and annotated image.
        // Uncomment this block when saving is needed again.
        // string csvBaseName = "data";
        // if (!string.IsNullOrWhiteSpace(_csvViewModel.SourceCsvPath))
            // csvBaseName = IOPath.GetFileNameWithoutExtension(_csvViewModel.SourceCsvPath);
        // SaveFileDialog dialog = new SaveFileDialog();
        // dialog.Title = "Save updated CSV";
        // dialog.FileName = $"{csvBaseName}_updated.csv";
        // dialog.DefaultExt = ".csv";
        // dialog.AddExtension = true;
        // dialog.Filter = "CSV files (*.csv)|*.csv";
        // dialog.OverwritePrompt = true;
        // if (dialog.ShowDialog(this) != true)
            // return;
        // if (!string.IsNullOrWhiteSpace(_csvViewModel.SourceCsvPath))
        // {
            // string sourcePath = IOPath.GetFullPath(_csvViewModel.SourceCsvPath);
            // string outputPath = IOPath.GetFullPath(dialog.FileName);
            // bool isSameFile = string.Equals(sourcePath, outputPath, StringComparison.OrdinalIgnoreCase);
            // if (isSameFile)
            // {
                // MessageBox.Show(this, "Choose another CSV name.", "Input file", MessageBoxButton.OK, MessageBoxImage.Warning);
                // return;
            // }
        // }
        // string csvOutputPath = dialog.FileName;
        // string? csvOutputFolder = IOPath.GetDirectoryName(csvOutputPath);
        // if (csvOutputFolder == null)
        // {
            // MessageBox.Show(this, "Choose a valid folder for the updated CSV.", "Invalid folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            // return;
        // }
        // string imageBaseName = IOPath.GetFileNameWithoutExtension(_viewModel.SourcePath);
        // string imageOutputPath = GetAvailableImagePath(csvOutputFolder, imageBaseName);
        // TextBlock? coordinatePreview = _coordinatePreviewLabel;
        // try
        // {
            // RemoveCoordinatePreviewLabel();
            // SaveOriginalSizeImage(imageOutputPath);
            // string savedCsvPath = _csvViewModel.SaveUpdatedCsv(csvOutputPath);
            // string message = $"Saved.\nCSV: {savedCsvPath}\nImage: {imageOutputPath}";
            // MessageBox.Show(this, message, "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        // }
        // catch (Exception exception)
        // {
            // MessageBox.Show(this, $"Save failed: {exception.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        // }
        // finally
        // {
            // if (coordinatePreview != null && _viewModel.ActiveTool == AnnotationTool.Point)
            // {
                // _coordinatePreviewLabel = coordinatePreview;
                // DrawingCanvas.Children.Add(coordinatePreview);
            // }
        // }
    }

    // Temporarily disabled: helpers for saving the annotated image.
    // private void SaveOriginalSizeImage(string imagePath)
    // {
        // DrawingCanvas.Children.Remove(PointMarkerCanvas);
    //
        // try
        // {
            // _imageSaveService.SaveAnnotatedImage(_sourceImage, PointMarkerCanvas, imagePath);
        // }
        // finally
        // {
            // DrawingCanvas.Children.Add(PointMarkerCanvas);
        // }
    // }
    //
    // private static string GetAvailableImagePath(string folder, string baseName)
    // {
        // string path = IOPath.Combine(folder, $"{baseName}_edited.png");
        // int suffix = 2;
        // while (File.Exists(path))
        // {
            // path = IOPath.Combine(folder, $"{baseName}_edited_{suffix}.png");
            // suffix++;
        // }
    //
        // return path;
    // }
    //
    private void Reset_Click(object sender, RoutedEventArgs e)
    {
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

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Close();
    }
}
