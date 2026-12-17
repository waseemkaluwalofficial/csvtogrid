// Temporarily disabled image-saving logic. Uncomment this file and the callers to restore it.
// using System.IO;
// using System.Windows;
// using System.Windows.Controls;
// using System.Windows.Media;
// using System.Windows.Media.Imaging;
//
// namespace CsvToGrid.Services;
//
// public sealed class ImageSaveService
// {
//     private const double ImageDpi = 96;
//
//     public void SaveAnnotatedImage(BitmapSource sourceImage, Canvas markerCanvas, string filePath)
//     {
//         int imageWidth = sourceImage.PixelWidth;
//         int imageHeight = sourceImage.PixelHeight;
//         if (imageWidth <= 0 || imageHeight <= 0)
//             throw new InvalidOperationException("The image has no size.");
//
//         Transform originalTransform = markerCanvas.LayoutTransform;
//         try
//         {
//             // Render the coordinate markers at their original image positions.
//             markerCanvas.LayoutTransform = Transform.Identity;
//             markerCanvas.Measure(new Size(imageWidth, imageHeight));
//             markerCanvas.Arrange(new Rect(0, 0, imageWidth, imageHeight));
//             markerCanvas.UpdateLayout();
//
//             RenderTargetBitmap markerImage = new RenderTargetBitmap(
//                 imageWidth, imageHeight, ImageDpi, ImageDpi, PixelFormats.Pbgra32);
//             markerImage.Render(markerCanvas);
//
//             DrawingVisual fullImageVisual = new DrawingVisual();
//             using (DrawingContext drawingContext = fullImageVisual.RenderOpen())
//             {
//                 drawingContext.DrawImage(sourceImage, new Rect(0, 0, imageWidth, imageHeight));
//                 drawingContext.DrawImage(markerImage, new Rect(0, 0, imageWidth, imageHeight));
//             }
//
//             RenderTargetBitmap fullImage = new RenderTargetBitmap(
//                 imageWidth, imageHeight, ImageDpi, ImageDpi, PixelFormats.Pbgra32);
//             fullImage.Render(fullImageVisual);
//
//             // Save the whole image at its original pixel dimensions without cropping.
//             SavePng(fullImage, filePath);
//         }
//         finally
//         {
//             markerCanvas.LayoutTransform = originalTransform;
//             markerCanvas.UpdateLayout();
//         }
//     }
//
//     private static void SavePng(BitmapSource bitmap, string filePath)
//     {
//         PngBitmapEncoder encoder = new PngBitmapEncoder();
//         encoder.Frames.Add(BitmapFrame.Create(bitmap));
//
//         using (FileStream stream = File.Create(filePath))
//         {
//             encoder.Save(stream);
//         }
//     }
// }
