using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("BusinessDay")]
    public sealed class BusinessDayEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string LocalDate { get; set; } = "";
        public long OpenedAt { get; set; }
        public long? ClosedAt { get; set; }
        public int? OpeningCashCents { get; set; }
        public int? CountedCashCents { get; set; }
    }
}
