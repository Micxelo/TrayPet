using System.Runtime.InteropServices;

namespace TrayPet.Themes;

internal static class WindowNative
{
    internal const int WM_SYSCOLORCHANGE = 0x0015;
    internal const int WM_SETTINGCHANGE = 0x001A;
    internal const int WM_NOTIFY = 0x004E;
    internal const int TTN_SHOW = -521;
    internal const int WM_NCCALCSIZE = 0x0083;
    internal const int WM_NCHITTEST = 0x0084;
    internal const int WM_NCMOUSELEAVE = 0x02A2;
    internal const int WM_DPICHANGED = 0x02E0;
    internal const int WM_THEMECHANGED = 0x031A;
    internal const int WM_DWMCOMPOSITIONCHANGED = 0x031E;
    private const int WM_GETTITLEBARINFOEX = 0x033F;

    internal const int HTCLIENT = 1;
    internal const int HTCAPTION = 2;
    private const int HTMINBUTTON = 8;
    private const int HTMAXBUTTON = 9;
    internal const int HTTOP = 12;
    internal const int HTTOPLEFT = 13;
    internal const int HTTOPRIGHT = 14;
    private const int HTCLOSE = 20;

    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOZORDER = 0x0004;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint SWP_FRAMECHANGED = 0x0020;

    internal const int DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY = 19;
    internal const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    internal const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    internal const int DWMWCP_ROUND = 2;
    internal const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    internal const int DWMWA_MICA_EFFECT = 1029;
    internal const int DWMSBT_NONE = 1;
    internal const int DWMSBT_MAINWINDOW = 2;

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Margins(int Left, int Right, int Top, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Rect(int Left, int Top, int Right, int Bottom)
    {
        public bool Contains(Point point) =>
            point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;
    }

    // TITLEBARINFOEX has six state values followed by six screen rectangles.
    [StructLayout(LayoutKind.Explicit, Size = 140)]
    private struct TitleBarInfo
    {
        [FieldOffset(0)] public int Size;
        [FieldOffset(76)] public Rect Minimize;
        [FieldOffset(92)] public Rect Maximize;
        [FieldOffset(124)] public Rect Close;
    }

    internal static int HitTestCaption(nint window, Point screenPoint)
    {
        // DWM can leave the buttons to the application on maximized windows.
        TitleBarInfo info = new() { Size = Marshal.SizeOf<TitleBarInfo>() };
        SendMessageW(window, WM_GETTITLEBARINFOEX, 0, ref info);
        if (info.Close.Contains(screenPoint)) return HTCLOSE;
        if (info.Maximize.Contains(screenPoint)) return HTMAXBUTTON;
        if (info.Minimize.Contains(screenPoint)) return HTMINBUTTON;
        return HTCAPTION;
    }

    internal static bool SetAttribute(nint window, int attribute, int value) =>
        DwmSetWindowAttribute(window, attribute, in value, sizeof(int)) >= 0;

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    internal static extern int SetWindowTheme(nint window, string? appName, string? classList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmExtendFrameIntoClientArea(nint window, in Margins margins);

    [DllImport("dwmapi.dll")]
    internal static extern bool DwmDefWindowProc(nint window, int message, nint wParam, nint lParam, out nint result);

    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint window, int message, nint wParam, ref TitleBarInfo info);

    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint window, int message, nint wParam, in Rect rect);

    internal static void SetTextInsets(nint window, Size size, int inset)
    {
        const int EM_SETRECT = 0x00B3;
        var bounds = new Rect(inset, inset, size.Width - inset, size.Height - inset);
        SendMessageW(window, EM_SETRECT, 0, in bounds);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint SendMessageW(nint window, int message, nint wParam, string text);

    internal static void SetInputCue(nint window, string text)
    {
        const int EM_SETCUEBANNER = 0x1501;
        SendMessageW(window, EM_SETCUEBANNER, 1, text);
    }

    [DllImport("user32.dll")]
    internal static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    internal static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
}
