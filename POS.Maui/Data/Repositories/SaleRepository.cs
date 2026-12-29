using POS.Maui.Data.Entities;
using POS.Maui.Services.Cart;
using POS.Maui.Services.Checkout;
using SQLite;

namespace POS.Maui.Data.Repositories;

public sealed record CompletedSale(
    string SaleId,
    int DailyNumber,
    int FinalTotalCents,
    PaymentType PaymentType,
    int? TenderedCents,
    int? ChangeCents,
    string? CustomerName = null,
    int? NewBalanceCents = null);

public sealed class SaleRepository(DbWriteQueue writes)
{
    public Task<CompletedSale> CompleteSaleAsync(
        CheckoutDraft draft,
        IReadOnlyList<CartLine> lines,
        PaymentType paymentType,
        int? tenderedCents = null,
        string? customerId = null,
        string? customerName = null,
        string? customerPhone = null)
    {
        if (lines.Count == 0)
            throw new InvalidOperationException("Cannot complete a sale with an empty cart.");
        
        int? changeCents = null;
        string? trimmedName = null;
        string? trimmedPhone = null;
        if (paymentType == PaymentType.Cash)
        {
            if (tenderedCents is null || tenderedCents < draft.FinalTotalCents)
                throw new ArgumentOutOfRangeException(nameof(tenderedCents), "Cash tendered is less than the total.");
            changeCents = tenderedCents.Value - draft.FinalTotalCents;
        }
        else if (paymentType == PaymentType.CreditTab)
        {
            trimmedName = customerName?.Trim();
            trimmedPhone = string.IsNullOrWhiteSpace(customerPhone) ? null : customerPhone.Trim();
            if (string.IsNullOrEmpty(customerId) && string.IsNullOrEmpty(trimmedName))
                throw new ArgumentException("Customer name is required for a Credit Tab sale.", nameof(customerName));
            tenderedCents = null;
        }
        else
        {
            // E-Wallet: DB CHECK requires TenderedCents and ChangeCents to be NULL
            tenderedCents = null;
        }

        var snapshot = lines.ToArray();
        var linesSum = snapshot.Sum(l => l.LineTotalCents);
        if (linesSum != draft.CalculatedTotalCents)
            throw new InvalidOperationException(
                $"Cart total ({linesSum}) does not match checkout draft ({draft.CalculatedTotalCents}).");

        return writes.EnqueueAsync(conn =>
        {
            CompletedSale? result = null;
            conn.RunInTransaction(() =>
            {
                var now = Clock.NowMs();
                var dayId = EnsureTodayBusinessDay(conn, now);
                var dailyNumber = conn.ExecuteScalar<int>(
                    "SELECT COALESCE(MAX(DailyNumber), 0) + 1 FROM Sale WHERE BusinessDayId = ?", dayId);

                string? resolvedCustomerId = null;
                string? resolvedCustomerName = null;
                if (paymentType == PaymentType.CreditTab)
                {
                    (resolvedCustomerId, resolvedCustomerName) =
                        ResolveOrCreateCustomer(conn, customerId, trimmedName!, trimmedPhone, now);
                }

                var sale = new SaleEntity
                {
                    Id = Ids.New(),
                    BusinessDayId = dayId,
                    DailyNumber = dailyNumber,
                    CustomerId = resolvedCustomerId,
                    CalculatedTotalCents = draft.CalculatedTotalCents,
                    DiscountCents = draft.DiscountCents,
                    DiscountType = draft.DiscountType,
                    FinalTotalCents = draft.FinalTotalCents,
                    PaymentType = paymentType,
                    TenderedCents = tenderedCents,
                    ChangeCents = changeCents,
                    Status = SaleStatus.Completed,
                    ReceiptPrinted = false,
                    CreatedAt = now,
                };
                conn.Insert(sale);

                var items = snapshot.Select(l => new SaleItemEntity
                {
                    Id = Ids.New(),
                    SaleId = sale.Id,
                    ProduceId = l.ProduceId,
                    NameSnapshot = l.Name,
                    UnitTypeSnapshot = l.UnitType,
                    UnitPriceSnapshotCents = l.UnitPriceCents,
                    UnitCostSnapshotCents = l.UnitCostCents,
                    QuantityMilli = l.QuantityMilli,
                    EntryMode = l.EntryMode,
                    RequestedAmountCents = l.RequestedAmountCents,
                    LineTotalCents = l.LineTotalCents,
                });
                conn.InsertAll(items);

                int? newBalanceCents = null;
                if (paymentType == PaymentType.CreditTab)
                {
                    conn.Insert(new LedgerEntryEntity
                    {
                        Id = Ids.New(),
                        CustomerId = resolvedCustomerId!,
                        BusinessDayId = dayId,
                        SaleId = sale.Id,
                        Type = LedgerEntryType.Charge,
                        AmountCents = sale.FinalTotalCents,
                        PaymentMethod = null,       // required by DB CHECK for Charge
                        Note = $"Sale #{dailyNumber}",
                        CreatedAt = now,
                    });

                    newBalanceCents = conn.ExecuteScalar<int>(
                        "SELECT COALESCE(SUM(AmountCents), 0) FROM LedgerEntry WHERE CustomerId = ?",
                        resolvedCustomerId!);
                }

                result = new CompletedSale(
                    sale.Id, sale.DailyNumber, sale.FinalTotalCents,
                    sale.PaymentType, sale.TenderedCents, sale.ChangeCents,
                    resolvedCustomerName, newBalanceCents);
            });
            return result!;
        });
    }

    private static string EnsureTodayBusinessDay(SQLiteConnection conn, long nowMs)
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

    public static bool IsDuplicatePhone(SQLiteException ex) =>
        ex.Result == SQLite3.Result.Constraint &&
        ex.Message.Contains("Customer.Phone", StringComparison.OrdinalIgnoreCase);

    private static (string Id, string Name) ResolveOrCreateCustomer(
        SQLiteConnection conn, string? customerId, string name, string? phone, long nowMs)
    {
        if (!string.IsNullOrEmpty(customerId) && conn.Find<CustomerEntity>(customerId) is { } byId)
            return (byId.Id, byId.Name);

        // Reuse an existing customer if the vendor typed their exact name (case-insensitive)
        var byName = conn.Query<CustomerEntity>(
            "SELECT * FROM Customer WHERE Name = ? COLLATE NOCASE LIMIT 1", name).FirstOrDefault();
        if (byName is not null)
            return (byName.Id, byName.Name);

        var created = new CustomerEntity
        {
            Id = Ids.New(),
            Name = name,
            Phone = phone,
            CreatedAt = nowMs,
        };
        conn.Insert(created);
        return (created.Id, created.Name);
    }
}