using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Application.Catalog;
using BibliotecaHadija.Domain.Enums;
using BibliotecaHadija.Infrastructure;
using BibliotecaHadija.Infrastructure.Persistence;
using BibliotecaHadija.Presentation;
using BibliotecaHadija.Presentation.Controls;
using BibliotecaHadija.Presentation.Services;
using BibliotecaHadija.Presentation.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/BibliotecaHadija.Presentation;component/Resources/Themes/Light.xaml")
        };
        app.Startup += async (_, _) =>
        {
            try
            {
                await MeasureAsync();
                app.Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                app.Shutdown(1);
            }
        };
        return app.Run();
    }

    private static async Task MeasureAsync()
    {
        var temp = Directory.CreateTempSubdirectory("Hadija-Check-");
        try
        {
            using var services = new ServiceCollection().AddLibrary(temp.FullName)
                .AddSingleton<IImageDecoder, WpfImageDecoder>().AddSingleton<CoverService>()
                .AddSingleton<IBookDialogs>(new NoDialogs()).AddSingleton<MainWindowViewModel>()
                .AddSingleton<MainWindow>().BuildServiceProvider();
            await services.GetRequiredService<LibraryStorage>().InitializeAsync();
            Seed(services.GetRequiredService<LibraryPaths>());
            var window = services.GetRequiredService<MainWindow>();
            var vm = services.GetRequiredService<MainWindowViewModel>();
            window.ShowInTaskbar = false;
            window.Show();
            await vm.LoadAsync();
            vm.NavigateCommand.Execute(LibraryPage.Library);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await WaitForCoversAsync(window, 24);
            var grid = vm.LibraryGrid;
            Require(vm.Books.Count == 5000 && !grid.PreviousCommand.CanExecute(null), "Primeira página");
            grid.NextCommand.Execute(null);
            Require(grid.VisibleCards.First().Book.Id == 25, "Segunda página");
            grid.PreviousCommand.Execute(null);
            Require(grid.VisibleCards.First().Book.Id == 1, "Página anterior");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await WaitForCoversAsync(window, 24);

            for (var run = 1; run <= 3; run++)
            {
                await SearchAsync("pagina 0001", 1, 1);
                await SearchAsync("joao", 50, 3);
                grid.NextCommand.Execute(null);
                grid.NextCommand.Execute(null);
                Require(grid.VisibleCards.Length == 2 && !grid.NextCommand.CanExecute(null), "Última página");
                await SearchAsync("inexistente", 0, 0);
                await SearchAsync("pagina", 5000, 24);
            }
            window.Close();

            async Task SearchAsync(string term, int total, int covers)
            {
                vm.Filters.Term = term;
                var watch = Stopwatch.StartNew();
                await vm.SearchCommand.ExecuteAsync(null);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var elapsed = watch.ElapsedMilliseconds;
                Require(vm.Error is null && vm.Books.Count == total && !grid.PreviousCommand.CanExecute(null) &&
                    grid.VisibleCards.Length == Math.Min(24, total), term);
                await WaitForCoversAsync(window, covers);
                Console.WriteLine($"{term,-14} {total,4} livros | grade {elapsed,4} ms | com {covers,2} capas {watch.ElapsedMilliseconds,4} ms");
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static async Task WaitForCoversAsync(Window window, int count)
    {
        var previews = Descendants(window).OfType<CoverPreview>().Where(p => p.SourceData != null).ToArray();
        Require(previews.Length == count, $"Esperadas {count} capas, encontradas {previews.Length}");
        var watch = Stopwatch.StartNew();
        while (previews.Any(p => !p.HasImage))
        {
            Require(watch.Elapsed < TimeSpan.FromSeconds(30) && !previews.Any(p => p.Failed), "Carga de capas");
            await Task.Delay(10);
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }

    private static void Seed(LibraryPaths paths)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = paths.Database, Pooling = false, ForeignKeys = true }.ToString());
        db.Open();
        using var sql = db.CreateCommand();
        sql.CommandText = """
            WITH RECURSIVE seq(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM seq WHERE i < 5000)
            INSERT INTO Books (Id, Title, NormalizedTitle, CreatedAt, UpdatedAt)
            SELECT i, printf('Página %04d',i), printf('PAGINA %04d',i), CURRENT_TIMESTAMP, CURRENT_TIMESTAMP FROM seq;
            INSERT INTO Authors (Id, Name, NormalizedName) VALUES (1, 'João', 'JOAO'), (2, 'Clara', 'CLARA');
            INSERT INTO BookAuthors (BookId, AuthorId) SELECT Id, CASE WHEN Id % 100 = 1 THEN 1 ELSE 2 END FROM Books;
            INSERT INTO BookCovers (BookId, RelativePath, IsPrimary, CreatedAt)
            SELECT Id, printf('%032x.png',Id), 1, CURRENT_TIMESTAMP FROM Books WHERE Id <= 240;
            """;
        sql.ExecuteNonQuery();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(600, 900, 96, 96, PixelFormats.Gray8,
            null, new byte[600 * 900], 600)));
        using var image = new MemoryStream();
        encoder.Save(image);
        var bytes = image.ToArray();
        for (var id = 1; id <= 240; id++)
            File.WriteAllBytes(Path.Combine(paths.Covers, $"{id:x32}.png"), bytes);
    }

    private sealed class NoDialogs : IBookDialogs
    {
        public bool ConfirmDeletion(BookDetails book) => false;
        public bool ConfirmRemoval(CatalogItem item) => false;
        public bool ConfirmDiscard() => false;
        public bool ConfirmRatingChange() => false;
        public bool ConfirmRatingRemoval() => false;
        public bool ConfirmDeactivation(CatalogItem item) => false;
        public bool ConfirmCoverRemoval() => false;
        public bool ConfirmReadingChange(ReadingStatus status) => false;
        public string? ChooseCover() => null;
        public string? ChooseBackupDirectory() => null;
        public string? ChooseBackup() => null;
        public bool ConfirmRestore(DateTimeOffset created) => false;
    }
}
