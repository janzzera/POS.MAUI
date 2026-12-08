using SQLite;

namespace POS.Maui.Data.Schema
{
    internal static class MigrationRunner
    {
        public static void Run(SQLiteConnection conn)
        {
            var current = conn.ExecuteScalar<int>("PRAGMA user_version");

            if (current > Migrations.LatestVersion)
                throw new InvalidOperationException(
                    $"Database is v{current} but this app only knows v{Migrations.LatestVersion}. " +
                    "An older app build was installed over a newer one.");

            for (var v = current; v < Migrations.LatestVersion; v++)
            {
                var target = v + 1;
                // Each version is all-or-nothing: a failed migration leaves the DB on the previous version.
                conn.RunInTransaction(() =>
                {
                    foreach (var sql in Migrations.All[v])
                        conn.Execute(sql);

                    conn.Execute($"PRAGMA user_version = {target}");
                });
            }
        }
    }
}
