using Microsoft.Extensions.Logging;
using SQLite;
using POS.Maui.Data;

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

            var app = builder.Build();

            // Start migrations now, in the background, so they're done by the time the first screen needs data.
            _ = app.Services.GetRequiredService<DatabaseInitializer>().EnsureInitializedAsync();

            return app;

        }
    }
}
