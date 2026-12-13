namespace POS.Maui
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(Routes.ProduceEdit, typeof(Pages.ProduceEditPage));
        }
    }
}
