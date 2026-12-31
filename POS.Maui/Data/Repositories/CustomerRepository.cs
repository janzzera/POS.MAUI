using POS.Maui.Data.Entities;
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
    public string LastActivityDisplay => $"Last: {Formatters.ShortDateTime(LastActivityAt)}";
}

public sealed class LedgerHistoryRow
{
    public string Id { get; set; } = "";
    public LedgerEntryType Type { get; set; }
    public int AmountCents { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
    public string? Note { get; set; }
    public long CreatedAt { get; set; }
    public int? DailyNumber { get; set; }
    public string? ItemsSummary { get; set; }

    public bool IsPayment => Type == LedgerEntryType.Payment;

    public string Title => Type switch
    {
        LedgerEntryType.Charge => DailyNumber is int n ? $"Charge · Sale #{n}" : "Charge",
        LedgerEntryType.Payment => $"Payment · {(PaymentMethod == Entities.PaymentMethod.EWallet ? "E-Wallet" : "Cash")}",
        _ => "Adjustment",
    };

    public string Subtitle
    {
        get
        {
            var when = Formatters.ShortDateTime(CreatedAt);
            var extra = !string.IsNullOrWhiteSpace(ItemsSummary) ? ItemsSummary : Note;
            return string.IsNullOrWhiteSpace(extra) ? when : $"{when} · {extra}";
        }
    }

    public string AmountDisplay => AmountCents >= 0
        ? $"+{Money.Format(AmountCents)}"
        : $"−{Money.Format(-AmountCents)}";
}

public sealed class CustomerRepository(SQLiteAsyncConnection reader, DbWriteQueue writes, DatabaseInitializer init)
{
    public async Task<List<CustomerBalanceRow>> GetAllBalancesAsync(bool onlyUnpaid = false)
    {
        await init.EnsureInitializedAsync();
        var where = onlyUnpaid ? "WHERE BalanceCents > 0" : "";
        return await reader.QueryAsync<CustomerBalanceRow>(
            $"""
            SELECT CustomerId, Name, Phone, BalanceCents, LastActivityAt
            FROM CustomerBalance
            {where}
            ORDER BY COALESCE(LastActivityAt, 0) DESC, Name COLLATE NOCASE ASC
            """);
    }

    public async Task<List<LedgerHistoryRow>> GetLedgerAsync(string customerId)
    {
        await init.EnsureInitializedAsync();
        return await reader.QueryAsync<LedgerHistoryRow>(
            """
            SELECT l.Id,
                   l.Type,
                   l.AmountCents,
                   l.PaymentMethod,
                   l.Note,
                   l.CreatedAt,
                   s.DailyNumber,
                   (SELECT GROUP_CONCAT(si.NameSnapshot, ', ')
                    FROM SaleItem si WHERE si.SaleId = l.SaleId) AS ItemsSummary
            FROM LedgerEntry l
            LEFT JOIN Sale s ON s.Id = l.SaleId
            WHERE l.CustomerId = ?
            ORDER BY l.CreatedAt DESC
            """,
            customerId);
    }

    /// Records a partial or full repayment as a negative Payment row in LedgerEntry.
    /// Returns the customer's updated balance in cents.
    public Task<int> RecordPaymentAsync(
        string customerId,
        int paymentCents,
        PaymentMethod method,
        string? note = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paymentCents);

        return writes.EnqueueAsync(conn =>
        {
            var newBalance = 0;
            conn.RunInTransaction(() =>
            {
                var currentBalance = conn.ExecuteScalar<int>(
                    "SELECT COALESCE(SUM(AmountCents), 0) FROM LedgerEntry WHERE CustomerId = ?",
                    customerId);

                if (currentBalance <= 0)
                    throw new InvalidOperationException("This customer has no unpaid balance.");
                if (paymentCents > currentBalance)
                    throw new ArgumentOutOfRangeException(nameof(paymentCents),
                        $"Payment ({Money.Format(paymentCents)}) exceeds balance ({Money.Format(currentBalance)}).");

                var now = Clock.NowMs();
                var dayId = BusinessDayHelper.EnsureToday(conn, now);

                var defaultNote = paymentCents == currentBalance ? "Full settlement" : "Partial payment";
                conn.Insert(new LedgerEntryEntity
                {
                    Id = Ids.New(),
                    CustomerId = customerId,
                    BusinessDayId = dayId,
                    SaleId = null,
                    Type = LedgerEntryType.Payment,
                    AmountCents = -paymentCents,   
                    PaymentMethod = method,       
                    Note = string.IsNullOrWhiteSpace(note) ? defaultNote : note.Trim(),
                    CreatedAt = now,
                });

                newBalance = currentBalance - paymentCents;
            });
            return newBalance;
        });
    }
}