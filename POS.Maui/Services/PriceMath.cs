
namespace POS.Maui.Services
{
    public static class PriceMath
    {
        public static int LineTotalCents(int unitPriceCents, int quantityMilli)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(unitPriceCents);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantityMilli);

            long product = (long)unitPriceCents * quantityMilli;
            return checked((int)((product + 500) / 1000));   // +500 = half-up for non-negative values
        }
    }
}
