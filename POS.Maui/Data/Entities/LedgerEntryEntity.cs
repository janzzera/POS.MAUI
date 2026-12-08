using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("LedgerEntry")]
    public sealed class LedgerEntryEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string CustomerId { get; set; } = "";
        public string BusinessDayId { get; set; } = "";
        public string? SaleId { get; set; }
        public LedgerEntryType Type { get; set; }
        public int AmountPesos { get; set; } // Charge +, Payment −, Adjustment ±
        public PaymentMethod? PaymentMethod { get; set; }
        public string? Note { get; set; }
        public long CreatedAt { get; set; }
    }
}
