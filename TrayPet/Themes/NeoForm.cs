using System.Runtime.InteropServices;
using Microsoft.Win32;
using static TrayPet.Themes.WindowNative;

namespace TrayPet.Themes;

public class NeoForm : Form
{
    private DarkControlTheme? controlTheme;
    private bool extendContentToTitleBar;
    private bool micaEnabled;
    private int titleBarHeight;
    private int resizeBorder;

    public bool ExtendContentToTitleBar
    {
        get => extendContentToTitleBar;
        set
        {
            if (extendContentToTitleBar == value)
                return;

            extendContentToTitleBar = value;
            if (IsHandleCreated)
                UpdateFrame();
        }
    }

    public bool IsDarkTheme { get; private set; }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        UpdateFrame();
    }

    internal static bool ReadDarkTheme()
    {
        const string personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        return !SystemInformation.HighContrast && Registry.GetValue(personalize, "AppsUseLightTheme", 1) is 0;
    }

    private void ApplySystemTheme()
    {
        bool highContrast = SystemInformation.HighContrast;
        IsDarkTheme = ReadDarkTheme();
        BackColor = highContrast ? SystemColors.Window :
            IsDarkTheme ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
        ForeColor = highContrast ? SystemColors.WindowText :
            IsDarkTheme ? Color.White : Color.Black;

        if (IsDarkTheme)
        {
            controlTheme ??= new DarkControlTheme(this);
        }
        else
        {
            controlTheme?.Dispose();
            controlTheme = null;
        }

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            int darkAttribute = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18985)
                ? DWMWA_USE_IMMERSIVE_DARK_MODE : DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY;
            SetAttribute(Handle, darkAttribute, IsDarkTheme ? 1 : 0);
        }

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            micaEnabled = SetAttribute(Handle, DWMWA_SYSTEMBACKDROP_TYPE,
                highContrast ? DWMSBT_NONE : DWMSBT_MAINWINDOW) && !highContrast;
        }
        else if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            // Windows 11 21H2 predates DWMWA_SYSTEMBACKDROP_TYPE.
            micaEnabled = SetAttribute(Handle, DWMWA_MICA_EFFECT, highContrast ? 0 : 1) && !highContrast;
        }

        Margins margins = micaEnabled
            ? new(-1, -1, -1, -1)
            : new(0, 0, ExtendContentToTitleBar ? titleBarHeight : 0, 0);
        if (DwmExtendFrameIntoClientArea(Handle, in margins) < 0)
            micaEnabled = false;

        Invalidate(true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            controlTheme?.Dispose();
            controlTheme = null;
        }
        base.Dispose(disposing);
    }

    private void UpdateFrame()
    {
        SetWindowPos(Handle, 0, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        ApplySystemTheme();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Leave the extended glass surface clear for the compositor.
        if (micaEnabled)
            e.Graphics.Clear(Color.FromArgb(0));
        else
            base.OnPaintBackground(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (ExtendContentToTitleBar)
        {
            if (m.Msg == WM_NCCALCSIZE)
            {
                ExtendClientArea(ref m);
                return;
            }

            if (m.Msg is WM_NCHITTEST or WM_NCMOUSELEAVE &&
                DwmDefWindowProc(m.HWnd, m.Msg, m.WParam, m.LParam, out nint result))
            {
                m.Result = result;
                return;
            }

            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                HitTestTitleBar(ref m);
                return;
            }
        }

        base.WndProc(ref m);
        if (!IsHandleCreated)
            return;

        switch (m.Msg)
        {
            case WM_SETTINGCHANGE:
            case WM_THEMECHANGED:
            case WM_SYSCOLORCHANGE:
            case WM_DWMCOMPOSITIONCHANGED:
                ApplySystemTheme();
                break;
            case WM_DPICHANGED:
                UpdateFrame();
                break;
        }
    }

    private void ExtendClientArea(ref Message m)
    {
        // Both forms of WM_NCCALCSIZE start with a RECT. Keep the native side
        // and bottom borders and reclaim only the caption at the top.
        int left = Marshal.ReadInt32(m.LParam);
        int top = Marshal.ReadInt32(m.LParam, sizeof(int));
        base.WndProc(ref m);
        int border = Marshal.ReadInt32(m.LParam) - left;
        bool maximized = IsZoomed(m.HWnd);
        int clientTop = maximized ? top + border : top;
        resizeBorder = maximized ? 0 : border;
        titleBarHeight = Marshal.ReadInt32(m.LParam, sizeof(int)) - top;
        Marshal.WriteInt32(m.LParam, sizeof(int), clientTop);
        m.Result = 0;
    }

    private void HitTestTitleBar(ref Message m)
    {
        Point screenPoint = new((int)m.LParam);
        Point point = PointToClient(screenPoint);
        if (point.Y < 0 || point.Y >= titleBarHeight)
            return;

        if (point.Y < resizeBorder)
        {
            m.Result = point.X < resizeBorder ? HTTOPLEFT :
                point.X >= ClientSize.Width - resizeBorder ? HTTOPRIGHT : HTTOP;
        }
        else if (m.Result == HTCLIENT && GetChildAtPoint(point, GetChildAtPointSkip.Invisible) is null)
        {
            m.Result = HitTestCaption(m.HWnd, screenPoint);
        }
    }
}
