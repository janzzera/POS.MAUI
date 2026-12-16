using POS.Maui.Data;
using POS.Maui.Data.Entities;

namespace POS.Maui.Services.Cart
{
    public sealed record CartLine(
        string LineId,
        string ProduceId,
        string Name,
        UnitType UnitType,
        int UnitPriceCents,
        int? UnitCostCents,
        int QuantityMilli,
        EntryMode EntryMode,
        int? RequestedAmountCents,
        int LineTotalCents,
        string ColorHex)
    {
        public string QuantityDisplay => Formatters.Quantity(QuantityMilli, UnitType);
        public string DetailDisplay => $"{QuantityDisplay} × {Formatters.Price(UnitPriceCents, UnitType)}";
        public string LineTotalDisplay => Money.Format(LineTotalCents);
        public Color BadgeColor => Color.FromArgb(ColorHex);


        public static CartLine ByQuantity(ProduceEntity p, int quantityMilli) => new(
            LineId: Ids.New(),
            ProduceId: p.Id,
            Name: p.Name,
            UnitType: p.UnitType,
            UnitPriceCents: p.PricePerUnitCents,
            UnitCostCents: p.CostPerUnitCents,
            QuantityMilli: quantityMilli,
            EntryMode: EntryMode.ByQty,
            RequestedAmountCents: null,
            LineTotalCents: PriceMath.LineTotalCents(p.PricePerUnitCents, quantityMilli),
            ColorHex: p.ColorHex);

        // 2.3 will add: public static CartLine ByAmount(ProduceEntity p, int amountCents)
    }
}
