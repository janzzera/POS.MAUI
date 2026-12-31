using Microsoft.Extensions.Logging;
using SQLite;
using POS.Maui.Data;
using POS.Maui.Data.Repositories;
using POS.Maui.Pages;
using POS.Maui.ViewModels;
using POS.Maui.Services.Cart;

namespace POS.Maui
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

#if DEBUG
    		builder.Logging.AddDebug();
#endif
            builder.Services.AddSingleton(_ => new DbWriteQueue(DbPaths.Main));     // writes
            builder.Services.AddSingleton(_ => new SQLiteAsyncConnection(DbPaths.Main,
                SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex)); // reads only
            builder.Services.AddSingleton<DatabaseInitializer>();
            // Repositories (stateless → singleton)
            builder.Services.AddSingleton<ProduceRepository>();
            builder.Services.AddSingleton<CartService>();
            builder.Services.AddSingleton<RegisterViewModel>();
            builder.Services.AddSingleton<WeightEntryViewModel>();
            builder.Services.AddSingleton<RegisterPage>();
            builder.Services.AddSingleton<SaleRepository>();
            builder.Services.AddSingleton<PaymentViewModel>();
            builder.Services.AddSingleton<CheckoutViewModel>();
            builder.Services.AddSingleton<CustomerRepository>();
            builder.Services.AddSingleton<ReportRepository>();

            // Pages + VMs (transient → fresh form state every time you open it)
            builder.Services.AddTransient<ProduceListViewModel>();
            builder.Services.AddTransient<ProduceListPage>();
            builder.Services.AddTransient<ProduceEditViewModel>();
            builder.Services.AddTransient<ProduceEditPage>();
            builder.Services.AddTransient<CreditLedgerViewModel>();
            builder.Services.AddTransient<CreditLedgerPage>();
            builder.Services.AddTransient<EndOfDayViewModel>();
            builder.Services.AddTransient<EndOfDayPage>();

            var app = builder.Build();

            // Start migrations now, in the background, so they're done by the time the first screen needs data.
            _ = app.Services.GetRequiredService<DatabaseInitializer>().EnsureInitializedAsync();

            return app;

        }
    }
}
