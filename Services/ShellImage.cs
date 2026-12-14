using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Ilot.Services;

// Thumbnail or icon of a file, as shown by the Explorer.
public static class ShellImage
{
    [StructLayout(LayoutKind.Sequential)]
    struct SIZE { public int Width, Height; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr context, in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    static readonly Lock OneAtATime = new(); // the shell sometimes fails on simultaneous requests

    public static BitmapSource? Load(string path, int size)
    {
        const int thumbnail = 0, iconOnly = 4;
        lock (OneAtATime) return Load(path, size, thumbnail) ?? Load(path, size, iconOnly);
    }

    static BitmapSource? Load(string path, int size, int flags)
    {
        if (SHCreateItemFromParsingName(path, 0, typeof(IShellItemImageFactory).GUID, out var item) != 0 || item == null) return null;
        try
        {
            if (item.GetImage(new() { Width = size, Height = size }, flags, out var bitmap) != 0) return null;
            try
            {
                var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally { Native.DeleteObject(bitmap); }
        }
        finally { Marshal.ReleaseComObject(item); }
    }
}
