using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using JobMonitor.Agent.Core.Native;

namespace JobMonitor.Agent.Core.Detectors;

[SupportedOSPlatform("windows")]
public class ScreenshotCapturer
{
    private readonly int _maxWidth;
    private readonly long _jpegQuality;

    public ScreenshotCapturer(int maxWidth = 1280, long jpegQuality = 60)
    {
        _maxWidth = maxWidth;
        _jpegQuality = jpegQuality;
    }

    public byte[] CaptureJpeg()
    {
        var bounds = GetVirtualScreenBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return Array.Empty<byte>();

        using var bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
        }

        using var resized = Resize(bmp, _maxWidth);
        return EncodeJpeg(resized, _jpegQuality);
    }

    private static Rectangle GetVirtualScreenBounds()
    {
        var x = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        var y = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        var w = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
        var h = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);
        return new Rectangle(x, y, w, h);
    }

    private static Bitmap Resize(Bitmap src, int maxWidth)
    {
        if (src.Width <= maxWidth) return (Bitmap)src.Clone();
        var ratio = (double)maxWidth / src.Width;
        var h = (int)(src.Height * ratio);
        var dst = new Bitmap(maxWidth, h);
        using (var g = Graphics.FromImage(dst))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, 0, 0, maxWidth, h);
        }
        return dst;
    }

    private static byte[] EncodeJpeg(Bitmap bmp, long quality)
    {
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
        using var ep = new EncoderParameters(1);
        ep.Param[0] = new EncoderParameter(Encoder.Quality, quality);
        using var ms = new MemoryStream();
        bmp.Save(ms, codec, ep);
        return ms.ToArray();
    }
}
