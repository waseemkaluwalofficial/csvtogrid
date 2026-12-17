namespace CsvToGrid.Models;

public static class CsvSchemas
{
    public static readonly string[] InspectionTarget =
    {
        "varity", "WID_U", "WKId_L", "Specific No", "InspectionTarget",
        "Shotid", "CoordId", "Shotid_2", "CoordId_2", "Shotid_3", "CoordId_3"
    };

    public static readonly string[] Result =
    {
        "Year", "Month", "Day", "Hour", "Min", "Sec", "varity", "WID_U",
        "WKId_L", "Specific No", "InspectionTarget", "Logic", "Result", "Standard"
    };
}
