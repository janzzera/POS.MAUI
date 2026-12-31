using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Data.Repositories;
using POS.Maui.Services;
using System.Collections.ObjectModel;

namespace POS.Maui.ViewModels
{
    public partial class CreditLedgerViewModel(CustomerRepository repo) : ObservableObject
    {
        private readonly AmountInputBuffer _payBuffer = new();
        private List<CustomerBalanceRow> _all = [];

        public ObservableCollection<CustomerBalanceRow> Customers { get; } = [];
        public ObservableCollection<LedgerHistoryRow> History { get; } = [];

        [ObservableProperty] private string searchText = "";

        [ObservableProperty, NotifyPropertyChangedFor(nameof(SettledToggleText))]
        private bool showSettled;

        [ObservableProperty] private string summaryText = "Total unpaid: ₱0.00";

        public string SettledToggleText => ShowSettled ? "Unpaid only" : "Show settled";

        partial void OnSearchTextChanged(string value) => ApplyFilter();

        [ObservableProperty, NotifyPropertyChangedFor(
            nameof(HasSelection), nameof(HasNoSelection), nameof(CanPaySelected), nameof(SettleButtonText))]
        private CustomerBalanceRow? selectedCustomer;

        public bool HasSelection => SelectedCustomer is not null;
        public bool HasNoSelection => SelectedCustomer is null;
        public bool CanPaySelected => SelectedCustomer is { BalanceCents: > 0 };
        public string SettleButtonText => SelectedCustomer is { BalanceCents: > 0 } c
            ? $"Settle {c.BalanceDisplay}"
            : "Settled";

        partial void OnSelectedCustomerChanged(CustomerBalanceRow? value)
        {
            OpenPartialPaymentCommand.NotifyCanExecuteChanged();
            OpenFullSettlementCommand.NotifyCanExecuteChanged();
            _ = LoadHistoryAsync(value?.CustomerId);
        }

        [ObservableProperty] private bool isPaymentOpen;

