using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GalleFort.Shared;

namespace GalleFort.Admin.Infrastructure;

/// <summary>
/// Re-encodes an uploaded JPEG or PNG with Windows Imaging Component (WIC):
/// checks the pixel count before decoding, applies the camera's EXIF rotation, scales the long edge
/// down to 2000 px and writes a fresh JPEG without any metadata, which removes GPS location.
/// </summary>
public sealed class WpfImageSanitizer : IImageSanitizer
{
    public const long MaxPixels = 16_000_000;
    public const int MaxEdge = 2000;

    public byte[] ToSafeJpeg(byte[] original)
    {
        try
        {
            using var input = new MemoryStream(original, writable: false);
            // CacheOption.None reads only the header here, so the size check runs before the full decode.
            var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            if (decoder is not (JpegBitmapDecoder or PngBitmapDecoder) || decoder.Frames.Count == 0)
                throw new InvalidDataException("Choose a JPEG or PNG image.");

            var frame = decoder.Frames[0];
            if ((long)frame.PixelWidth * frame.PixelHeight > MaxPixels)
                throw new InvalidDataException("The image is too large. Use one of at most 16 megapixels.");

            BitmapSource image = frame;
            var transform = new TransformGroup();
            var scale = Math.Min(1.0, (double)MaxEdge / Math.Max(frame.PixelWidth, frame.PixelHeight));
            if (scale < 1.0)
                transform.Children.Add(new ScaleTransform(scale, scale));
            if (RotationOf(frame) is var angle and not 0)
                transform.Children.Add(new RotateTransform(angle));
            if (transform.Children.Count > 0)
                image = new TransformedBitmap(image, transform);

            // JPEG has no transparency: convert to 24-bit colour. The new frame carries no metadata.
            var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
            encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)));
            using var output = new MemoryStream();
            encoder.Save(output);
            return output.ToArray();
        }
        catch (Exception error) when (error is NotSupportedException or FileFormatException or ArgumentException
                                          or COMException or OverflowException or IOException)
        {
            throw new InvalidDataException("This file could not be read as a JPEG or PNG image.", error);
        }
    }

    /// <summary>Reads the EXIF orientation tag (274) that phones use instead of rotating pixels.</summary>
    private static int RotationOf(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata metadata && metadata.ContainsQuery("/app1/ifd/{ushort=274}") &&
                metadata.GetQuery("/app1/ifd/{ushort=274}") is ushort orientation)
                return orientation switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
        }
        catch (Exception error) when (error is NotSupportedException or ArgumentException or COMException)
        {
            // PNG files and images without EXIF have no orientation tag.
        }
        return 0;
    }
}
