using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("Sale")]
    public sealed class SaleEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string BusinessDayId { get; set; } = "";
        public int DailyNumber { get; set; }
        public string? CustomerId { get; set; }
        public int CalculatedTotalPesos { get; set; }
        public int DiscountPesos { get; set; }
        public DiscountType DiscountType { get; set; } = DiscountType.None;
        public int FinalTotalPesos { get; set; }
        public PaymentType PaymentType { get; set; }
        public int? TenderedPesos { get; set; }
        public int? ChangePesos { get; set; }
        public SaleStatus Status { get; set; } = SaleStatus.Completed;
        public bool ReceiptPrinted { get; set; }
        public long CreatedAt { get; set; }
    }
}
