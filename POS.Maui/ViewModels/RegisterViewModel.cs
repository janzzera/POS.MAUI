using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Data.Repositories;
using POS.Maui.Services;
using POS.Maui.Services.Cart;

namespace POS.Maui.ViewModels;

public sealed record RegisterTile(ProduceEntity Produce)
{
    public string Name => Produce.Name;
    public string PriceDisplay => Formatters.Price(Produce.PricePerUnitCents, Produce.UnitType);
    public string Initial => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "?";
    public string? ImagePath => Produce.ImagePath;
    public Color BadgeColor { get; } = Color.FromArgb(Produce.ColorHex);
    public Color BadgeTextColor => TileColors.TextOn(BadgeColor);
}

public partial class RegisterViewModel : ObservableObject
{
    private readonly ProduceRepository _repo;
    private List<RegisterTile> _all = [];

    public CartService Cart { get; }
    public ObservableCollection<RegisterTile> Tiles { get; } = [];
    public WeightEntryViewModel Entry { get; }

    public RegisterViewModel(ProduceRepository repo, CartService cart, WeightEntryViewModel entry)
    {
        _repo = repo;
        Cart = cart;
        Entry = entry;
        // Re-evaluate button states whenever the cart changes
        Cart.PropertyChanged += OnCartChanged;
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSearch))]
    private string searchText = "";

    public bool HasSearch => !string.IsNullOrWhiteSpace(SearchText);

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task LoadAsync()
    {
        var list = await _repo.GetAllAsync();                 // non-archived, ordered by SortOrder
        _all = list.Where(p => p.IsAvailable)               
                   .Select(p => new RegisterTile(p))
                   .ToList();
        ApplyFilter();
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    /// TEMPORARY (2.1): adds 1 unit. Task 2.2 replaces this with "open weight numpad for this tile".
    [RelayCommand]
    private void SelectTile(RegisterTile tile) =>
        Entry.Open(tile.Produce);

    [RelayCommand]
    private void RemoveLine(CartLine line) => Cart.Remove(line);

    [RelayCommand(CanExecute = nameof(CanUseCart))]
    private async Task ClearCartAsync()
    {
        if (await Shell.Current.DisplayAlert("Clear cart?",
                $"Remove all {Cart.ItemCountText} ({Cart.SubtotalDisplay})?", "Clear", "Keep"))
            Cart.Clear();
    }

    [RelayCommand(CanExecute = nameof(CanUseCart))]
    private Task CheckoutAsync() =>
        // Placeholder until Sprint 3 (round-down, cash buttons, utang)
        Shell.Current.DisplayAlert("Checkout", $"Total {Cart.SubtotalDisplay}. Checkout screen comes in Sprint 3.", "OK");

    private bool CanUseCart() => Cart.HasItems;

    private void OnCartChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CartService.HasItems)) return;
        ClearCartCommand.NotifyCanExecuteChanged();
        CheckoutCommand.NotifyCanExecuteChanged();
    }

    private void ApplyFilter()
    {
        var q = SearchText.Trim();
        Tiles.Clear();
        foreach (var t in _all.Where(t => q.Length == 0 || t.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
            Tiles.Add(t);
    }
}