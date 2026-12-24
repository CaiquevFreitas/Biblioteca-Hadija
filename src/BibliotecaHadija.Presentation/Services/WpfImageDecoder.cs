using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Windows.Media.Imaging;
using BibliotecaHadija.Application.Books;

namespace BibliotecaHadija.Presentation.Services;

public sealed class WpfImageDecoder : IImageDecoder
{
    public void Verify(Stream stream, bool png)
    {
        try
        {
            const BitmapCreateOptions options = BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile;
            BitmapDecoder decoder = png
                ? new PngBitmapDecoder(stream, options, BitmapCacheOption.None)
                : new JpegBitmapDecoder(stream, options, BitmapCacheOption.None);
            var frame = decoder.Frames[0];
            CoverImage.CheckDimensions(frame.PixelWidth, frame.PixelHeight);

            // Forçar a leitura de todas as linhas só depois de validar as dimensões.
            var stride = (frame.PixelWidth * frame.Format.BitsPerPixel + 7) / 8;
            var buffer = new byte[stride * 64];
            for (int y = 0; y < frame.PixelHeight; y += 64)
            {
                var rows = Math.Min(64, frame.PixelHeight - y);
                frame.CopyPixels(new System.Windows.Int32Rect(0, y, frame.PixelWidth, rows), buffer, stride, 0);
            }
        }
        catch (Exception ex) when (ex is not ValidationException)
        {
            throw new ValidationException(CoverImage.Invalid, ex);
        }
    }
}
