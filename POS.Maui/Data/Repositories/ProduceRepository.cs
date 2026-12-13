using SQLite;
using POS.Maui.Data.Entities;

namespace POS.Maui.Data.Repositories
{
    public sealed class ProduceRepository(SQLiteAsyncConnection reader, DbWriteQueue writes, DatabaseInitializer init)
    {
        public async Task<List<ProduceEntity>> GetAllAsync(bool includeArchived = false)
        {
            await init.EnsureInitializedAsync();
            var q = reader.Table<ProduceEntity>();
            if (!includeArchived) q = q.Where(p => !p.IsArchived);
            return await q.OrderBy(p => p.SortOrder).ThenBy(p => p.Name).ToListAsync();
        }

        public async Task<ProduceEntity?> GetByIdAsync(string id)
        {
            await init.EnsureInitializedAsync();
            return await reader.FindAsync<ProduceEntity>(id);
        }

        /// Friendly pre-check; the UNIQUE index (UX_Produce_Name_Active) is the real guarantee.
        public async Task<bool> NameExistsAsync(string name, string? excludeId)
        {
            await init.EnsureInitializedAsync();
            var n = await reader.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Produce WHERE Name = ? COLLATE NOCASE AND IsArchived = 0 AND Id <> ?",
                name.Trim(), excludeId ?? "");
            return n > 0;
        }

        /// Insert (Id empty) or update. Logs price history on create and whenever price/cost changes.
        public Task SaveAsync(ProduceEntity item) => writes.EnqueueAsync(conn =>
        {
            conn.RunInTransaction(() =>
            {
                var now = Clock.NowMs();
                var existing = string.IsNullOrEmpty(item.Id) ? null : conn.Find<ProduceEntity>(item.Id);
                item.UpdatedAt = now;

                if (existing is null)
                {
                    if (string.IsNullOrEmpty(item.Id)) item.Id = Ids.New();
                    item.SortOrder = conn.ExecuteScalar<int>("SELECT COALESCE(MAX(SortOrder), -1) + 1 FROM Produce");
                    conn.Insert(item);
                    LogPrice(conn, item, now);
                }
                else
                {
                    item.SortOrder = existing.SortOrder;   // the form doesn't edit grid order
                    item.IsArchived = existing.IsArchived; // archive state changes only via SetArchivedAsync
                    conn.Update(item);

                    if (existing.PricePerUnitCents != item.PricePerUnitCents ||
                        existing.CostPerUnitCents != item.CostPerUnitCents)
                        LogPrice(conn, item, now);
                }
            });
        });

        public Task SetArchivedAsync(string id, bool archived) => writes.EnqueueAsync(conn =>
            conn.Execute("UPDATE Produce SET IsArchived = ?, UpdatedAt = ? WHERE Id = ?", archived, Clock.NowMs(), id));

        public static bool IsDuplicateName(SQLiteException ex) =>
            ex.Result == SQLite3.Result.Constraint &&
            ex.Message.Contains("Produce.Name", StringComparison.OrdinalIgnoreCase);

        private static void LogPrice(SQLiteConnection conn, ProduceEntity p, long now) =>
            conn.Insert(new PriceLogEntity
            {
                Id = Ids.New(),
                ProduceId = p.Id,
                PricePerUnitCents = p.PricePerUnitCents,
                CostPerUnitCents = p.CostPerUnitCents,
                ChangedAt = now
            });
    }
}
