using POS.Maui.Data.Entities;
using System.Globalization;
using POS.Maui.Data;    

namespace POS.Maui.Services
{
    public static class Formatters
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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

        public static string Quantity(int quantityMilli, UnitType u)
        {
            var units = quantityMilli / 1000m;
            return u switch
            {
                UnitType.Kg => quantityMilli < 1000 ? $"{quantityMilli} g" : $"{units.ToString("0.###", Inv)} kg",
                UnitType.Piece => $"{units.ToString("0.##", Inv)} pc",
                _ => $"{units.ToString("0.##", Inv)} bundle{(quantityMilli == 1000 ? "" : "s")}",
            };
        }

        public static string ShortDateTime(long? unixMs)
        {
            if (unixMs is null) return "—";
            var dt = Clock.ToLocal(unixMs.Value);
            return dt.Date == DateTime.Today
                ? $"Today · {dt:h:mm tt}"
                : dt.ToString("MMM d · h:mm tt", Inv);
        }
    }
}