        [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCashSelected), nameof(IsEWalletSelected))]
        private PaymentMethod paymentMethod = PaymentMethod.Cash;

        [ObservableProperty] private string? paymentLimitMessage;
        [ObservableProperty] private string? paymentError;

        [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ConfirmPaymentCommand))]
        private bool isBusy;

        public bool IsCashSelected => PaymentMethod == PaymentMethod.Cash;
        public bool IsEWalletSelected => PaymentMethod == PaymentMethod.EWallet;

        private int CurrentBalanceCents => SelectedCustomer?.BalanceCents ?? 0;
        private int EnteredPaymentCents => _payBuffer.Cents ?? 0;

        public string PayInputDisplay => $"₱{_payBuffer.Display}";
        public string PayBalanceHint => $"Current balance: {Money.Format(CurrentBalanceCents)}";
        public string PayRemainingDisplay => EnteredPaymentCents > 0
            ? $"Remaining after payment: {Money.Format(Math.Max(0, CurrentBalanceCents - EnteredPaymentCents))}"
            : "Enter amount or tap Full Balance";

        public bool CanConfirmPayment =>
            !IsBusy && SelectedCustomer is not null &&
            EnteredPaymentCents > 0 && EnteredPaymentCents <= CurrentBalanceCents;

        public string ConfirmPaymentText => CanConfirmPayment
            ? $"CONFIRM PAYMENT  ·  {Money.Format(EnteredPaymentCents)}"
            : "ENTER AMOUNT";

        [RelayCommand]
        private async Task LoadAsync()
        {
            var previousId = SelectedCustomer?.CustomerId;

            var allBalances = await repo.GetAllBalancesAsync(onlyUnpaid: false);
            var unpaid = allBalances.Where(c => c.BalanceCents > 0).ToList();
            var totalUnpaid = unpaid.Sum(c => (long)c.BalanceCents);
            var buyerWord = unpaid.Count == 1 ? "buyer" : "buyers";
            SummaryText = $"Total unpaid: {Money.Format((int)Math.Min(int.MaxValue, totalUnpaid))} · {unpaid.Count} {buyerWord}";

            _all = ShowSettled ? allBalances : unpaid;
            ApplyFilter();

            // Keep the same customer selected if still visible, otherwise pick the first row
            SelectedCustomer = Customers.FirstOrDefault(c => c.CustomerId == previousId)
                            ?? Customers.FirstOrDefault();
        }

        [RelayCommand]
        private async Task ToggleSettledAsync()
        {
            ShowSettled = !ShowSettled;
            await LoadAsync();
        }

        [RelayCommand]
        private void SelectCustomer(CustomerBalanceRow row) => SelectedCustomer = row;

        private async Task LoadHistoryAsync(string? customerId)
        {
            History.Clear();
               if (string.IsNullOrEmpty(customerId)) return;

            var rows = await repo.GetLedgerAsync(customerId);
            foreach (var r in rows) History.Add(r);
        }

        private void ApplyFilter()
        {
            var q = SearchText.Trim();
            Customers.Clear();
            foreach (var c in _all.Where(c =>
                q.Length == 0 ||
                c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (c.Phone?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)))
            {
                Customers.Add(c);
            }
        }

        [RelayCommand(CanExecute = nameof(CanPaySelected))]
        private void OpenPartialPayment() => OpenPaymentOverlay(prefillFull: false);

        [RelayCommand(CanExecute = nameof(CanPaySelected))]
        private void OpenFullSettlement() => OpenPaymentOverlay(prefillFull: true);

        private void OpenPaymentOverlay(bool prefillFull)
        {
            if (SelectedCustomer is not { BalanceCents: > 0 } c) return;

            _payBuffer.Clear();
            _payBuffer.MaxCents = c.BalanceCents;
            if (prefillFull) _payBuffer.Set(c.BalanceCents);

            PaymentMethod = PaymentMethod.Cash;
            PaymentLimitMessage = null;
            PaymentError = null;
            RefreshPayment();
            IsPaymentOpen = true;
        }

        [RelayCommand] private void SelectPaymentMethod(PaymentMethod method) => PaymentMethod = method;

        [RelayCommand]
        private void FillFullBalance()
        {
            if (CurrentBalanceCents <= 0) return;
            _payBuffer.Set(CurrentBalanceCents);
            PaymentLimitMessage = null;
            RefreshPayment();
        }

        [RelayCommand]
        private void ClearPaymentInput()
        {
            _payBuffer.Clear();
            PaymentLimitMessage = null;
            RefreshPayment();
        }

        [RelayCommand]
        private void Key(string key)
        {
            if (key.Length == 1 && _payBuffer.Press(key[0]))
                PaymentLimitMessage = null;
            else
                PaymentLimitMessage = $"Max payment is {Money.Format(CurrentBalanceCents)}, up to 2 decimals.";
            RefreshPayment();
        }

        [RelayCommand]
        private void Backspace()
        {
            _payBuffer.Backspace();
            PaymentLimitMessage = null;
            RefreshPayment();
        }

        [RelayCommand]
        private void ClosePayment() => IsPaymentOpen = false;

        [RelayCommand(CanExecute = nameof(CanConfirmPayment))]
        private async Task ConfirmPaymentAsync()
        {
            if (SelectedCustomer is null) return;

            IsBusy = true;
            PaymentError = null;
            try
            {
                await repo.RecordPaymentAsync(SelectedCustomer.CustomerId, EnteredPaymentCents, PaymentMethod);
                IsPaymentOpen = false;
                await LoadAsync();
            }
            catch (Exception ex)
            {
                PaymentError = $"Could not record payment: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
                RefreshPayment();
            }
        }

        private void RefreshPayment()
        {
            OnPropertyChanged(nameof(PayInputDisplay));
            OnPropertyChanged(nameof(PayBalanceHint));
            OnPropertyChanged(nameof(PayRemainingDisplay));
            OnPropertyChanged(nameof(CanConfirmPayment));
            OnPropertyChanged(nameof(ConfirmPaymentText));
            ConfirmPaymentCommand.NotifyCanExecuteChanged();
        }
    }
}
