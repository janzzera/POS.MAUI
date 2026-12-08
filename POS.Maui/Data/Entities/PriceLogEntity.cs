using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("PriceLog")]
    public sealed class PriceLogEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string ProduceId { get; set; } = "";
        public int PricePerUnitCents { get; set; }
        public int? CostPerUnitCents { get; set; }
        public long ChangedAt { get; set; }
    }
}
