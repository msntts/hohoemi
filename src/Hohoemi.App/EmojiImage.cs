using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Hohoemi.App;

/// <summary>
/// 絵文字を色付きの画像にする。WPF の文字は絵文字に色が付かないので、Windows の Direct2D で描く。
/// </summary>
public static unsafe partial class EmojiImage
{
    private static readonly ConcurrentDictionary<(string, int), BitmapSource?> Cache = new();

    public static bool IsEmoji(string element) =>
        element.EnumerateRunes().Any(r => r.Value is 0xFE0F or >= 0x1F000 and < 0x20000);

    /// <returns>描けなかったときは null。</returns>
    public static BitmapSource? Get(string emoji, int pixels) =>
        Cache.GetOrAdd((emoji, pixels), key =>
        {
            try { return Draw(key.Item1, key.Item2); }
            catch (Exception e) when (e is COMException or InvalidCastException or DllNotFoundException) { return null; }
        });

    private static BitmapSource Draw(string text, int size)
    {
        nint wic = 0, bitmap = 0, d2d = 0, target = 0, dwrite = 0, format = 0, brush = 0;
        try
        {
            Check(CoCreateInstance(new("CACAF262-9370-4615-A13B-9F5539DA4C0A"), 0, 1,
                new("EC5EC8A9-C395-4314-9C77-54D7A935FF70"), out wic));
            var pbgra = new Guid("6FDDC324-4E03-4BFE-B185-3D77768DC910");
            Check(((delegate* unmanaged<nint, uint, uint, Guid*, int, nint*, int>)Method(wic, 17))(
                wic, (uint)size, (uint)size, &pbgra, 1, &bitmap));

            Check(D2D1CreateFactory(0, new("06152247-6F50-465A-9245-118BFD3B6007"), 0, out d2d));
            var properties = new TargetProperties { Format = 87, AlphaMode = 1, DpiX = 96, DpiY = 96 };
            Check(((delegate* unmanaged<nint, nint, TargetProperties*, nint*, int>)Method(d2d, 13))(
                d2d, bitmap, &properties, &target));

            Check(DWriteCreateFactory(0, new("B859EE5A-D838-4B5B-A2E8-1ADC7D93DB48"), out dwrite));
            fixed (char* font = "Segoe UI Emoji", locale = "ja-jp")
            {
                Check(((delegate* unmanaged<nint, char*, nint, int, int, int, float, char*, nint*, int>)Method(dwrite, 15))(
                    dwrite, font, 0, 400, 0, 5, size * 0.72f, locale, &format));
            }
            Check(((delegate* unmanaged<nint, int, int>)Method(format, 3))(format, 2)); // 横の中央
            Check(((delegate* unmanaged<nint, int, int>)Method(format, 4))(format, 2)); // 縦の中央
            Check(((delegate* unmanaged<nint, int, int>)Method(format, 5))(format, 1)); // 折り返さない

            var white = stackalloc float[4] { 1, 1, 1, 1 };
            Check(((delegate* unmanaged<nint, float*, void*, nint*, int>)Method(target, 8))(target, white, null, &brush));

            var clear = stackalloc float[4] { 0, 0, 0, 0 };
            var area = stackalloc float[4] { 0, 0, size, size };
            ((delegate* unmanaged<nint, void>)Method(target, 48))(target);
            ((delegate* unmanaged<nint, int, void>)Method(target, 34))(target, 2); // 濃淡だけでなめらかにする
            ((delegate* unmanaged<nint, float*, void>)Method(target, 47))(target, clear);
            fixed (char* chars = text)
            {
                const int EnableColorFont = 4;
                ((delegate* unmanaged<nint, char*, uint, nint, float*, nint, int, int, void>)Method(target, 27))(
                    target, chars, (uint)text.Length, format, area, brush, EnableColorFont, 0);
            }
            Check(((delegate* unmanaged<nint, void*, void*, int>)Method(target, 49))(target, null, null));

            var stride = size * 4;
            var pixels = new byte[stride * size];
            fixed (byte* p = pixels)
            {
                Check(((delegate* unmanaged<nint, void*, uint, uint, byte*, int>)Method(bitmap, 7))(
                    bitmap, null, (uint)stride, (uint)pixels.Length, p));
            }
            var image = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            image.Freeze();
            return image;
        }
        finally
        {
            foreach (var item in (ReadOnlySpan<nint>)[brush, format, dwrite, target, d2d, bitmap, wic])
                if (item != 0) Marshal.Release(item);
        }
    }

    private static void* Method(nint instance, int index) => (*(void***)instance)[index];
    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [StructLayout(LayoutKind.Sequential)]
    private struct TargetProperties
    {
        public int Type, Format, AlphaMode;
        public float DpiX, DpiY;
        public int Usage, MinLevel;
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid type, nint outer, int context, in Guid id, out nint result);

    [LibraryImport("d2d1.dll")]
    private static partial int D2D1CreateFactory(int threading, in Guid id, nint options, out nint result);

    [LibraryImport("dwrite.dll")]
    private static partial int DWriteCreateFactory(int type, in Guid id, out nint result);
}

/// <summary>XAML で、絵文字を色付きの画像にして出す。</summary>
public sealed class EmojiConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string emoji ? EmojiImage.Get(emoji, 64) : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
