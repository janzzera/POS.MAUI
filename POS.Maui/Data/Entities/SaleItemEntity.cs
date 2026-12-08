using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("SaleItem")]
    public sealed class SaleItemEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string SaleId { get; set; } = "";
        public string ProduceId { get; set; } = "";
        public string NameSnapshot { get; set; } = "";
        public UnitType UnitTypeSnapshot { get; set; }
        public int UnitPriceSnapshotCents { get; set; }
        public int? UnitCostSnapshotCents { get; set; }
        public int QuantityMilli { get; set; } // grams for Kg; pieces × 1000
        public EntryMode EntryMode { get; set; } = EntryMode.ByQty;
        public int? RequestedAmountCents { get; set; } // set only for ByAmount
        public int LineTotalCents { get; set; }
    }
}
