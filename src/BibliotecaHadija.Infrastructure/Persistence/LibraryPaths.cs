namespace BibliotecaHadija.Infrastructure.Persistence;

public sealed class LibraryPaths(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string Data { get; } = Path.Combine(root, "data");
    public string Database => Path.Combine(Data, "biblioteca.db");
    public string Covers { get; } = Path.Combine(root, "covers");
    public string Logs { get; } = Path.Combine(root, "logs");
    public string Maintenance { get; } = Path.Combine(root, "maintenance");

    public static string LocalRoot
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local))
                throw new DirectoryNotFoundException();

            return Path.Combine(local, "BibliotecaHadija");
        }
    }
}
