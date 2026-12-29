using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Data.Repositories;
using POS.Maui.Services;
using POS.Maui.Services.Cart;
using POS.Maui.Services.Checkout;
using System.Collections.ObjectModel;
using SQLite;

namespace POS.Maui.ViewModels;

public partial class PaymentViewModel(SaleRepository sales, CustomerRepository customers, CartService cart) : ObservableObject
{
    private readonly AmountInputBuffer _tendered = new();
    private CheckoutDraft? _draft;
    private List<CustomerBalanceRow> _allCustomers = [];
    private CustomerBalanceRow? _selectedCustomer;

    public ObservableCollection<CustomerBalanceRow> CustomerSuggestions { get; } = [];

    public Action? BackRequested { get; set; }

    public Action? CloseRequested { get; set; }

    [ObservableProperty] private PaymentType selectedMethod = PaymentType.Cash;
    [ObservableProperty] private string? limitMessage;
    [ObservableProperty] private string? errorMessage;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CompleteSaleCommand))]
    private bool isBusy;

    [ObservableProperty] private bool isCompleted;
    [ObservableProperty] private CompletedSale? completedSale;

    [ObservableProperty] private string customerName = "";
    [ObservableProperty] private string customerPhone = "";

    partial void OnCustomerNameChanged(string value)
    {
        var trimmed = value.Trim();

        // Keep _selectedCustomer in sync if the vendor typed an exact match or edited the name
        _selectedCustomer = _allCustomers.FirstOrDefault(
            c => c.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

        if (_selectedCustomer is not null)
            CustomerPhone = "";     // existing customer already has their own phone record

        ErrorMessage = null;
        ApplyCustomerFilter();
        Refresh();
    }

    partial void OnSelectedMethodChanged(PaymentType value)
    {
        LimitMessage = null;
        ErrorMessage = null;
        Refresh();
    }

    partial void OnIsCompletedChanged(bool value) => Refresh();

    public bool IsActive => !IsCompleted;
    public bool IsCash => !IsCompleted && SelectedMethod == PaymentType.Cash;
    public bool IsEWallet => !IsCompleted && SelectedMethod == PaymentType.EWallet;
    public bool IsCreditTab => !IsCompleted && SelectedMethod == PaymentType.CreditTab;

    public bool IsCashSelected => SelectedMethod == PaymentType.Cash;
    public bool IsEWalletSelected => SelectedMethod == PaymentType.EWallet;
    public bool IsCreditTabSelected => SelectedMethod == PaymentType.CreditTab;

    private int FinalTotalCents => _draft?.FinalTotalCents ?? 0;
    private int TenderedCents => _tendered.Cents ?? 0;

    public string AmountDueDisplay => Money.Format(FinalTotalCents);
    public string HeaderSummary => $"Total {AmountDueDisplay}";
    public bool HasDiscount => (_draft?.DiscountCents ?? 0) > 0;
    public string DiscountSummary => _draft is { DiscountCents: > 0 }
        ? $"Was {Money.Format(_draft.CalculatedTotalCents)}  (−{Money.Format(_draft.DiscountCents)})"
        : "";

    public string TenderedDisplay => $"₱{_tendered.Display}";
    public string ExactButtonText => $"Exact\n{AmountDueDisplay}";

    public bool HasSufficientCash =>
        CashMath.TryChangeCents(FinalTotalCents, TenderedCents, out _);

    public int ChangeCents =>
        CashMath.TryChangeCents(FinalTotalCents, TenderedCents, out var c) ? c : 0;

    public int ShortByCents =>
        CashMath.ShortByCents(FinalTotalCents, TenderedCents);

    public string ChangeCaption => HasSufficientCash ? "CHANGE DUE" : "STILL NEEDED";

    public string ChangeDisplay => HasSufficientCash
        ? Money.Format(ChangeCents)
        : $"Short {Money.Format(ShortByCents)}";

    public string CompleteButtonText => SelectedMethod switch
    {
        PaymentType.Cash => HasSufficientCash ? $"COMPLETE SALE" : $"SHORT {Money.Format(ShortByCents)}",
        PaymentType.EWallet => $"COMPLETE E-WALLET  {AmountDueDisplay}",
        PaymentType.CreditTab => HasCustomerName ? $"CHARGE TO TAB  ·  {AmountDueDisplay}" : "ENTER CUSTOMER NAME",
        _ => "COMPLETE SALE",
    };

    public bool HasCustomerName => !string.IsNullOrWhiteSpace(CustomerName);
    public bool IsNewCustomer => HasCustomerName && _selectedCustomer is null;
    public int ExistingBalanceCents => _selectedCustomer?.BalanceCents ?? 0;
    public int ProjectedBalanceCents => ExistingBalanceCents + FinalTotalCents;
    public string CreditBalanceCaption => _selectedCustomer is not null
        ? $"Existing tab: {Money.Format(ExistingBalanceCents)}"
        : (HasCustomerName ? "New regular buyer" : "Enter or pick a buyer");

    public string CreditProjectedDisplay => HasCustomerName
        ? $"New balance: {Money.Format(ProjectedBalanceCents)}"
        : "—";

    public string DoneTitle => CompletedSale is { } s ? $"Sale #{s.DailyNumber} Saved" : "Sale Saved";
    public bool DoneHasCashChange => CompletedSale is { PaymentType: PaymentType.Cash };
    public string DoneChangeDisplay => Money.Format(CompletedSale?.ChangeCents ?? 0);
    public string DoneSubtitle => CompletedSale switch
    {
        { PaymentType: PaymentType.Cash } s =>
            $"Paid {Money.Format(s.TenderedCents ?? 0)} for {Money.Format(s.FinalTotalCents)}",
        { PaymentType: PaymentType.EWallet } s =>
            $"Paid {Money.Format(s.FinalTotalCents)} via E-Wallet",
        { PaymentType: PaymentType.CreditTab } s =>
            $"Charged {Money.Format(s.FinalTotalCents)} to {s.CustomerName}'s tab",
        _ => "",
    };

    // Add Done credit balance display:
    public bool DoneIsCreditTab => CompletedSale is { PaymentType: PaymentType.CreditTab };
    public string DoneNewBalanceDisplay => Money.Format(CompletedSale?.NewBalanceCents ?? 0);

    public void Open(CheckoutDraft draft)
    {
        _draft = draft;
        _tendered.Clear();
        _tendered.MaxCents = 9_999_999;   
        SelectedMethod = PaymentType.Cash;
        LimitMessage = null;
        ErrorMessage = null;
        IsCompleted = false;
        CompletedSale = null;
        _selectedCustomer = null;
        CustomerName = "";
        CustomerPhone = "";
        _ = LoadCustomersAsync();
        Refresh();
    }

    private async Task LoadCustomersAsync()
    {
        _allCustomers = await customers.GetAllBalancesAsync();
        ApplyCustomerFilter();
        Refresh();
    }

    private void ApplyCustomerFilter()
    {
        var q = CustomerName.Trim();
        CustomerSuggestions.Clear();
        foreach (var c in _allCustomers.Where(c =>
            q.Length == 0 ||
            c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            (c.Phone?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)))
        {
            CustomerSuggestions.Add(c);
        }
    }

    [RelayCommand]
    private void PickCustomer(CustomerBalanceRow customer)
    {
        _selectedCustomer = customer;
        CustomerName = customer.Name;  
    }

    [RelayCommand]
    private void ClearCustomer()
    {
        _selectedCustomer = null;
        CustomerName = "";
        CustomerPhone = "";
    }

    [RelayCommand]
    private void SelectMethod(PaymentType method) => SelectedMethod = method;

    [RelayCommand]
    private void Exact()
    {
        if (FinalTotalCents <= 0) return;
        _tendered.Set(FinalTotalCents);
        LimitMessage = null;
        Refresh();
    }

    [RelayCommand]
    private void AddBill(string pesosText)
    {
        if (!int.TryParse(pesosText, out var pesos) || pesos <= 0) return;

        long next = (long)TenderedCents + (long)pesos * Money.MinorPerPeso;
        if (next > _tendered.MaxCents || !_tendered.Set((int)next))
            LimitMessage = $"Max cash tender is {Money.Format(_tendered.MaxCents)}.";
        else
            LimitMessage = null;

        Refresh();
    }

    [RelayCommand]
    private void ClearTendered()
    {
        _tendered.Clear();
        LimitMessage = null;
        Refresh();
    }

    [RelayCommand]
    private void Key(string key)
    {
        if (key.Length == 1 && _tendered.Press(key[0]))
            LimitMessage = null;
        else
            LimitMessage = $"Max {Money.Format(_tendered.MaxCents)}, up to 2 decimals.";
        Refresh();
    }

    [RelayCommand]
    private void Backspace()
    {
        _tendered.Backspace();
        LimitMessage = null;
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanCompleteSale))]
    private async Task CompleteSaleAsync()
    {
        if (_draft is null) return;

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var saved = await sales.CompleteSaleAsync(
                _draft,
                cart.Lines,
                SelectedMethod,
                tenderedCents: SelectedMethod == PaymentType.Cash ? TenderedCents : null,
                customerId: SelectedMethod == PaymentType.CreditTab ? _selectedCustomer?.CustomerId : null,
                customerName: SelectedMethod == PaymentType.CreditTab ? CustomerName : null,
                customerPhone: SelectedMethod == PaymentType.CreditTab && IsNewCustomer ? CustomerPhone : null);

            cart.Clear();
            CompletedSale = saved;
            IsCompleted = true;
            Refresh();
        }
        catch (SQLiteException ex) when (SaleRepository.IsDuplicatePhone(ex))
        {
            ErrorMessage = "That phone number is already used by another customer.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Could not save sale: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCompleteSale()
    {
        if (IsBusy || IsCompleted || _draft is null) return false;
        return SelectedMethod switch
        {
            PaymentType.Cash => HasSufficientCash,
            PaymentType.EWallet => true,
            PaymentType.CreditTab => HasCustomerName,   
            _ => false,
        };
    }

    [RelayCommand] private void GoBack() => BackRequested?.Invoke();
    [RelayCommand] private void Done() => CloseRequested?.Invoke();

    private static readonly string[] ComputedProps =
    [
        nameof(IsActive), nameof(IsCash), nameof(IsEWallet), nameof(IsCreditTab),
        nameof(IsCashSelected), nameof(IsEWalletSelected), nameof(IsCreditTabSelected),
        nameof(AmountDueDisplay), nameof(HeaderSummary), nameof(HasDiscount), nameof(DiscountSummary),
        nameof(TenderedDisplay), nameof(ExactButtonText),
        nameof(HasSufficientCash), nameof(ChangeCents), nameof(ShortByCents),
        nameof(ChangeCaption), nameof(ChangeDisplay), nameof(CompleteButtonText),
        nameof(DoneTitle), nameof(DoneHasCashChange), nameof(DoneChangeDisplay), nameof(DoneSubtitle),
        nameof(HasCustomerName), nameof(IsNewCustomer),
        nameof(CreditBalanceCaption), nameof(CreditProjectedDisplay),
        nameof(DoneIsCreditTab), nameof(DoneNewBalanceDisplay),
    ];

    private void Refresh()
    {
        foreach (var p in ComputedProps) OnPropertyChanged(p);
        CompleteSaleCommand.NotifyCanExecuteChanged();
    }
}
