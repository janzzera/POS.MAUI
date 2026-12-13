using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Maui.Data.Entities;
using POS.Maui.Data.Repositories;
using POS.Maui.Services;

namespace POS.Maui.ViewModels
{
    public sealed record ProduceRow(
    string Id, string Name, string PriceDisplay, Color TileColor, Color TileTextColor,
    string? ImagePath, bool IsAvailable, bool IsArchived)
    {
        public string Initial => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "?";
        public string StatusText => IsArchived ? "ARCHIVED" : IsAvailable ? "IN STOCK" : "SOLD OUT";
        public Color StatusColor => Color.FromArgb(IsArchived ? "#5E5E5E" : IsAvailable ? "#1B5E20" : "#B3261E");

        public static ProduceRow From(ProduceEntity e)
        {
            var c = Color.FromArgb(e.ColorHex);
            return new(e.Id, e.Name, Formatters.Price(e.PricePerUnitCents, e.UnitType),
                       c, TileColors.TextOn(c), e.ImagePath, e.IsAvailable, e.IsArchived);
        }
    }

    public partial class ProduceListViewModel(ProduceRepository repo) : ObservableObject
    {
        private List<ProduceRow> _all = [];

        public ObservableCollection<ProduceRow> Items { get; } = [];

        [ObservableProperty] private string searchText = "";

        [ObservableProperty, NotifyPropertyChangedFor(nameof(ArchivedToggleText))]
        private bool showArchived;

        public string ArchivedToggleText => ShowArchived ? "Hide archived" : "Show archived";

        partial void OnSearchTextChanged(string value) => ApplyFilter();

        [RelayCommand]
        private async Task LoadAsync()
        {
            var list = await repo.GetAllAsync(ShowArchived);
            _all = list.Select(ProduceRow.From).ToList();
            ApplyFilter();
        }

        [RelayCommand]
        private async Task ToggleArchivedAsync()
        {
            ShowArchived = !ShowArchived;
            await LoadAsync();
        }

        [RelayCommand]
        private Task AddAsync() => Shell.Current.GoToAsync(Routes.ProduceEdit);

        [RelayCommand]
        private Task EditAsync(ProduceRow row) =>
            Shell.Current.GoToAsync($"{Routes.ProduceEdit}?id={Uri.EscapeDataString(row.Id)}");

        private void ApplyFilter()
        {
            var q = SearchText.Trim();
            Items.Clear();
            foreach (var r in _all.Where(r => q.Length == 0 || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
                Items.Add(r);
        }
    }
}
