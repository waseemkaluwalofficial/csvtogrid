using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace CsvToGrid.Services;

public sealed class CsvDataService
{
    private const int SavedColumnCount = 15;

    public DataTable ReadTargetData(string filePath)
    {
        DataTable table = new DataTable();
        using TextFieldParser parser = new TextFieldParser(filePath);
        parser.TextFieldType = FieldType.Delimited;
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;

        if (parser.EndOfData)
            return table;

        string[] headers = parser.ReadFields() ?? Array.Empty<string>();
        foreach (string header in headers)
            table.Columns.Add(header.Trim(), typeof(string));

        while (!parser.EndOfData)
        {
            string[] values = parser.ReadFields() ?? Array.Empty<string>();
            DataRow row = table.NewRow();
            int valueCount = Math.Min(values.Length, table.Columns.Count);
            for (int index = 0; index < valueCount; index++)
                row[index] = values[index];

            table.Rows.Add(row);
        }

        return table;
    }

    public static DataColumn? FindColumn(DataTable table, string name)
    {
        foreach (DataColumn column in table.Columns)
        {
            if (string.Equals(column.ColumnName.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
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

    public static bool CopyUpdatedCoordinates(DataRow sourceRow, DataRow targetRow, out string error)
    {
        DataColumn? sourceXPixel = FindColumn(sourceRow.Table, "Xpixel");
        DataColumn? sourceYPixel = FindColumn(sourceRow.Table, "YPixel");
        DataColumn? sourceXmm = FindColumn(sourceRow.Table, "Xmm");
        DataColumn? sourceYmm = FindColumn(sourceRow.Table, "Ymm");
        DataColumn? targetXPixel = FindColumn(targetRow.Table, "Xpixel");
        DataColumn? targetYPixel = FindColumn(targetRow.Table, "YPixel");
        DataColumn? targetXmm = FindColumn(targetRow.Table, "Xmm");
        DataColumn? targetYmm = FindColumn(targetRow.Table, "Ymm");
        if (sourceXPixel == null || sourceYPixel == null || sourceXmm == null || sourceYmm == null ||
            targetXPixel == null || targetYPixel == null || targetXmm == null || targetYmm == null)
        {
            error = "Both CSV rows must contain Xpixel, YPixel, Xmm, and Ymm columns.";
            return false;
        }

        targetRow[targetXPixel] = sourceRow[sourceXPixel];
        targetRow[targetYPixel] = sourceRow[sourceYPixel];
        targetRow[targetXmm] = sourceRow[sourceXmm];
        targetRow[targetYmm] = sourceRow[sourceYmm];
        error = string.Empty;
        return true;
    }

    public void SaveTargetDataCopy(DataTable table, string filePath)
    {
        using StreamWriter writer = new StreamWriter(filePath, false, new UTF8Encoding(true));
        int columnCount = Math.Min(table.Columns.Count, SavedColumnCount);

        foreach (DataRow row in table.Rows)
        {
            List<string> values = new List<string>();
            for (int columnIndex = 0; columnIndex < columnCount; columnIndex++)
            {
                string value = Convert.ToString(row[columnIndex], CultureInfo.InvariantCulture) ?? string.Empty;
                values.Add(EscapeCsvField(value));
            }

            writer.WriteLine(string.Join(",", values));
        }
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
