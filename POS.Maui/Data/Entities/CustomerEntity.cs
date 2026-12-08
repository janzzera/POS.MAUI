using SQLite;

namespace POS.Maui.Data.Entities
{
    [Table("Customer")]
    public sealed class CustomerEntity
    {
        [PrimaryKey] public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Phone { get; set; }
        public string? Note { get; set; }
        public long CreatedAt { get; set; }
    }
}
