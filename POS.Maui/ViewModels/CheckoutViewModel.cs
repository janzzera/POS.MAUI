using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Services;
using POS.Maui.Services.Checkout;

namespace POS.Maui.ViewModels
{
    public partial class RoundOption : ObservableObject
    {
        public required int StepPesos { get; init; }
        public required string Title { get; init; }
        public required bool IsAvailable { get; init; }
        public required int FinalCents { get; init; }
        public required int DiscountCents { get; init; }
        public required string UnavailableReason { get; init; }

        public string ButtonText => IsAvailable
            ? $"{Title}\n{Money.Format(FinalCents)}  (−{Money.Format(DiscountCents)})"
            : $"{Title}\n{UnavailableReason}";

        [ObservableProperty] private bool isSelected;
    }
    public partial class CheckoutViewModel : ObservableObject
    {
        private static readonly (int Step, string Title)[] RoundSteps =
        [
            (1,  "Drop centavos"),
            (5,  "Round to ₱5"),
            (10, "Round to ₱10"),
        ];
        private const int BigDiscountPercent = 20;

        private readonly AmountInputBuffer _manual = new();
        private RoundOption? _selectedRound;

        [ObservableProperty] private bool isOpen;
        [ObservableProperty] private int calculatedTotalCents;
        [ObservableProperty] private string itemCountText = "";
        [ObservableProperty] private string? limitMessage;

        [ObservableProperty, NotifyPropertyChangedFor(nameof(IsPriceMode))]
        private bool isAmountOffMode;
        public bool IsPriceMode => !IsAmountOffMode;

        public ObservableCollection<RoundOption> RoundOptions { get; } = [];

        partial void OnLimitMessageChanged(string? value) => Refresh();

        private int? ManualDiscountCents => _manual.Cents is not int v ? null
            : IsAmountOffMode ? v
            : CalculatedTotalCents - v;

        public int DiscountCents => _selectedRound?.DiscountCents ?? Math.Max(0, ManualDiscountCents ?? 0);

        public DiscountType DiscountType =>
            _selectedRound is not null ? DiscountType.RoundDown
            : DiscountCents > 0 ? DiscountType.Haggle
            : DiscountType.None;

        public int FinalTotalCents => CalculatedTotalCents - DiscountCents;

        public string CalculatedDisplay => Money.Format(CalculatedTotalCents);
        public bool HasDiscount => DiscountCents > 0;
        public string DiscountDisplay => $"−{Money.Format(DiscountCents)}";
        public string FinalDisplay => Money.Format(FinalTotalCents);
        public string PayButtonText => $"PAY   {FinalDisplay}";

        public string DiscountLabel => DiscountType switch
        {
            DiscountType.RoundDown => _selectedRound!.Title,
            DiscountType.Haggle => $"Haggled ({DiscountMath.PercentOf(DiscountCents, CalculatedTotalCents)}% off)",
            _ => "No discount",
        };

        public string ManualDisplay => $"₱{_manual.Display}";
        public string ManualCaption => IsAmountOffMode ? "Amount off" : "Customer pays (haggled)";

        public bool IsBigDiscount => DiscountMath.PercentOf(DiscountCents, CalculatedTotalCents) > BigDiscountPercent;

        public string HintText => LimitMessage
            ?? (IsBigDiscount ? $"Big discount: {DiscountMath.PercentOf(DiscountCents, CalculatedTotalCents)}% off. Double-check."
            : IsAmountOffMode ? "Type how much to take off, e.g. 10"
            : "Type the agreed price, e.g. 130");

        public bool HintIsWarning => LimitMessage is not null || IsBigDiscount;

        public PaymentViewModel Payment { get; }

        [ObservableProperty, NotifyPropertyChangedFor(nameof(IsReviewStep))]
        private bool isPaymentStep;
        public bool IsReviewStep => !IsPaymentStep;

        public CheckoutViewModel(PaymentViewModel payment)
        {
            Payment = payment;
            Payment.BackRequested = () => IsPaymentStep = false;
            Payment.CloseRequested = () => IsOpen = false;
        }

