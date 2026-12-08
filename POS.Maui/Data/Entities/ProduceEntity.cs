using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("Produce")]
    public sealed class ProduceEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public UnitType UnitType { get; set; }
        public int PricePerUnitCents { get; set; }
        public int? CostPerUnitCents { get; set; }
        public string ColorHex { get; set; } = "#9E9E9E";
        public string? ImagePath { get; set; }
        public int SortOrder { get; set; }
        public bool IsAvailable { get; set; } = true;
        public bool IsArchived { get; set; }
        public long UpdatedAt { get; set; }
    }
}
