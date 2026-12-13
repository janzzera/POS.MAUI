using POS.Maui.ViewModels;

namespace POS.Maui.Pages;

public partial class ProduceListPage : ContentPage
{
	private readonly ProduceListViewModel _vm;
	public ProduceListPage(ProduceListViewModel vm)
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