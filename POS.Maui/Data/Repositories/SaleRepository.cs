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
    int? ChangeCents);

public sealed class SaleRepository(DbWriteQueue writes)
{
    public Task<CompletedSale> CompleteSaleAsync(
        CheckoutDraft draft,
        IReadOnlyList<CartLine> lines,
        PaymentType paymentType,
        int? tenderedCents = null)
    {
        if (lines.Count == 0)
            throw new InvalidOperationException("Cannot complete a sale with an empty cart.");
        if (paymentType == PaymentType.CreditTab)
            throw new NotSupportedException("Credit Tab sales are handled in Task 3.3.");

        int? changeCents = null;
        if (paymentType == PaymentType.Cash)
        {
            if (tenderedCents is null || tenderedCents < draft.FinalTotalCents)
                throw new ArgumentOutOfRangeException(nameof(tenderedCents), "Cash tendered is less than the total.");
            changeCents = tenderedCents.Value - draft.FinalTotalCents;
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

                var sale = new SaleEntity
                {
                    Id = Ids.New(),
                    BusinessDayId = dayId,
                    DailyNumber = dailyNumber,
                    CustomerId = null,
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

                result = new CompletedSale(
                    sale.Id, sale.DailyNumber, sale.FinalTotalCents,
                    sale.PaymentType, sale.TenderedCents, sale.ChangeCents);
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
}