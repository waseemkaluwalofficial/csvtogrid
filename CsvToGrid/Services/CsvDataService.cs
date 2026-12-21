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

    public static bool CopyCameraCoordinates(DataRow sourceRow, DataRow targetRow, out string error)
    {
        DataColumn? sourceX = FindColumn(sourceRow.Table, "X Camera");
        DataColumn? sourceY = FindColumn(sourceRow.Table, "Y Camera");
        DataColumn? targetX = FindColumn(targetRow.Table, "X Camera");
        DataColumn? targetY = FindColumn(targetRow.Table, "Y Camera");
        if (sourceX == null || sourceY == null || targetX == null || targetY == null)
        {
            error = "Both CSV rows must contain X Camera and Y Camera columns.";
            return false;
        }

        targetRow[targetX] = sourceRow[sourceX];
        targetRow[targetY] = sourceRow[sourceY];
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
