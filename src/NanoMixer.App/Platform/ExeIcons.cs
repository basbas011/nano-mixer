using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;

namespace NanoMixer.App.Platform;

[SupportedOSPlatform("windows")]
internal static class ExeIcons
{
    public static Avalonia.Media.Imaging.Bitmap? Load(string path)
    {
        try
        {
            using var icon = Icon.ExtractIcon(path, 0, 48);
            if (icon is null) return null;
            using var bitmap = icon.ToBitmap();
            using var png = new MemoryStream();
            bitmap.Save(png, ImageFormat.Png);
            png.Position = 0;
            return new Avalonia.Media.Imaging.Bitmap(png);
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }
}
