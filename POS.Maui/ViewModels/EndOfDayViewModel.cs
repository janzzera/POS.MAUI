using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Repositories;
using POS.Maui.Services;

namespace POS.Maui.ViewModels;

public partial class EndOfDayViewModel(ReportRepository reports) : ObservableObject
{
    public ObservableCollection<TopProduceByWeightRow> TopByWeight { get; } = [];

    // ───────── Date selection ─────────

    [ObservableProperty] private DateTime selectedDate = DateTime.Today;
    public DateTime MaximumDate => DateTime.Today;
    public bool CanGoNext => SelectedDate.Date < DateTime.Today;

    partial void OnSelectedDateChanged(DateTime value)
    {
        OnPropertyChanged(nameof(CanGoNext));
        NextDayCommand.NotifyCanExecuteChanged();
        _ = LoadAsync();
    }

    // ───────── KPI display strings ─────────

    [ObservableProperty] private string grossSalesDisplay = "₱0.00";
    [ObservableProperty] private string netSalesDisplay = "₱0.00";
    [ObservableProperty] private string saleCountSubtitle = "0 sales";

    [ObservableProperty] private string netCashDisplay = "₱0.00";
    [ObservableProperty] private string cashBreakdown = "No cash collected";

    [ObservableProperty] private string eWalletDisplay = "₱0.00";
    [ObservableProperty] private string eWalletBreakdown = "No e-wallet payments";

    [ObservableProperty] private string newCreditDisplay = "₱0.00";
    [ObservableProperty] private string totalUnpaidSubtitle = "All unpaid tabs: ₱0.00";

    [ObservableProperty] private string totalDiscountDisplay = "₱0.00";
    [ObservableProperty] private string discountBreakdown = "Round-off ₱0.00 · Haggled ₱0.00";

    // ───────── Commands ─────────

    [RelayCommand]
    private async Task LoadAsync()
    {
        var date = DateOnly.FromDateTime(SelectedDate);
        var s = await reports.GetDailySummaryAsync(date);

        GrossSalesDisplay = Money.Format(s.GrossSalesCents);
        NetSalesDisplay = Money.Format(s.NetSalesCents);
        SaleCountSubtitle = s.SaleCount == 1 ? "1 completed sale" : $"{s.SaleCount} completed sales";

        NetCashDisplay = Money.Format(s.NetCashCollectedCents);
        CashBreakdown = s.CashUtangRepaidCents > 0
            ? $"Sales {Money.Format(s.CashSalesCents)} + Utang paid {Money.Format(s.CashUtangRepaidCents)}"
            : $"Cash sales: {Money.Format(s.CashSalesCents)}";

        EWalletDisplay = Money.Format(s.NetEWalletCollectedCents);
        EWalletBreakdown = s.EWalletUtangRepaidCents > 0
            ? $"Sales {Money.Format(s.EWalletSalesCents)} + Utang paid {Money.Format(s.EWalletUtangRepaidCents)}"
            : $"E-Wallet sales: {Money.Format(s.EWalletSalesCents)}";

        NewCreditDisplay = Money.Format(s.NewCreditIssuedCents);
        TotalUnpaidSubtitle = $"All unpaid tabs: {Money.Format(s.TotalOutstandingCreditCents)}";

        TotalDiscountDisplay = Money.Format(s.TotalDiscountCents);
        DiscountBreakdown = $"Round-off {Money.Format(s.RoundOffDiscountCents)} · Haggled {Money.Format(s.HaggleDiscountCents)}";

        TopByWeight.Clear();
        foreach (var row in s.TopByWeight) TopByWeight.Add(row);
    }

    [RelayCommand]
    private void PreviousDay() => SelectedDate = SelectedDate.AddDays(-1);

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextDay()
    {
        if (SelectedDate.Date < DateTime.Today)
            SelectedDate = SelectedDate.AddDays(1);
    }

    [RelayCommand]
    private void Today()
    {
        if (SelectedDate.Date != DateTime.Today) SelectedDate = DateTime.Today;
        else _ = LoadAsync();
    }
}

