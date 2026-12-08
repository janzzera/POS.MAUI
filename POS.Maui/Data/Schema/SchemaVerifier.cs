using SQLite;
using POS.Maui.Data.Entities;

namespace POS.Maui.Data.Schema
{
    internal static class SchemaVerifier
    {
        private static readonly Type[] EntityTypes =
            [
                typeof(ProduceEntity), typeof(PriceLogEntity), typeof(BusinessDayEntity),
                typeof(CustomerEntity), typeof(SaleEntity), typeof(SaleItemEntity), typeof(LedgerEntryEntity)
            ];

        public static void Verify(SQLiteConnection conn)
        {
            var problems = new List<string>();

            foreach (var type in EntityTypes)
            {
                var map = conn.GetMapping(type);
                var dbCols = conn.GetTableInfo(map.TableName)
                                 .Select(c => c.Name)
                                 .ToHashSet(StringComparer.OrdinalIgnoreCase);

                if (dbCols.Count == 0) { problems.Add($"Table '{map.TableName}' does not exist"); continue; }

                var entityCols = map.Columns.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

                problems.AddRange(entityCols.Except(dbCols).Select(c => $"{map.TableName}.{c}: in C# but not in DB"));
                problems.AddRange(dbCols.Except(entityCols).Select(c => $"{map.TableName}.{c}: in DB but not in C#"));
            }

            if (problems.Count > 0)
                throw new InvalidOperationException("Schema drift detected:\n" + string.Join("\n", problems));
        }
    }
}
