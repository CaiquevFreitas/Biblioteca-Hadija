using System.ComponentModel.DataAnnotations;

namespace BibliotecaHadija.Application.Books;

public interface ICoverFiles
{
    Task<byte[]> ReadSourceAsync(string path, CancellationToken token);
    Task<byte[]> ReadManagedAsync(string relativePath, CancellationToken token);
}

public interface IImageDecoder
{
    void Verify(Stream stream, bool png);
}

public sealed class CoverImage
{
    public const int MaxBytes = 10 * 1024 * 1024;
    public const int MaxSide = 6000;
    public const int MaxPixels = 24_000_000;
    public const string Invalid = "Escolha uma imagem JPEG ou PNG válida e completa.";
    private readonly byte[] _bytes;

    private CoverImage(byte[] bytes, string extension)
    {
        _bytes = bytes;
        Extension = extension;
    }

    public string Extension { get; }
    public Stream Open() => new MemoryStream(_bytes, writable: false);

    public static void CheckSize(long length)
    {
        if (length > MaxBytes)
            throw new ValidationException("O arquivo ultrapassa o limite de 10 MiB por capa.");
        if (length <= 0)
            throw new ValidationException(Invalid);
    }

    public static void CheckDimensions(int width, int height)
    {
        if (width is < 1 or > MaxSide || height is < 1 or > MaxSide)
            throw new ValidationException("A largura e a altura devem estar entre 1 e 6.000 pixels.");
        if (width * height > MaxPixels)
            throw new ValidationException("A imagem ultrapassa o limite de 24 milhões de pixels.");
    }

    internal static CoverImage Decode(byte[] bytes, IImageDecoder decoder)
    {
        CheckSize(bytes.Length);
        ReadOnlySpan<byte> data = bytes;
        ReadOnlySpan<byte> pngHeader = [137, 80, 78, 71, 13, 10, 26, 10];
        ReadOnlySpan<byte> pngEnd = [0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130];
        ReadOnlySpan<byte> jpegHeader = [255, 216, 255];
        ReadOnlySpan<byte> jpegEnd = [255, 217];
        bool png = data.StartsWith(pngHeader) && data.EndsWith(pngEnd);
        bool jpeg = data.StartsWith(jpegHeader) && data.EndsWith(jpegEnd);
        if (!png && !jpeg)
            throw new ValidationException(Invalid);

        var image = new CoverImage(bytes, png ? ".png" : ".jpg");
        using var stream = image.Open();
        decoder.Verify(stream, png);
        return image;
    }
}

public sealed class CoverService(ICoverFiles files, IImageDecoder decoder)
{
    public async Task<CoverImage> ImportAsync(string path, CancellationToken token = default)
    {
        var bytes = await files.ReadSourceAsync(path, token).ConfigureAwait(false);
        return await Task.Run(() => CoverImage.Decode(bytes, decoder), token);
    }

    public Task<byte[]> ReadAsync(string relativePath, CancellationToken token) =>
        files.ReadManagedAsync(relativePath, token);
}