        public void Open(int calculatedTotalCents, string itemCountText)
        {
            if (calculatedTotalCents <= 0) return;

            CalculatedTotalCents = calculatedTotalCents;
            ItemCountText = itemCountText;
            IsAmountOffMode = false;
            LimitMessage = null;
            _selectedRound = null;
            _manual.Clear();
            _manual.MaxCents = calculatedTotalCents;         

            RoundOptions.Clear();
            foreach (var (step, title) in RoundSteps)
            {
                var ok = DiscountMath.TryRoundDown(calculatedTotalCents, step, out var final);
                RoundOptions.Add(new RoundOption
                {
                    StepPesos = step,
                    Title = title,
                    IsAvailable = ok,
                    FinalCents = final,
                    DiscountCents = calculatedTotalCents - final,
                    UnavailableReason = calculatedTotalCents < step * Money.MinorPerPeso ? "Total too small" : "Already round",
                });
            }

            Refresh();
            IsPaymentStep = false;
            IsOpen = true;
        }

        [RelayCommand(CanExecute = nameof(CanApplyRound))]
        private void ApplyRound(RoundOption option)
        {
            _selectedRound = ReferenceEquals(_selectedRound, option) ? null : option;
            _manual.Clear();                                    
            LimitMessage = null;
            Refresh();
        }

        private static bool CanApplyRound(RoundOption? option) => option?.IsAvailable == true;

        [RelayCommand]
        private void ClearDiscount()
        {
            _selectedRound = null;
            _manual.Clear();
            LimitMessage = null;
            Refresh();
        }

        [RelayCommand] private void SelectPriceMode() => SwitchManualMode(amountOff: false);
        [RelayCommand] private void SelectAmountOffMode() => SwitchManualMode(amountOff: true);

        private void SwitchManualMode(bool amountOff)
        {
            if (IsAmountOffMode == amountOff) return;

            var discount = _selectedRound is null ? ManualDiscountCents : null;  
            IsAmountOffMode = amountOff;
            _manual.Clear();
            _manual.MaxCents = amountOff ? CalculatedTotalCents - 1 : CalculatedTotalCents;  
            if (discount is int d && d > 0)
                _manual.Set(amountOff ? d : CalculatedTotalCents - d);

            LimitMessage = null;
            Refresh();
        }

        [RelayCommand]
        private void Key(string key)
        {
            if (key.Length == 1 && _manual.Press(key[0]))
            {
                _selectedRound = null;                        
                LimitMessage = null;
            }
            else
            {
                LimitMessage = IsAmountOffMode
                    ? $"Max {Money.Format(CalculatedTotalCents - 1)} off, up to 2 decimals."
                    : $"Can't be more than the total {CalculatedDisplay}.";
            }
            Refresh();
        }

        [RelayCommand]
        private void Backspace()
        {
            _manual.Backspace();
            LimitMessage = null;
            Refresh();
        }

        [RelayCommand]
        private void Cancel()
        {
            if (IsPaymentStep && !Payment.IsCompleted)
            {
                IsPaymentStep = false;   
                return;
            }
            IsOpen = false;
        } 

        [RelayCommand]
        private void Pay()
        {
            var draft = CheckoutDraft.Create(CalculatedTotalCents, DiscountCents, DiscountType);
            Payment.Open(draft);
            IsPaymentStep = true;
        }

        private static readonly string[] ComputedProps =
        [
            nameof(DiscountCents), nameof(DiscountType), nameof(FinalTotalCents),
            nameof(CalculatedDisplay), nameof(HasDiscount), nameof(DiscountDisplay), nameof(FinalDisplay),
            nameof(PayButtonText), nameof(DiscountLabel), nameof(ManualDisplay), nameof(ManualCaption),
            nameof(IsBigDiscount), nameof(HintText), nameof(HintIsWarning),
        ];

        private void Refresh()
        {
            foreach (var o in RoundOptions) o.IsSelected = ReferenceEquals(o, _selectedRound);
            foreach (var p in ComputedProps) OnPropertyChanged(p);
        }
    }
}
