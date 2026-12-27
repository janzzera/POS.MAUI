using POS.Maui.Data.Entities;

namespace POS.Maui.Services.Checkout
{
    public sealed record CheckoutDraft
    {
        public int CalculatedTotalCents { get; }
        public int DiscountCents { get; }        
        public DiscountType DiscountType { get; }
        public int FinalTotalCents => CalculatedTotalCents - DiscountCents;

        private CheckoutDraft(int calculated, int discount, DiscountType type)
        {
            CalculatedTotalCents = calculated;
            DiscountCents = discount;
            DiscountType = type;
        }

        public static CheckoutDraft Create(int calculatedTotalCents, int discountCents, DiscountType type)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(calculatedTotalCents);
            ArgumentOutOfRangeException.ThrowIfNegative(discountCents);

            if (discountCents >= calculatedTotalCents)
                throw new ArgumentOutOfRangeException(nameof(discountCents), "Customer must pay more than ₱0.");
            if ((discountCents == 0) != (type == DiscountType.None))
                throw new ArgumentException("Discount amount and discount type disagree.", nameof(type));

            return new CheckoutDraft(calculatedTotalCents, discountCents, type);
        }
    }
}
