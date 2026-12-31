using POS.Maui.ViewModels;

namespace POS.Maui.Pages;

public partial class EndOfDayPage : ContentPage
{
    private readonly EndOfDayViewModel _vm;

    public EndOfDayPage(EndOfDayViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}

