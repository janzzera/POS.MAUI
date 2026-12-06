using SQLite;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace POS.Maui.Data
{
    public sealed class DbWriteQueue : IDisposable
    {
        private readonly Channel<Action<SQLiteConnection>> _jobs =
        Channel.CreateUnbounded<Action<SQLiteConnection>>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        private readonly SQLiteConnection _conn;
        private readonly Task _worker;

        public DbWriteQueue(string dbPath)
        {
            _conn = new SQLiteConnection(dbPath,
                SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);

            _conn.ExecuteScalar<string>("PRAGMA journal_mode=WAL;"); // concurrent readers
            _conn.Execute("PRAGMA synchronous=NORMAL;");             // safe with WAL, faster
            _conn.Execute("PRAGMA foreign_keys=ON;");

            _worker = Task.Run(ProcessAsync); // thread-pool, never the UI thread
        }

        private async Task ProcessAsync()
        {
            await foreach (var job in _jobs.Reader.ReadAllAsync())
            {
                Debug.Assert(!MainThread.IsMainThread, "DB write ran on UI thread!");
                job(_conn); // job captures its own exceptions → never kills the loop
            }
        }

        /// <summary>Queue a write that returns a value (e.g., rows affected).</summary>
        public Task<T> EnqueueAsync<T>(Func<SQLiteConnection, T> work)
        {
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

            Action<SQLiteConnection> job = conn =>
            {
                try { tcs.SetResult(work(conn)); }
                catch (Exception ex) { tcs.SetException(ex); }
            };

            if (!_jobs.Writer.TryWrite(job))
                tcs.SetException(new ObjectDisposedException(nameof(DbWriteQueue)));

            return tcs.Task;
        }

        /// <summary>Queue a write with no return value.</summary>
        public Task EnqueueAsync(Action<SQLiteConnection> work) =>
            EnqueueAsync(conn => { work(conn); return true; });

        /// <summary>Queue several writes as ONE atomic transaction (e.g., Sale + SaleItems + LedgerEntry).</summary>
        public Task InTransactionAsync(Action<SQLiteConnection> work) =>
            EnqueueAsync(conn => conn.RunInTransaction(() => work(conn)));

        public void Dispose()
        {
            _jobs.Writer.TryComplete();
            _worker.Wait(TimeSpan.FromSeconds(3)); // drain pending writes
            _conn.Dispose();
        }

    }
}
