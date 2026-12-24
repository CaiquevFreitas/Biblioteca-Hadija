using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using BibliotecaHadija.Application.Books;
using BibliotecaHadija.Presentation.ViewModels;

namespace BibliotecaHadija.Presentation.Controls;

public sealed class CoverPreview : Image
{
    public static readonly DependencyProperty SourceDataProperty = DependencyProperty.Register(
        nameof(SourceData), typeof(object), typeof(CoverPreview),
        new PropertyMetadata(null, (d, _) => ((CoverPreview)d).Refresh()));
    public static readonly DependencyProperty HasImageProperty = DependencyProperty.Register(
        nameof(HasImage), typeof(bool), typeof(CoverPreview));
    public static readonly DependencyProperty FailedProperty = DependencyProperty.Register(
        nameof(Failed), typeof(bool), typeof(CoverPreview));

    public object? SourceData { get => GetValue(SourceDataProperty); set => SetValue(SourceDataProperty, value); }
    public bool HasImage { get => (bool)GetValue(HasImageProperty); private set => SetValue(HasImageProperty, value); }
    public bool Failed { get => (bool)GetValue(FailedProperty); private set => SetValue(FailedProperty, value); }

    // Limita arquivos e buffers simultâneos quando muitos cartões são montados de uma vez.
    private static readonly SemaphoreSlim Decoders = new(3);
    private CancellationTokenSource? _request;

    public CoverPreview()
    {
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) => Clear();
    }

    private void Clear()
    {
        _request?.Cancel();
        _request?.Dispose();
        _request = null;
        Source = null;
        HasImage = Failed = false;
    }

    private async void Refresh()
    {
        Clear();
        if (!IsLoaded || SourceData is not { } source ||
            Window.GetWindow(this)?.DataContext is not MainWindowViewModel shell)
            return;

        _request = new();
        var token = _request.Token;
        try
        {
            await Decoders.WaitAsync(token);
            try
            {
                using var stream = source is CoverImage image ? image.Open() :
                    new MemoryStream(await shell.CoverService.ReadAsync((string)source, token));
                var bitmap = await Task.Run(() => Thumbnail(stream), token);
                if (!token.IsCancellationRequested)
                {
                    Source = bitmap;
                    HasImage = true;
                }
            }
            finally { Decoders.Release(); }
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested)
                Failed = true;
        }
    }

    private static BitmapImage Thumbnail(Stream stream)
    {
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        CoverImage.CheckDimensions(frame.PixelWidth, frame.PixelHeight);
        stream.Position = 0;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        if (frame.PixelWidth * 3 >= frame.PixelHeight * 2)
            bitmap.DecodePixelWidth = Math.Min(300, frame.PixelWidth);
        else
            bitmap.DecodePixelHeight = Math.Min(450, frame.PixelHeight);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
