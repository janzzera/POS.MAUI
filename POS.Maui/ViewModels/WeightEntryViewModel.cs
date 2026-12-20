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

public partial class WeightEntryViewModel : ObservableObject
{
    private static readonly int[] PresetGrams = [250, 500, 1000, 2000];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const int MaxCount = 999;

    private readonly CartService _cart;
    private readonly WeightInputBuffer _buffer = new();
    private ProduceEntity? _produce;

    public WeightEntryViewModel(CartService cart) => _cart = cart;

    [ObservableProperty] private bool isOpen;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCountMode))]
    private bool isWeightMode;
    public bool IsCountMode => !IsWeightMode;

    [ObservableProperty] private string produceName = "";
    [ObservableProperty] private string unitPriceDisplay = "";
    [ObservableProperty] private Color badgeColor = Colors.Gray;
    [ObservableProperty] private IReadOnlyList<WeightPreset> presets = [];
    [ObservableProperty] private string? limitMessage;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(IncrementCommand), nameof(DecrementCommand))]
    private int count = 1;

    partial void OnCountChanged(int value) => Refresh();
    partial void OnLimitMessageChanged(string? value) => Refresh();

    public string InputDisplay => _buffer.Display;
    public bool IsGrams => _buffer.Unit == WeightUnit.Grams;
    public bool IsKilograms => !IsGrams;
    public string UnitLabel => IsGrams ? "g" : "kg";

    public string HintText => LimitMessage ?? (_buffer.Grams is int g
        ? (IsGrams ? $"= {(g / 1000m).ToString("0.###", Inv)} kg" : $"= {g.ToString("#,0", Inv)} g")
        : "Type grams (750) or kilos (0.75)");
    public bool HintIsWarning => LimitMessage is not null;

    public int? QuantityMilli => IsWeightMode ? _buffer.Grams : Count * 1000;

    private int? LineTotalCents =>
        _produce is not null && QuantityMilli is int q &&
        PriceMath.TryLineTotalCents(_produce.PricePerUnitCents, q, out var t) ? t : null;

    public string LineTotalDisplay => Money.Format(LineTotalCents ?? 0);
    public bool CanAdd => LineTotalCents is not null;
    public string AddButtonText => CanAdd ? $"ADD   {LineTotalDisplay}" : "ADD";

    public string CountUnitLabel => _produce?.UnitType == UnitType.Bundle
        ? (Count == 1 ? "bundle" : "bundles")
        : (Count == 1 ? "piece" : "pieces");

    public void Open(ProduceEntity p)
    {
        _produce = p;
        _buffer.Clear();
        LimitMessage = null;
        Count = 1;

        ProduceName = p.Name;
        UnitPriceDisplay = Formatters.Price(p.PricePerUnitCents, p.UnitType);
        BadgeColor = Color.FromArgb(p.ColorHex);
        IsWeightMode = p.UnitType == UnitType.Kg;

        Presets = IsWeightMode
            ? PresetGrams.Select(g => new WeightPreset(
                  g,
                  Formatters.Quantity(g, UnitType.Kg),
                  PriceMath.TryLineTotalCents(p.PricePerUnitCents, g, out var t) ? Money.Format(t) : "—"))
              .ToList()
            : [];

        Refresh();
        IsOpen = true;
    }

    [RelayCommand]
    private void Key(string key)
    {
        LimitMessage = key.Length == 1 && _buffer.Press(key[0])
            ? null
            : $"Not allowed: max {WeightInputBuffer.MaxGrams / 1000} kg, up to 3 decimals.";
        Refresh();
    }

    [RelayCommand]
    private void Backspace() { _buffer.Backspace(); LimitMessage = null; Refresh(); }

    [RelayCommand]
    private void ClearInput() { _buffer.Clear(); LimitMessage = null; Refresh(); }

    [RelayCommand]
    private void SetUnit(WeightUnit unit)
    {
        LimitMessage = _buffer.SetUnit(unit) ? null : $"That's over {WeightInputBuffer.MaxGrams / 1000} kg.";
        Refresh();
    }

    [RelayCommand]
    private void Preset(WeightPreset preset) => Commit(preset.Grams);


    [RelayCommand(CanExecute = nameof(CanIncrement))]
    private void Increment() => Count++;

    [RelayCommand(CanExecute = nameof(CanDecrement))]
    private void Decrement() => Count--;

    private bool CanIncrement() => Count < MaxCount;
    private bool CanDecrement() => Count > 1;


    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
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
        nameof(HintText), nameof(HintIsWarning), nameof(LineTotalDisplay),
        nameof(CanAdd), nameof(AddButtonText), nameof(CountUnitLabel),
    ];

    private void Refresh()
    {
        foreach (var p in ComputedProps) OnPropertyChanged(p);
        AddCommand.NotifyCanExecuteChanged();
    }
}