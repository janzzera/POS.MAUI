using System.Globalization;
using POS.Maui.Services;
using SQLite;

namespace POS.Maui.Data.Repositories;

public sealed record DailySummary(
    DateOnly Date,
    int SaleCount,
    long GrossSalesCents,
    long NetSalesCents,
    long CashSalesCents,
    long CashUtangRepaidCents,
    long EWalletSalesCents,
    long EWalletUtangRepaidCents,
    long NewCreditIssuedCents,
    long TotalOutstandingCreditCents,
    long TotalDiscountCents,
    long RoundOffDiscountCents,
    long HaggleDiscountCents,
    IReadOnlyList<TopProduceByWeightRow> TopByWeight)
{
    public long NetCashCollectedCents => CashSalesCents + CashUtangRepaidCents;
    public long NetEWalletCollectedCents => EWalletSalesCents + EWalletUtangRepaidCents;
}

public sealed class TopProduceByWeightRow
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public int Rank { get; set; }
    public string ProduceId { get; set; } = "";
    public string Name { get; set; } = "";
    public string ColorHex { get; set; } = "#9E9E9E";
    public long TotalGrams { get; set; }
    public long RevenueCents { get; set; }
    public int LineCount { get; set; }

    public string RankDisplay => $"#{Rank}";
    public Color BadgeColor => Color.FromArgb(ColorHex);
    public string WeightDisplay => $"{(TotalGrams / 1000m).ToString("0.00", Inv)} kg";
    public string DetailDisplay =>
        $"{Money.Format(RevenueCents)} · {LineCount} {(LineCount == 1 ? "weighing" : "weighings")}";
}

public sealed class ReportRepository(SQLiteAsyncConnection reader, DatabaseInitializer init)
{
    public async Task<DailySummary> GetDailySummaryAsync(DateOnly date)
    {
        await init.EnsureInitializedAsync();

        var localDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Total unpaid credit across ALL days (still useful even on a day with 0 sales)
        var totalOutstanding = await reader.ExecuteScalarAsync<long>(
            "SELECT COALESCE(SUM(BalanceCents), 0) FROM CustomerBalance WHERE BalanceCents > 0");

        var dayId = await reader.ExecuteScalarAsync<string?>(
            "SELECT Id FROM BusinessDay WHERE LocalDate = ? LIMIT 1", localDate);

        if (dayId is null)
        {
            return new DailySummary(
                Date: date, SaleCount: 0,
                GrossSalesCents: 0, NetSalesCents: 0,
                CashSalesCents: 0, CashUtangRepaidCents: 0,
                EWalletSalesCents: 0, EWalletUtangRepaidCents: 0,
                NewCreditIssuedCents: 0, TotalOutstandingCreditCents: totalOutstanding,
                TotalDiscountCents: 0, RoundOffDiscountCents: 0, HaggleDiscountCents: 0,
                TopByWeight: []);
        }

        // 1. Sales aggregates for the selected business day (Completed sales only)
        var salesAgg = (await reader.QueryAsync<SalesAggRow>(
            """
            SELECT COUNT(*)                                                              AS SaleCount,
                   COALESCE(SUM(CalculatedTotalCents), 0)                                AS GrossSalesCents,
                   COALESCE(SUM(FinalTotalCents), 0)                                     AS NetSalesCents,
                   COALESCE(SUM(CASE WHEN PaymentType = 'Cash'      THEN FinalTotalCents ELSE 0 END), 0) AS CashSalesCents,
                   COALESCE(SUM(CASE WHEN PaymentType = 'EWallet'   THEN FinalTotalCents ELSE 0 END), 0) AS EWalletSalesCents,
                   COALESCE(SUM(CASE WHEN PaymentType = 'CreditTab' THEN FinalTotalCents ELSE 0 END), 0) AS NewCreditIssuedCents,
                   COALESCE(SUM(DiscountCents), 0)                                       AS TotalDiscountCents,
                   COALESCE(SUM(CASE WHEN DiscountType = 'RoundDown' THEN DiscountCents ELSE 0 END), 0) AS RoundOffDiscountCents,
                   COALESCE(SUM(CASE WHEN DiscountType = 'Haggle'    THEN DiscountCents ELSE 0 END), 0) AS HaggleDiscountCents
            FROM Sale
            WHERE BusinessDayId = ? AND Status = 'Completed'
            """,
            dayId)).First();

        // 2. Utang repayments collected on this day (Payment AmountCents is negative → negate to positive)
        var ledgerAgg = (await reader.QueryAsync<LedgerAggRow>(
            """
            SELECT COALESCE(-SUM(CASE WHEN Type = 'Payment' AND PaymentMethod = 'Cash'    THEN AmountCents ELSE 0 END), 0) AS CashRepaidCents,
                   COALESCE(-SUM(CASE WHEN Type = 'Payment' AND PaymentMethod = 'EWallet' THEN AmountCents ELSE 0 END), 0) AS EWalletRepaidCents
            FROM LedgerEntry
            WHERE BusinessDayId = ?
            """,
            dayId)).First();

        // 3. Top vegetables sold by weight (kg) on this day
        var topWeight = await reader.QueryAsync<TopProduceByWeightRow>(
            """
            SELECT si.ProduceId,
                   si.NameSnapshot                 AS Name,
                   COALESCE(p.ColorHex, '#9E9E9E') AS ColorHex,
                   SUM(si.QuantityMilli)           AS TotalGrams,
                   SUM(si.LineTotalCents)          AS RevenueCents,
                   COUNT(*)                        AS LineCount
            FROM SaleItem si
            JOIN Sale s ON s.Id = si.SaleId
            LEFT JOIN Produce p ON p.Id = si.ProduceId
            WHERE s.BusinessDayId = ?
              AND s.Status = 'Completed'
              AND si.UnitTypeSnapshot = 'Kg'
            GROUP BY si.ProduceId
            ORDER BY TotalGrams DESC, RevenueCents DESC
            """,
            dayId);

        for (var i = 0; i < topWeight.Count; i++)
            topWeight[i].Rank = i + 1;

        return new DailySummary(
            Date: date,
            SaleCount: salesAgg.SaleCount,
            GrossSalesCents: salesAgg.GrossSalesCents,
            NetSalesCents: salesAgg.NetSalesCents,
            CashSalesCents: salesAgg.CashSalesCents,
            CashUtangRepaidCents: ledgerAgg.CashRepaidCents,
            EWalletSalesCents: salesAgg.EWalletSalesCents,
            EWalletUtangRepaidCents: ledgerAgg.EWalletRepaidCents,
            NewCreditIssuedCents: salesAgg.NewCreditIssuedCents,
            TotalOutstandingCreditCents: totalOutstanding,
            TotalDiscountCents: salesAgg.TotalDiscountCents,
            RoundOffDiscountCents: salesAgg.RoundOffDiscountCents,
            HaggleDiscountCents: salesAgg.HaggleDiscountCents,
            TopByWeight: topWeight);
    }

    private sealed class SalesAggRow
    {
        public int SaleCount { get; set; }
        public long GrossSalesCents { get; set; }
        public long NetSalesCents { get; set; }
        public long CashSalesCents { get; set; }
        public long EWalletSalesCents { get; set; }
        public long NewCreditIssuedCents { get; set; }
        public long TotalDiscountCents { get; set; }
        public long RoundOffDiscountCents { get; set; }
        public long HaggleDiscountCents { get; set; }
    }

    private sealed class LedgerAggRow
    {
        public long CashRepaidCents { get; set; }
        public long EWalletRepaidCents { get; set; }
    }
}

