using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Maui.Services.Cart
{
    public sealed class CartService : ObservableObject
    {
        public ObservableCollection<CartLine> Lines { get; } = [];

        public CartService()
        {
            Lines.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(ItemCount));
                OnPropertyChanged(nameof(ItemCountText));
                OnPropertyChanged(nameof(HasItems));
                OnPropertyChanged(nameof(SubtotalCents));
                OnPropertyChanged(nameof(SubtotalDisplay));
            };
        }

        public int ItemCount => Lines.Count;
        public string ItemCountText => ItemCount == 1 ? "1 item" : $"{ItemCount} items";
        public bool HasItems => Lines.Count > 0;
        public int SubtotalCents => Lines.Sum(l => l.LineTotalCents);
        public string SubtotalDisplay => Money.Format(SubtotalCents);

        public void Add(CartLine line) => Lines.Add(line);
        public void Remove(CartLine line) => Lines.Remove(line);
        public void Clear() => Lines.Clear();
    }
}
