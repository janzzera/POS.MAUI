using POS.Maui.ViewModels;

namespace POS.Maui.Pages;

public partial class ProduceEditPage : ContentPage
{
	private readonly ProduceEditViewModel _vm;
	public ProduceEditPage(ProduceEditViewModel vm)
	{
		InitializeComponent();
		BindingContext = _vm = vm;
	}
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitializeAsync(); // runs once; query attributes are already applied by Shell
    }

    // Android hardware/gesture back → same discard guard
    protected override bool OnBackButtonPressed()
    {
        _vm.CancelCommand.Execute(null);
        return true;
    }
}