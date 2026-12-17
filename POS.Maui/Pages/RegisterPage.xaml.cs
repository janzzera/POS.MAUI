using System.Collections.Specialized;
using POS.Maui.Services.Cart;
using POS.Maui.ViewModels;

namespace POS.Maui.Pages;

public partial class RegisterPage : ContentPage
{
    private const double MinTileWidth = 170;

    private readonly RegisterViewModel _vm;

    public RegisterPage(RegisterViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _vm.Cart.Lines.CollectionChanged += OnCartLinesChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }

    /// so tiles never get too small to hit
    private void OnGridSizeChanged(object? sender, EventArgs e)
    {
        if (ProduceGrid.ItemsLayout is not GridItemsLayout grid || ProduceGrid.Width <= 0) return;
        var span = Math.Max(2, (int)(ProduceGrid.Width / MinTileWidth));
        if (grid.Span != span) grid.Span = span;
    }

    /// Quick "press" animation.
    private async void OnTileTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not VisualElement tile) return;
        await tile.ScaleTo(0.94, 60, Easing.CubicOut);
        await tile.ScaleTo(1.0, 80, Easing.CubicIn);
    }

    private void OnCartLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || e.NewItems?[0] is not CartLine line) return;
        // Dispatch so the CollectionView has created the new row before scrolling
        Dispatcher.Dispatch(() => CartList.ScrollTo(line, position: ScrollToPosition.End, animate: true));
    }
}