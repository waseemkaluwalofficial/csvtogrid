using System.IO;
using System.Data;
using System.Globalization;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace CsvToGrid.Services;

public sealed class ImageService
{
    private const int ConvertedImageQuality = 100;
    private const int ShotNumberDigits = 3;

    private static readonly string[] ShotImageExtensions =
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp"
    };

    public List<string> FindRowImages(string folderPath, DataRow row)
    {
        List<string> matchingImages = new List<string>();
        DataColumn? shotColumn = CsvDataService.FindColumn(row.Table, "Shot Number");
        if (shotColumn == null)
            return matchingImages;

        string shotToken = CreateShotToken(CsvDataService.Text(row[shotColumn]));
        if (string.IsNullOrWhiteSpace(shotToken))
            return matchingImages;

        string[] folders = { folderPath, Path.Combine(folderPath, "Images") };

        foreach (string folder in folders)
        {
            if (!Directory.Exists(folder))
                continue;

            foreach (string path in Directory.EnumerateFiles(folder))
            {
                if (!HasSupportedExtension(path))
                    continue;

                string imageName = Path.GetFileName(path);
                if (!ContainsShotToken(imageName, shotToken))
                    continue;

                matchingImages.Add(path);
            }
        }

        return matchingImages;
    }

    public bool MatchesShotNumber(string imageName, DataRow row)
    {
        DataColumn? shotColumn = CsvDataService.FindColumn(row.Table, "Shot Number");
        if (shotColumn == null)
            return false;

        string shotToken = CreateShotToken(CsvDataService.Text(row[shotColumn]));
        return ContainsShotToken(imageName, shotToken);
    }

    private static string CreateShotToken(string shotNumber)
    {
        if (string.IsNullOrWhiteSpace(shotNumber))
            return string.Empty;

        int number;
        bool isNumber = int.TryParse(shotNumber, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out number);
        if (!isNumber || number < 0)
            return string.Empty;

        return "no" + number.ToString($"D{ShotNumberDigits}", CultureInfo.InvariantCulture);
    }

    private static bool ContainsShotToken(string imageName, string shotToken)
    {
        if (string.IsNullOrWhiteSpace(shotToken))
            return false;

        int matchIndex = imageName.IndexOf(shotToken, StringComparison.OrdinalIgnoreCase);
        while (matchIndex >= 0)
        {
            int tokenEnd = matchIndex + shotToken.Length;
            if (tokenEnd == imageName.Length || !char.IsDigit(imageName[tokenEnd]))
                return true;

            matchIndex = imageName.IndexOf(shotToken, tokenEnd, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static bool HasSupportedExtension(string path)
    {
        foreach (string extension in ShotImageExtensions)
        {
            if (Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static BitmapImage? LoadImage(string imagePath)
    {
        if (Path.GetExtension(imagePath).Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            using (SKBitmap bitmap = SKBitmap.Decode(imagePath))
            {
                if (bitmap == null)
                    return null;

                using (SKImage skImage = SKImage.FromBitmap(bitmap))
                using (SKData pngData = skImage.Encode(SKEncodedImageFormat.Png, ConvertedImageQuality))
                {
                    if (pngData == null)
                        return null;

                    using (MemoryStream stream = new MemoryStream(pngData.ToArray()))
                    {
                        BitmapImage convertedImage = new BitmapImage();
                        convertedImage.BeginInit();
                        convertedImage.StreamSource = stream;
                        convertedImage.CacheOption = BitmapCacheOption.OnLoad;
                        convertedImage.EndInit();
                        convertedImage.Freeze();
                        return convertedImage;
                    }
                }
            }
        }

        BitmapImage image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(imagePath);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    public BitmapImage? TryLoadImage(string imagePath, out string errorMessage)
    {
        try
        {
            BitmapImage? image = LoadImage(imagePath);
            if (image == null)
                errorMessage = "The image file could not be decoded.";
            else
                errorMessage = string.Empty;

            return image;
        }
        catch (Exception exception)
        {
            errorMessage = exception.Message;
            return null;
        }
    }
}
