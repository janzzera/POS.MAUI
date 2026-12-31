using POS.Maui.Data.Entities;
using SQLite;

namespace POS.Maui.Data
{
    internal static class BusinessDayHelper
    {
        public static string EnsureToday(SQLiteConnection conn, long nowMs)
        {
            var today = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
            var existing = conn.ExecuteScalar<string?>(
                "SELECT Id FROM BusinessDay WHERE LocalDate = ? LIMIT 1", today);
            if (existing is not null) return existing;

            var day = new BusinessDayEntity
            {
                Id = Ids.New(),
                LocalDate = today,
                OpenedAt = nowMs,
            };
            conn.Insert(day);
            return day.Id;
        }
    }
}
