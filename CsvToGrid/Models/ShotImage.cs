using System.Windows.Media.Imaging;

namespace CsvToGrid.Models;

public sealed class ShotImage
{
    public ShotImage(string path, BitmapImage bitmap)
    {
        Path = path;
        Bitmap = bitmap;
    }

    public string Path { get; }
    public BitmapImage Bitmap { get; }
}
