
namespace POS.Maui.Services
{
    public static class PriceMath
    {
        public static bool TryLineTotalCents(int unitPriceCents, int quantityMilli, out int totalCents)
        {
            totalCents = 0;
            if (unitPriceCents < 0 || quantityMilli <= 0) return false;

            long product = (long)unitPriceCents * quantityMilli;  
            long rounded = (product + 500) / 1000;                 
            if (rounded > int.MaxValue) return false;

            totalCents = (int)rounded;
            return true;
        }

        /// Throwing version for commit paths (cart / checkout), where bad input is a bug.
        public static int LineTotalCents(int unitPriceCents, int quantityMilli)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(unitPriceCents);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantityMilli);
            return TryLineTotalCents(unitPriceCents, quantityMilli, out var total)
                ? total
                : throw new OverflowException($"Line total overflow: {unitPriceCents} × {quantityMilli}");
        }
     
    }
}
