
namespace POS.Maui.Services
{
    public static class DiscountMath
    {
        public static bool TryRoundDown(int totalCents, int stepPesos, out int finalCents)
        {
            finalCents = totalCents;
            if (totalCents <= 0 || stepPesos <= 0) return false;

            long step = (long)stepPesos * Money.MinorPerPeso;   
            long rounded = totalCents / step * step;            

            if (rounded <= 0 || rounded == totalCents) return false;

            finalCents = (int)rounded;
            return true;
        }

        public static int PercentOf(int partCents, int totalCents) =>
            totalCents <= 0 ? 0 : (int)((long)partCents * 100 / totalCents);
    }
}
