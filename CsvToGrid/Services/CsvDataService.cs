using System.Data;
using System.Globalization;
using System.IO;
// Temporarily disabled with updated CSV saving: using System.Text;
using Microsoft.VisualBasic.FileIO;
using CsvToGrid.Models;

namespace CsvToGrid.Services;

public sealed class CsvDataService
{
    public DataTable ReadTargetData(string filePath)
    {
        return ReadHeaderCsv(filePath);
    }

    public DataTable ReadTargetDefinition(string filePath)
    {
        return ReadSchemaCsv(filePath, CsvSchemas.InspectionTarget);
    }

    public DataTable ReadResult(string filePath)
    {
        return ReadSchemaCsv(filePath, CsvSchemas.Result);
    }

    public static DataColumn? FindColumn(DataTable table, string name)
    {
        foreach (DataColumn column in table.Columns)
        {
            if (SameText(column.ColumnName, name))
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

    public static bool SameText(string? left, string? right)
    {
        string leftText = left ?? string.Empty;
        string rightText = right ?? string.Empty;
        return string.Equals(leftText.Trim(), rightText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    // Temporarily disabled with updated CSV saving:
    // public void SaveTargetData(DataTable table, string filePath)
    // {
    //     using StreamWriter writer = new StreamWriter(filePath, false, new UTF8Encoding(true));
    //     List<string> headers = new List<string>();
    //     foreach (DataColumn column in table.Columns)
    //     {
    //         headers.Add(column.ColumnName);
    //     }
    //
    //     WriteRecord(writer, headers);
    //
    //     foreach (DataRow row in table.Rows)
    //     {
    //         List<string> values = new List<string>();
    //         foreach (object? value in row.ItemArray)
    //         {
    //             string? text = Convert.ToString(value, CultureInfo.InvariantCulture);
    //             if (text == null)
    //                 text = string.Empty;
    //
    //             values.Add(text);
    //         }
    //         WriteRecord(writer, values);
    //     }
    // }

    public string? FindDataFile(string folderPath, string baseName, bool includePluralName = false)
    {
        List<string> fileNames = new List<string>();
        fileNames.Add(baseName);
        if (includePluralName && baseName.StartsWith("Result ", StringComparison.OrdinalIgnoreCase))
        {
            string resultNumber = baseName.Substring("Result".Length);
            fileNames.Add("Results" + resultNumber);
        }

        foreach (string fileName in fileNames)
        {
            string path = Path.Combine(folderPath, fileName + ".csv");
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    private static DataTable ReadSchemaCsv(string filePath, string[] columnNames)
    {
        DataTable table = new DataTable();
        foreach (string columnName in columnNames)
        {
            table.Columns.Add(columnName, typeof(string));
        }

        using (TextFieldParser parser = new TextFieldParser(filePath))
        {
            parser.TextFieldType = FieldType.Delimited;
            parser.SetDelimiters(",");

            while (!parser.EndOfData)
            {
                string[] fields = parser.ReadFields() ?? Array.Empty<string>();
                AddRow(table, fields);
            }
        }

        return table;
    }

    private static DataTable ReadHeaderCsv(string filePath)
    {
        DataTable table = new DataTable();
        using (TextFieldParser parser = new TextFieldParser(filePath))
        {
            parser.TextFieldType = FieldType.Delimited;
            parser.SetDelimiters(",");
            parser.HasFieldsEnclosedInQuotes = true;

            if (parser.EndOfData)
                return table;

            string[] headers = parser.ReadFields() ?? Array.Empty<string>();
            foreach (string header in headers)
            {
                table.Columns.Add(header.Trim(), typeof(string));
            }

            while (!parser.EndOfData)
            {
                string[] fields = parser.ReadFields() ?? Array.Empty<string>();
                AddRow(table, fields);
            }
        }

        return table;
    }

    private static void AddRow(DataTable table, string[] values)
    {
        DataRow row = table.NewRow();
        int valueCount = values.Length;
        if (table.Columns.Count < valueCount)
            valueCount = table.Columns.Count;

        for (int index = 0; index < valueCount; index++)
        {
            row[index] = values[index];
        }

        table.Rows.Add(row);
    }

    // Temporarily disabled with updated CSV saving:
    // private static void WriteRecord(TextWriter writer, IEnumerable<string> fields)
    // {
    //     List<string> escapedFields = new List<string>();
    //     foreach (string field in fields)
    //     {
    //         escapedFields.Add(EscapeField(field));
    //     }
    //
    //     writer.WriteLine(string.Join(",", escapedFields));
    // }
    //
    // private static string EscapeField(string value)
    // {
    //     bool needsQuotes = value.Contains(',') || value.Contains('"') || value.Contains('\r') || value.Contains('\n');
    //     if (!needsQuotes)
    //         return value;
    //
    //     return $"\"{value.Replace("\"", "\"\"")}\"";
    // }
}
