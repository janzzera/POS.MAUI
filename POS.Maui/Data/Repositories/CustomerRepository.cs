using POS.Maui.Services;
using SQLite;

namespace POS.Maui.Data.Repositories;

public sealed class CustomerBalanceRow
{
    public string CustomerId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public int BalanceCents { get; set; }
    public long? LastActivityAt { get; set; }

    public string BalanceDisplay => Money.Format(BalanceCents);
    public bool HasBalance => BalanceCents > 0;
    public bool HasPhone => !string.IsNullOrWhiteSpace(Phone);
}

public sealed class CustomerRepository(SQLiteAsyncConnection reader, DatabaseInitializer init)
{
    public async Task<List<CustomerBalanceRow>> GetAllBalancesAsync()
    {
        await init.EnsureInitializedAsync();
        return await reader.QueryAsync<CustomerBalanceRow>(
            """
            SELECT CustomerId, Name, Phone, BalanceCents, LastActivityAt
            FROM CustomerBalance
            ORDER BY COALESCE(LastActivityAt, 0) DESC, Name COLLATE NOCASE ASC
            """);
    }
}