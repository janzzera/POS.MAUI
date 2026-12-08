using POS.Maui.Data.Entities;

namespace POS.Maui.Services
{
    public static class Formatters
    {
        public static string UnitName(UnitType u) => u switch
        {
            UnitType.Kg => "kilo",
            UnitType.Piece => "piece",
            _ => "bundle"
        };

        public static string UnitShort(UnitType u) => u switch
        {
            UnitType.Kg => "kg",
            UnitType.Piece => "pc",
            _ => "bundle"
        };

        public static string Price(int minor, UnitType u) => $"{Money.Format(minor)} / {UnitShort(u)}";
    }
}
