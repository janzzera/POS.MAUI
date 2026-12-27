using System.Windows.Input;

namespace POS.Maui.Views;

public partial class NumericKeypad : ContentView
{
    public static readonly BindableProperty KeyCommandProperty =
        BindableProperty.Create(nameof(KeyCommand), typeof(ICommand), typeof(NumericKeypad));

    public static readonly BindableProperty BackspaceCommandProperty =
        BindableProperty.Create(nameof(BackspaceCommand), typeof(ICommand), typeof(NumericKeypad));

    public ICommand? KeyCommand
    {
        get => (ICommand?)GetValue(KeyCommandProperty);
        set => SetValue(KeyCommandProperty, value);
    }

    public ICommand? BackspaceCommand
    {
        get => (ICommand?)GetValue(BackspaceCommandProperty);
        set => SetValue(BackspaceCommandProperty, value);
    }

    public NumericKeypad()
	{
		InitializeComponent();
	}


}