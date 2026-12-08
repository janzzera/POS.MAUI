using POS.Maui.Data.Schema;

namespace POS.Maui.Data
{
    public sealed class DatabaseInitializer
    {
        private readonly Lazy<Task> _init;

        public DatabaseInitializer(DbWriteQueue writes)
        {
            _init = new Lazy<Task>(() => writes.EnqueueAsync(conn =>
            {
                MigrationRunner.Run(conn);
#if DEBUG
                SchemaVerifier.Verify(conn);
#endif
            }));
        }

        /// Cheap to await repeatedly; runs migrations exactly once per app launch.
        public Task EnsureInitializedAsync() => _init.Value;
    }
}
