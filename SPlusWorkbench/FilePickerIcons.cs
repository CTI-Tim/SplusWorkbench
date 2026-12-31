using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SPlusWorkbench;

/// <summary>
/// Provides small file-type icons for the picker. Windows is asked for an icon
/// by extension only, never by the actual file path or through a preview handler.
/// </summary>
internal static class FilePickerIcons
{
    private const uint FileAttributeNormal = 0x80;
    private const uint FileAttributeDirectory = 0x10;
    private const uint IconFlag = 0x100;
    private const uint SmallIconFlag = 0x1;
    private const uint UseFileAttributesFlag = 0x10;

    private static readonly object cacheLock = new object();
    private static readonly Dictionary<string, ImageSource> cache =
        new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    private static ImageSource? workbenchIcon;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr SHGetFileInfoW(string path, uint attributes,
        out ShellFileInfo info, uint size, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint mode);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    /// <summary>Loads the embedded S+ icon on the UI thread before the directory worker starts.</summary>
    public static void Initialize()
    {
        if (workbenchIcon != null) return;
        try
        {
            BitmapImage image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri("pack://application:,,,/Assets/splus_workbench.png", UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 32;
            image.EndInit();
            image.Freeze();
            workbenchIcon = image;
        }
        catch (Exception)
        {
            // A missing or invalid image must not prevent the picker from opening.
            workbenchIcon = CreateFallback(false);
        }
    }

    /// <summary>Returns a frozen, cached image safe to pass from the directory worker to WPF.</summary>
    public static ImageSource Get(string name, bool isFolder)
    {
        string extension = isFolder ? "" : Path.GetExtension(name);
        if (!isFolder && (extension.Equals(".usp", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".usl", StringComparison.OrdinalIgnoreCase)) && workbenchIcon != null)
            return workbenchIcon;

        string key = isFolder ? "<folder>" : extension;
        lock (cacheLock)
        {
            if (cache.TryGetValue(key, out ImageSource? cached))
                return cached;

            ImageSource image = ReadWindowsIcon(extension, isFolder) ?? CreateFallback(isFolder);
            cache.Add(key, image);
            return image;
        }
    }

    private static ImageSource? ReadWindowsIcon(string extension, bool isFolder)
    {
        // This runs on the background directory worker. Initialize COM on that
        // thread as required by SHGetFileInfo, and release our initialization only.
        int initialized = CoInitializeEx(IntPtr.Zero, 0);
        const int ChangedApartmentMode = unchecked((int)0x80010106);
        if (initialized < 0 && initialized != ChangedApartmentMode) return null;
        ShellFileInfo info = default;
        try
        {
            // USEFILEATTRIBUTES avoids touching the named file. In particular,
            // don't hand the shell a UNC path, actual EXE or a project file.
            string typeName = isFolder ? "folder" : "file" + extension;
            uint attributes = isFolder ? FileAttributeDirectory : FileAttributeNormal;
            IntPtr result = SHGetFileInfoW(typeName, attributes, out info,
                (uint)Marshal.SizeOf<ShellFileInfo>(), IconFlag | SmallIconFlag | UseFileAttributesFlag);
            if (result == IntPtr.Zero || info.Icon == IntPtr.Zero) return null;
            BitmapSource bitmap = Imaging.CreateBitmapSourceFromHIcon(info.Icon,
                Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (info.Icon != IntPtr.Zero) DestroyIcon(info.Icon);
            if (initialized >= 0) CoUninitialize();
        }
    }

    private static ImageSource CreateFallback(bool isFolder)
    {
        // A full-color fallback stays readable even when a theme uses muted text.
        DrawingGroup group = new DrawingGroup();
        if (isFolder)
        {
            group.Children.Add(new GeometryDrawing(Brushes.Goldenrod, new Pen(Brushes.DarkGoldenrod, 0.8),
                Geometry.Parse("M 1,4 L 7,4 L 9,6 L 17,6 L 17,15 L 1,15 Z")));
            group.Children.Add(new GeometryDrawing(Brushes.Khaki, new Pen(Brushes.DarkGoldenrod, 0.8),
                Geometry.Parse("M 1,8 L 17,8 L 15,16 L 1,16 Z")));
        }
        else
        {
            group.Children.Add(new GeometryDrawing(Brushes.WhiteSmoke, new Pen(Brushes.SlateGray, 0.8),
                Geometry.Parse("M 3,1 L 11,1 L 16,6 L 16,17 L 3,17 Z")));
            group.Children.Add(new GeometryDrawing(Brushes.LightSteelBlue, new Pen(Brushes.SlateGray, 0.7),
                Geometry.Parse("M 11,1 L 11,6 L 16,6 Z")));
            group.Children.Add(new GeometryDrawing(null, new Pen(Brushes.SlateGray, 0.8),
                Geometry.Parse("M 6,9 L 13,9 M 6,12 L 13,12")));
        }
        DrawingImage image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
