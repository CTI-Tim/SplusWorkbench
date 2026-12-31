using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace SPlusWorkbench;

/// <summary>
/// Stores normal window bounds in physical screen pixels. Keeping monitor identity
/// with the bounds prevents an old secondary-monitor position from hiding the IDE.
/// </summary>
public sealed class SavedWindowPlacement
{
    public string Monitor { get; set; } = "";
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Maximized { get; set; }
}

/// <summary>Restores and captures the native window rectangle including its normal size.</summary>
internal static class WindowPlacement
{
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePlacement
    {
        public int Length, Flags, ShowCommand;
        public NativePoint MinPosition, MaxPosition;
        public NativeRect NormalPosition;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr window, ref NativePlacement placement);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    /// <summary>Captures the restore rectangle even when the window is maximized or minimized.</summary>
    public static SavedWindowPlacement? Capture(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return null;
        NativePlacement placement = new NativePlacement { Length = Marshal.SizeOf<NativePlacement>() };
        if (!GetWindowPlacement(handle, ref placement)) return null;
        Forms.Screen screen = Forms.Screen.FromHandle(handle);
        NativeRect normal = placement.NormalPosition;
        // WINDOWPLACEMENT uses workspace coordinates for ordinary top-level
        // windows. Convert to screen pixels before storing or validating them.
        int offsetX = screen.WorkingArea.Left - screen.Bounds.Left;
        int offsetY = screen.WorkingArea.Top - screen.Bounds.Top;
        if (window.WindowState == WindowState.Normal && GetWindowRect(handle, out NativeRect screenRect))
        {
            normal = screenRect;
            offsetX = 0;
            offsetY = 0;
        }
        return new SavedWindowPlacement
        {
            Monitor = screen.DeviceName,
            Left = normal.Left + offsetX, Top = normal.Top + offsetY,
            Width = normal.Right - normal.Left, Height = normal.Bottom - normal.Top,
            Maximized = window.WindowState == WindowState.Maximized ||
                (window.WindowState == WindowState.Minimized && (placement.Flags & 2) != 0)
        };
    }

    /// <summary>
    /// Restores a saved window after WPF has created its HWND. Missing monitors,
    /// invalid bounds and unreachable title bars fall back to the primary work area.
    /// </summary>
    public static void Restore(Window window, SavedWindowPlacement? saved)
    {
        if (saved == null || saved.Width < 100 || saved.Height < 100) return;
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        Forms.Screen? primary = Forms.Screen.PrimaryScreen;
        if (primary == null) return;
        Forms.Screen? target = null;
        foreach (Forms.Screen screen in Forms.Screen.AllScreens)
            if (string.Equals(screen.DeviceName, saved.Monitor, StringComparison.OrdinalIgnoreCase))
            {
                target = screen;
                break;
            }

        bool usable = target != null && IsReachable(saved, target.WorkingArea);
        Drawing.Rectangle area = (usable ? target! : primary).WorkingArea;
        int width = Math.Min(saved.Width, area.Width);
        int height = Math.Min(saved.Height, area.Height);
        int left = usable ? Math.Clamp(saved.Left, area.Left, area.Right - width) :
            area.Left + (area.Width - width) / 2;
        int top = usable ? Math.Clamp(saved.Top, area.Top, area.Bottom - height) :
            area.Top + (area.Height - height) / 2;
        const uint NoZOrder = 0x0004;
        const uint NoActivate = 0x0010;
        if (SetWindowPos(handle, IntPtr.Zero, left, top, width, height, NoZOrder | NoActivate) && usable && saved.Maximized)
            window.WindowState = WindowState.Maximized;
    }

    private static bool IsReachable(SavedWindowPlacement saved, Drawing.Rectangle area)
    {
        // Windows adds a small invisible resize border. Allow that border, but
        // require the title bar and a useful portion of the window to be visible.
        const int BorderAllowance = 12;
        long right = (long)saved.Left + saved.Width;
        long bottom = (long)saved.Top + saved.Height;
        return saved.Left >= area.Left - BorderAllowance &&
            saved.Top >= area.Top - BorderAllowance &&
            saved.Left < area.Right - 80 && saved.Top < area.Bottom - 40 &&
            right > area.Left + 80 && bottom > area.Top + 40;
    }
}
