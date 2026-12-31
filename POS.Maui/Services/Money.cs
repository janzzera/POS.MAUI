using System.Globalization;

namespace POS.Maui.Services
{
    public static class Money
    {
        /// Stored integer units per ₱1. 100 = centavos (recommended). Set to 1 only if you truly store whole pesos.
        public const int MinorPerPeso = 100;

        private const decimal MaxPesos = 100_000m; // sanity cap for a veggie price

        /// "120", "120.5", "₱1,250.00" → minor units. Rejects negatives, letters, and sub-centavo input.
        public static bool TryParse(string? text, out int minor)
        {
            minor = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var s = text.Trim().Replace("₱", "").Replace(",", "").Trim();
            if (!decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var pesos))
                return false;
            if (pesos < 0 || pesos > MaxPesos) return false;

            var exact = pesos * MinorPerPeso;
            if (exact != decimal.Truncate(exact)) return false; // e.g. 120.505 → reject, never silently round money

            minor = (int)exact;
            return true;
        }

        /// For pre-filling an Entry: 12050 → "120.5", 12000 → "120"
        public static string ToInput(int minor) =>
            (minor / (decimal)MinorPerPeso).ToString("0.##", CultureInfo.InvariantCulture);

        /// For display: 12050 → "₱120.50"
        public static string Format(int minor) =>
            "₱" + (minor / (decimal)MinorPerPeso).ToString("#,##0.00", CultureInfo.InvariantCulture);

        /// For aggregate SUMs (long centavos) so daily totals never overflow int.
        public static string Format(long minor) =>
            "₱" + (minor / (decimal)MinorPerPeso).ToString("#,##0.00", CultureInfo.InvariantCulture);
    }
}
