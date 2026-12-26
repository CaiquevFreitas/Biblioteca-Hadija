using System.Windows;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Infrastructure;
using BibliotecaHadija.Infrastructure.Persistence;
using BibliotecaHadija.Presentation.Services;
using BibliotecaHadija.Presentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace BibliotecaHadija.Presentation;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _services = new ServiceCollection()
                .AddLibrary(LibraryPaths.LocalRoot)
                .AddSingleton<IImageDecoder, WpfImageDecoder>()
                .AddSingleton<CoverService>()
                .AddSingleton<IBookDialogs, BookDialogs>()
                .AddSingleton<MainWindowViewModel>()
                .AddSingleton<MainWindow>()
                .BuildServiceProvider(new ServiceProviderOptions
                {
                    ValidateScopes = true,
                    ValidateOnBuild = true
                });

            MainWindow = _services.GetRequiredService<MainWindow>();
            MainWindow.Show();
            var storage = _services.GetRequiredService<LibraryStorage>();
            await storage.InitializeAsync();
            if (storage.Recovered)
                MessageBox.Show(MainWindow, "Uma restauração foi interrompida. O acervo anterior foi recuperado.",
                    "Biblioteca da Hadija", MessageBoxButton.OK, MessageBoxImage.Information);
            await _services.GetRequiredService<MainWindowViewModel>().LoadAsync();
        }
        catch (Exception ex)
        {
            var message = ex is LibraryStartupException ? ex.Message :
                "Não foi possível abrir a biblioteca. Verifique o espaço em disco e as permissões da pasta de dados. Preserve os arquivos existentes.";
            MessageBox.Show(message, "Biblioteca da Hadija", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
