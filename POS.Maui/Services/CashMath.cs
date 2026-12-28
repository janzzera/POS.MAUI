
namespace POS.Maui.Services
{
    public static class CashMath
    {
        public static bool TryChangeCents(int finalTotalCents, int tenderedCents, out int changeCents)
        {
            changeCents = 0;
            if (finalTotalCents <= 0 || tenderedCents < finalTotalCents) return false;

            changeCents = tenderedCents - finalTotalCents;
            return true;
        }

        public static int ShortByCents(int finalTotalCents, int tenderedCents) =>
            Math.Max(0, finalTotalCents - Math.Max(0, tenderedCents));
    }
}
