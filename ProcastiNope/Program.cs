using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ProcastiNope.Utils;
using System.Diagnostics;
using System.IO;

namespace ProcastiNope;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var appFolder = Path.Combine(localAppData, "ProcastiNope", "ProcastiNope");
        Directory.CreateDirectory(appFolder);

        var appDataSettings = Path.Combine(appFolder, "appsettings.json");

        var shippedSettings = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        Debug.WriteLine($"LOCALAPPDATA folder: {localAppData}");
        Debug.WriteLine($"App folder: {appFolder}");
        Debug.WriteLine($"AppData settings path: {appDataSettings}");
        Debug.WriteLine($"Shipped settings path: {shippedSettings}");

        if (!File.Exists(shippedSettings))
        {
            Debug.WriteLine("WARNING: Shipped appsettings.json not found in output folder.");
        }

        try
        {
            if (!File.Exists(appDataSettings) && File.Exists(shippedSettings))
            {
                File.Copy(shippedSettings, appDataSettings, overwrite: false);
                Debug.WriteLine("Copied shipped appsettings.json to AppData.");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to copy appsettings.json to AppData: {ex}");
        }

        var builder = Host.CreateApplicationBuilder();

        if (File.Exists(appDataSettings))
        {
            builder.Configuration.AddJsonFile(appDataSettings, optional: false, reloadOnChange: false);
            Debug.WriteLine("Loaded configuration from AppData copy.");
        }
        else
        {
            builder.Configuration.AddJsonFile(shippedSettings, optional: true, reloadOnChange: false);
            Debug.WriteLine("Loaded configuration from shipped file (fallback).");
        }

        builder.Services.Configure<Configuration>(builder.Configuration.GetSection("Settings"));
        builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<Configuration>>().Value);
        builder.Services.AddSingleton<ILocalUserStorage, LocalUserStorage>();
        builder.Services.AddTransient<MainWindow>();
        builder.Services.AddTransient<SettingsWindow>();

        using var host = builder.Build();
        ApplicationConfiguration.Initialize();
        var main = host.Services.GetRequiredService<MainWindow>();
        
        // The MainWindow constructor already sets up the window to be hidden and in tray
        // We still need to pass the main form to Application.Run to keep it as the main application context
        Application.Run(main);
    }
}
