namespace POS.Maui
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            UserAppTheme = AppTheme.Light;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new AppShell());
#if IOS
            window.Activated += (_, _) => DeviceDisplay.Current.KeepScreenOn = true;
#endif

            return window;
        }
    }
}