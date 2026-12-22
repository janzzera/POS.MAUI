using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Services;
using POS.Maui.Services.Cart;
using System.Diagnostics.Metrics;
using System.Globalization;

namespace POS.Maui.ViewModels;

public sealed record WeightPreset(int Grams, string Label, string PriceDisplay)
{
    public string ButtonText => $"{Label}\n{PriceDisplay}";
}

public sealed record AmountPreset(int Cents, string Label, string TargetDisplay)
{
    public string ButtonText => $"{Label}\n{TargetDisplay}";
}

public partial class WeightEntryViewModel : ObservableObject
{
    private static readonly int[] PresetGrams = [250, 500, 1000, 2000];
    private static readonly int[] PresetAmountCents = [1000, 2000, 5000, 10000];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const int MaxCount = 999;

    private readonly CartService _cart;
    private readonly WeightInputBuffer _buffer = new();
    private readonly AmountInputBuffer _amount = new();
    private ProduceEntity? _produce;

    public WeightEntryViewModel(CartService cart) => _cart = cart;

    [ObservableProperty] private bool isOpen;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCountMode), nameof(WeightTabVisible), nameof(AmountTabVisible))]
    private bool isWeightMode;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsWeightTab), nameof(WeightTabVisible), nameof(AmountTabVisible))]
    private bool isAmountTab;
    public bool IsCountMode => !IsWeightMode;
    public bool IsWeightTab => !IsAmountTab;
    public bool WeightTabVisible => IsWeightMode && !IsAmountTab;
    public bool AmountTabVisible => IsWeightMode && IsAmountTab;

    [ObservableProperty] private string produceName = "";
    [ObservableProperty] private string unitPriceDisplay = "";
    [ObservableProperty] private Color badgeColor = Colors.Gray;
    [ObservableProperty] private IReadOnlyList<WeightPreset> presets = [];
    [ObservableProperty] private IReadOnlyList<AmountPreset> amountPresets = [];
    [ObservableProperty] private string? limitMessage;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(IncrementCommand), nameof(DecrementCommand))]
    private int count = 1;

    partial void OnCountChanged(int value) => Refresh();
    partial void OnLimitMessageChanged(string? value) => Refresh();
    partial void OnIsAmountTabChanged(bool value) => Refresh();

    public string InputDisplay => _buffer.Display;
    public bool IsGrams => _buffer.Unit == WeightUnit.Grams;
    public bool IsKilograms => !IsGrams;
    public string UnitLabel => IsGrams ? "g" : "kg";

    public string AmountDisplay => $"₱{_amount.Display}";
    private int? TargetGrams =>
        _produce is not null && _amount.Cents is int c &&
        PriceMath.TryQuantityMilliForAmount(c, _produce.PricePerUnitCents, out var g) ? g : null;
    public string TargetDisplay => TargetGrams is int g ? FormatTarget(g) : "— g";
    public string AmountNote => _amount.Cents is int c
        ? $"Customer pays exactly {Money.Format(c)}."
        : "Weight is rounded to the nearest gram.";
    private static string FormatTarget(int g) =>
        g < 1000 ? $"{g} g" : $"{(g / 1000m).ToString("0.000", Inv)} kg";

    public string HintText => LimitMessage ?? 
        (AmountTabVisible ? AmountHint() : WeightHint());
    public bool HintIsWarning => LimitMessage is not null || 
        (AmountTabVisible && _amount.Cents is not null && TargetGrams is null);
    private string WeightHint() => _buffer.Grams is int g
        ? (IsGrams ? KgText(g) : GramText(g))
        : "Type grams (750) or kilos (0.75)";
    private string AmountHint() =>
        _amount.Cents is null ? "Type the amount, e.g. 30 or 47.50"
        : TargetGrams is int g ? (g < 1000 ? KgText(g) : GramText(g))
        : "Too small to weigh. Raise the amount.";
    private static string KgText(int g) => $"= {(g / 1000m).ToString("0.###", Inv)} kg";
    private static string GramText(int g) => $"= {g.ToString("#,0", Inv)} g";

    public int? QuantityMilli =>
        !IsWeightMode ? Count * 1000
        : IsAmountTab ? TargetGrams
        : _buffer.Grams;

    private int? LineTotalCents
    {
        get
        {
            if (_produce is null || QuantityMilli is not int q) return null;
            if (AmountTabVisible) return _amount.Cents; 
            return PriceMath.TryLineTotalCents(_produce.PricePerUnitCents, q, out var t) ? t : null;
        }
    }

    public string LineTotalDisplay => Money.Format(LineTotalCents ?? 0);
    public bool CanAdd => LineTotalCents is not null;
    public string AddButtonText =>
        !CanAdd ? "ADD"
        : AmountTabVisible ? $"ADD   {TargetDisplay} · {LineTotalDisplay}"
        : $"ADD   {LineTotalDisplay}";

    public string CountUnitLabel => _produce?.UnitType == UnitType.Bundle
        ? (Count == 1 ? "bundle" : "bundles")
        : (Count == 1 ? "piece" : "pieces");

    public void Open(ProduceEntity p)
    {
        _produce = p;
        _buffer.Clear();
        _amount.Clear();
        LimitMessage = null;
        Count = 1;
        IsAmountTab = false;

        ProduceName = p.Name;
        UnitPriceDisplay = Formatters.Price(p.PricePerUnitCents, p.UnitType);
        BadgeColor = Color.FromArgb(p.ColorHex);
        IsWeightMode = p.UnitType == UnitType.Kg;

        _amount.MaxCents = (int)Math.Min(int.MaxValue,
            (long)p.PricePerUnitCents * WeightInputBuffer.MaxGrams / 1000);

        Presets = IsWeightMode
            ? PresetGrams.Select(g => new WeightPreset(
                  g,
                  Formatters.Quantity(g, UnitType.Kg),
                  PriceMath.TryLineTotalCents(p.PricePerUnitCents, g, out var t) ? Money.Format(t) : "—"))
              .ToList()
            : [];

        AmountPresets = IsWeightMode
            ? PresetAmountCents.Where(c => c <= _amount.MaxCents).Select(c => new AmountPreset(
                  c,
                  $"₱{c / 100}",
                  PriceMath.TryQuantityMilliForAmount(c, p.PricePerUnitCents, out var g) ? FormatTarget(g) : "—"))
              .ToList()
            : [];

        Refresh();
        IsOpen = true;
    }

    [RelayCommand]
    private void SelectWeightTab() { LimitMessage = null; IsAmountTab = false; }

    [RelayCommand]
    private void SelectAmountTab() { LimitMessage = null; IsAmountTab = true; }

    [RelayCommand]
    private void Key(string key)
    {
        var ok = key.Length == 1 && (AmountTabVisible ? _amount.Press(key[0]) : _buffer.Press(key[0]));
        LimitMessage = ok
            ? null
            : AmountTabVisible
                ? $"Not allowed: max {Money.Format(_amount.MaxCents)} (50 kg), up to 2 decimals."
                : $"Not allowed: max {WeightInputBuffer.MaxGrams / 1000} kg, up to 3 decimals.";
        Refresh();
    }

    [RelayCommand]
    private void Backspace() 
    { 
        if (AmountTabVisible)
            _amount.Backspace();
        else 
            _buffer.Backspace(); 
        LimitMessage = null; 
        Refresh(); 
    }

    [RelayCommand]
    private void ClearInput() 
    {
        if (AmountTabVisible)
            _amount.Clear();
        else
            _buffer.Clear(); 
        LimitMessage = null; 
        Refresh(); 
    }

    [RelayCommand]
    private void SetUnit(WeightUnit unit)
    {
        LimitMessage = _buffer.SetUnit(unit) ? null : $"That's over {WeightInputBuffer.MaxGrams / 1000} kg.";
        Refresh();
    }

    [RelayCommand]
    private void Preset(WeightPreset preset) => Commit(preset.Grams);

    [RelayCommand]
    private void PickAmount(AmountPreset preset)
    {
        LimitMessage = _amount.Set(preset.Cents) ? null : $"Max {Money.Format(_amount.MaxCents)} (50 kg).";
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanIncrement))]
    private void Increment() => Count++;

    [RelayCommand(CanExecute = nameof(CanDecrement))]
    private void Decrement() => Count--;

    private bool CanIncrement() => Count < MaxCount;
    private bool CanDecrement() => Count > 1;


    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        if (_produce is null) return;

        if (AmountTabVisible)
        {
            if (_amount.Cents is int cents && TargetGrams is not null)
            {
                _cart.Add(CartLine.ByAmount(_produce, cents));        
                IsOpen = false;
            }
            return;
        }

        if (QuantityMilli is int q) Commit(q);
    }

    [RelayCommand]
    private void Cancel() => IsOpen = false;

    private void Commit(int quantityMilli)
    {
        if (_produce is null) return;
        if (!PriceMath.TryLineTotalCents(_produce.PricePerUnitCents, quantityMilli, out _)) return;

        _cart.Add(CartLine.ByQuantity(_produce, quantityMilli));
        IsOpen = false;
    }

    private static readonly string[] ComputedProps =
    [
        nameof(InputDisplay), nameof(IsGrams), nameof(IsKilograms), nameof(UnitLabel),
        nameof(AmountDisplay), nameof(TargetDisplay), nameof(AmountNote),
        nameof(HintText), nameof(HintIsWarning), nameof(LineTotalDisplay),
        nameof(CanAdd), nameof(AddButtonText), nameof(CountUnitLabel),
    ];

    private void Refresh()
    {
        foreach (var p in ComputedProps) OnPropertyChanged(p);
        AddCommand.NotifyCanExecuteChanged();
    }
}