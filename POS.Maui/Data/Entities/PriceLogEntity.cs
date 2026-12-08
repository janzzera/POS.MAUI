using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("PriceLog")]
    public sealed class PriceLogEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string ProduceId { get; set; } = "";
        public int PricePerUnitPesos { get; set; }
        public int? CostPerUnitPesos { get; set; }
        public long ChangedAt { get; set; }
    }
}
