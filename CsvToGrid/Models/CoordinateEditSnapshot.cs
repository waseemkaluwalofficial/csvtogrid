using System.Data;

namespace CsvToGrid.Models;

public sealed class CoordinateEditSnapshot
{
    public CoordinateEditSnapshot(DataRow row, object previousX, object previousY)
    {
        Row = row;
        PreviousX = previousX;
        PreviousY = previousY;
    }

    public DataRow Row { get; }
    public object PreviousX { get; }
    public object PreviousY { get; }
}
