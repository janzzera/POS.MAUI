using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Data.Repositories;
using POS.Maui.Services;
using SQLite;
using System.Collections.ObjectModel;

namespace POS.Maui.ViewModels;

public sealed record ColorSwatch(string Hex)
{
    public Color Color { get; } = Color.FromArgb(Hex);
}

public partial class ProduceEditViewModel : ObservableObject, IQueryAttributable
{
    private readonly ProduceRepository _repo;
    private ProduceEntity? _original;
    private string? _pendingId;
    private bool _initialized;
    private string _cleanSnapshot = "";

    public ObservableCollection<ColorSwatch> Swatches { get; } = [];

    public ProduceEditViewModel(ProduceRepository repo)
    {
        _repo = repo;
        foreach (var hex in TileColors.Palette) Swatches.Add(new ColorSwatch(hex));
        SelectedSwatch = Swatches[0];
    }

    // ───────── Form fields ─────────

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title), nameof(CanArchive))]
    private bool isNew = true;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PreviewName))]
    private string name = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsKg), nameof(IsPiece), nameof(IsBundle),
                                                  nameof(PriceCaption), nameof(PreviewPrice))]
    private UnitType unitType = UnitType.Kg;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PreviewPrice), nameof(CostWarning))]
    private string priceText = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CostWarning))]
    private string costText = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PreviewColor), nameof(PreviewTextColor))]
    private ColorSwatch? selectedSwatch;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasPhoto))]
    private string? imagePath;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(AvailabilityText))]
    private bool isAvailable = true;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanArchive))]
    private bool isArchived;

    // ───────── Validation messages (null = hidden) ─────────

    [ObservableProperty] private string? nameError;
    [ObservableProperty] private string? priceError;
    [ObservableProperty] private string? costError;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool isBusy;

    // ───────── Computed ─────────

    public string Title => IsNew ? "Add Item" : $"Edit {_original?.Name}";
    public bool IsKg => UnitType == UnitType.Kg;
    public bool IsPiece => UnitType == UnitType.Piece;
    public bool IsBundle => UnitType == UnitType.Bundle;
    public string PriceCaption => $"Selling price per {Formatters.UnitName(UnitType)} (₱)";
    public string PreviewName => string.IsNullOrWhiteSpace(Name) ? "Item name" : Name.Trim();
    public string PreviewPrice => Money.TryParse(PriceText, out var p)
        ? Formatters.Price(p, UnitType)
        : $"₱— / {Formatters.UnitShort(UnitType)}";
    public Color PreviewColor => SelectedSwatch?.Color ?? Colors.Gray;
    public Color PreviewTextColor => TileColors.TextOn(PreviewColor);
    public bool HasPhoto => !string.IsNullOrEmpty(ImagePath);
    public bool CanArchive => !IsNew && !IsArchived;
    public string AvailabilityText => IsAvailable ? "IN STOCK  (tap to mark sold out)" : "SOLD OUT  (tap to mark in stock)";

    public string? CostWarning =>
        Money.TryParse(PriceText, out var p) && Money.TryParse(CostText, out var c) && c > p
            ? "⚠ Cost is higher than the selling price. You'd lose money on every sale."
            : null;

    // ───────── Loading ─────────

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var v)) _pendingId = v as string;
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;

        if (_pendingId is not null && await _repo.GetByIdAsync(_pendingId) is { } e)
        {
            _original = e;
            IsNew = false;
            Name = e.Name;
            UnitType = e.UnitType;
            PriceText = Money.ToInput(e.PricePerUnitCents);
            CostText = e.CostPerUnitCents is int c ? Money.ToInput(c) : "";
            ImagePath = e.ImagePath;
            IsAvailable = e.IsAvailable;
            IsArchived = e.IsArchived;

            var swatch = Swatches.FirstOrDefault(s => s.Hex.Equals(e.ColorHex, StringComparison.OrdinalIgnoreCase));
            if (swatch is null) { swatch = new ColorSwatch(e.ColorHex); Swatches.Insert(0, swatch); }
            SelectedSwatch = swatch;
            OnPropertyChanged(nameof(Title));
        }

        _cleanSnapshot = Snapshot();
    }

    // ───────── Commands ─────────

    [RelayCommand]
    private void SelectUnit(UnitType unit) => UnitType = unit;

    [RelayCommand]
    private void ToggleAvailable() => IsAvailable = !IsAvailable;

    [RelayCommand] private Task TakePhotoAsync() => AcquirePhotoAsync(useCamera: true);
    [RelayCommand] private Task ChoosePhotoAsync() => AcquirePhotoAsync(useCamera: false);

    [RelayCommand]
    private void RemovePhoto()
    {
        DeleteIfUnsaved(ImagePath);
        ImagePath = null;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (!Validate(out var price, out var cost)) return;

        IsBusy = true;
        try
        {
            var trimmed = Name.Trim();
            if (await _repo.NameExistsAsync(trimmed, _original?.Id))
            {
                NameError = $"“{trimmed}” is already in your catalog.";
                return;
            }

            await _repo.SaveAsync(new ProduceEntity
            {
                Id = _original?.Id ?? "",
                Name = trimmed,
                UnitType = UnitType,
                PricePerUnitCents = price,
                CostPerUnitCents = cost,
                ColorHex = SelectedSwatch?.Hex ?? TileColors.Palette[0],
                ImagePath = ImagePath,
                IsAvailable = IsAvailable,
            });

            // Old photo replaced or removed → clean it up only after the save succeeded
            if (_original?.ImagePath is { } old && old != ImagePath) PhotoStore.DeleteIfOwned(old);

            _cleanSnapshot = Snapshot();
            await Shell.Current.GoToAsync("..");
        }
        catch (SQLiteException ex) when (ProduceRepository.IsDuplicateName(ex))
        {
            NameError = $"“{Name.Trim()}” is already in your catalog.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSave() => !IsBusy;

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (Snapshot() != _cleanSnapshot &&
            !await Shell.Current.DisplayAlert("Discard changes?", "Your changes will be lost.", "Discard", "Keep editing"))
            return;

        DeleteIfUnsaved(ImagePath);
        _cleanSnapshot = Snapshot();
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task ArchiveAsync()
    {
        if (_original is null) return;
        if (!await Shell.Current.DisplayAlert($"Archive {_original.Name}?",
                "It disappears from the register and price board. Past sales are kept. You can restore it later.",
                "Archive", "Cancel")) return;

        await _repo.SetArchivedAsync(_original.Id, true);
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task RestoreAsync()
    {
        if (_original is null) return;
        try
        {
            await _repo.SetArchivedAsync(_original.Id, false);
            IsArchived = false;
        }
        catch (SQLiteException ex) when (ProduceRepository.IsDuplicateName(ex))
        {
            await Shell.Current.DisplayAlert("Can't restore",
                $"An active item named “{_original.Name}” already exists. Rename one of them first.", "OK");
        }
    }

    // ───────── Helpers ─────────

    private bool Validate(out int price, out int? cost)
    {
        NameError = PriceError = CostError = null;
        cost = null;

        var n = Name.Trim();
        if (n.Length == 0) NameError = "Enter a name.";
        else if (n.Length > 40) NameError = "Keep the name under 40 characters.";

        if (!Money.TryParse(PriceText, out price) || price == 0)
            PriceError = "Enter a price, e.g. 120 or 120.50.";

        if (!string.IsNullOrWhiteSpace(CostText))
        {
            if (Money.TryParse(CostText, out var c)) cost = c;
            else CostError = "Enter a valid cost, or leave it blank.";
        }

        return NameError is null && PriceError is null && CostError is null;
    }

    private async Task AcquirePhotoAsync(bool useCamera)
    {
        try
        {
            var path = await PhotoStore.AcquireAsync(useCamera);
            if (path is null) return;          // user cancelled
            DeleteIfUnsaved(ImagePath);        // replacing a photo picked earlier in this session
            ImagePath = path;
        }
        catch (Exception ex) when (ex is PermissionException or FeatureNotSupportedException)
        {
            await Shell.Current.DisplayAlert("Photo unavailable", ex.Message, "OK");
        }
    }

    /// Deletes a photo picked during this session (never the saved one).
    private void DeleteIfUnsaved(string? path)
    {
        if (path is not null && path != _original?.ImagePath) PhotoStore.DeleteIfOwned(path);
    }

    private string Snapshot() =>
        $"{Name.Trim()}|{UnitType}|{PriceText.Trim()}|{CostText.Trim()}|{SelectedSwatch?.Hex}|{ImagePath}|{IsAvailable}";
}