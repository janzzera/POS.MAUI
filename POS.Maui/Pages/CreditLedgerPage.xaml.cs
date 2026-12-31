using POS.Maui.ViewModels;

namespace POS.Maui.Pages;

public partial class CreditLedgerPage : ContentPage
{
    private readonly CreditLedgerViewModel _vm;

    public CreditLedgerPage(CreditLedgerViewModel vm)
	{
		InitializeComponent();
		BindingContext = _vm = vm;
	}

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }

    protected override bool OnBackButtonPressed()
    {
        if (_vm.IsPaymentOpen)
        {
            _vm.ClosePaymentCommand.Execute(null);
            return true;
        }
        return base.OnBackButtonPressed();
    }
}