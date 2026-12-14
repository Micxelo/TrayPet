using System.ComponentModel;
using System.Runtime.InteropServices;
using static TrayPet.Themes.WindowNative;

namespace TrayPet.Themes;

internal sealed class DarkControlTheme : IDisposable
{
    private readonly Dictionary<Control, ControlWindow> controls = [];
    private readonly Dictionary<nint, ToolTipWindow> toolTips = [];

    internal DarkControlTheme(NeoForm form) => Attach(form);

    private void Attach(Control control)
    {
        if (control.IsDisposed || controls.ContainsKey(control))
            return;

        control.ControlAdded += ControlAdded;
        control.ControlRemoved += ControlRemoved;
        controls.Add(control, new ControlWindow(control, ThemeToolTip));
        foreach (Control child in control.Controls)
            Attach(child);
    }

    private void Detach(Control control)
    {
        if (!controls.Remove(control, out var window))
            return;

        control.ControlAdded -= ControlAdded;
        control.ControlRemoved -= ControlRemoved;
        window.Dispose();
        foreach (Control child in control.Controls)
            Detach(child);
    }

    private void ControlAdded(object? sender, ControlEventArgs e)
    {
        if (e.Control is { } control)
            Attach(control);
    }

    private void ControlRemoved(object? sender, ControlEventArgs e)
    {
        if (e.Control is { } control)
            Detach(control);
    }

    private void ThemeToolTip(nint handle)
    {
        // SetWindowTheme can cause another TTN_SHOW for the same popup.
        if (toolTips.ContainsKey(handle))
            return;

        var window = new ToolTipWindow(toolTips);
        toolTips.Add(handle, window);
        window.AssignHandle(handle);
        SetWindowTheme(handle, "DarkMode_Explorer", null);
    }

    public void Dispose()
    {
        foreach (var control in controls.Keys.ToArray())
            Detach(control);

        foreach (var (handle, window) in toolTips.ToArray())
        {
            window.ReleaseHandle();
            SetWindowTheme(handle, null, null);
        }
        toolTips.Clear();
    }

    private sealed class ToolTipWindow(Dictionary<nint, ToolTipWindow> windows) : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            const int WM_NCDESTROY = 0x0082;
            if (m.Msg == WM_NCDESTROY)
                windows.Remove(m.HWnd);
            base.WndProc(ref m);
        }
    }

    private sealed class ControlWindow : NativeWindow, IDisposable
    {
        private readonly Control control;
        private readonly Action<nint> themeToolTip;
        private readonly Action? restore;

        public ControlWindow(Control control, Action<nint> themeToolTip)
        {
            this.control = control;
            this.themeToolTip = themeToolTip;
            restore = ApplyAppearance(control);
            control.HandleCreated += HandleCreated;
            if (control.IsHandleCreated)
                HandleCreated(control, EventArgs.Empty);
        }

        private void HandleCreated(object? sender, EventArgs e)
        {
            AssignHandle(control.Handle);
            if (control is TextBoxBase or ListBox or ComboBox)
                SetWindowTheme(Handle, "DarkMode_Explorer", null);
        }

        protected override void WndProc(ref Message m)
        {
            // ToolTip is a component. Its native popup notifies the associated
            // control, even when the component isn't in the form's container.
            if (m.Msg == WM_NOTIFY && m.LParam != 0 &&
                Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size) == TTN_SHOW)
            {
                themeToolTip(Marshal.ReadIntPtr(m.LParam));
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            control.HandleCreated -= HandleCreated;
            if (Handle != 0)
            {
                if (control is TextBoxBase or ListBox or ComboBox)
                    SetWindowTheme(Handle, null, null);
                ReleaseHandle();
            }

            if (!control.Disposing && !control.IsDisposed)
                restore?.Invoke();
        }
    }

    private static Action? ApplyAppearance(Control control)
    {
        bool input = control is TextBoxBase or ComboBox or ListBox or UpDownBase;
        if (!input && control is not (ButtonBase or Label))
            return null;

        // Color.Empty restores inheritance when the form returns to light mode.
        var properties = TypeDescriptor.GetProperties(control);
        Color back = properties[nameof(Control.BackColor)]!.ShouldSerializeValue(control)
            ? control.BackColor : Color.Empty;
        Color fore = properties[nameof(Control.ForeColor)]!.ShouldSerializeValue(control)
            ? control.ForeColor : Color.Empty;
        if (!back.IsEmpty && !back.IsSystemColor && back.A == 255)
            return null;

        // Labels and check boxes normally inherit both colors from their parent.
        bool changeFore = fore.IsSystemColor || (input && fore.IsEmpty);
        if (changeFore)
            control.ForeColor = Color.White;
        if (input)
            control.BackColor = Color.FromArgb(45, 45, 45);
        else if (back.IsSystemColor)
            control.BackColor = Color.Empty;

        Action? restoreStyle = control is ButtonBase button ? ApplyButton(button) : null;
        Color themedBack = control.BackColor;

        return () =>
        {
            if (changeFore && control.ForeColor == Color.White)
                control.ForeColor = fore;
            if (control.BackColor == themedBack || back.IsSystemColor)
                control.BackColor = back;
            restoreStyle?.Invoke();
        };
    }

    private static Action ApplyButton(ButtonBase button)
    {
        var style = button.FlatStyle;
        bool visualStyles = button.UseVisualStyleBackColor;
        var flat = button.FlatAppearance;
        var border = flat.BorderColor;
        var hover = flat.MouseOverBackColor;
        var pressed = flat.MouseDownBackColor;

        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        if (button is Button or CheckBox { Appearance: Appearance.Button } or RadioButton { Appearance: Appearance.Button })
        {
            button.BackColor = Color.FromArgb(51, 51, 51);
            flat.BorderColor = Color.FromArgb(90, 90, 90);
            flat.MouseOverBackColor = Color.FromArgb(64, 64, 64);
            flat.MouseDownBackColor = Color.FromArgb(40, 40, 40);
        }

        return () =>
        {
            button.FlatStyle = style;
            button.UseVisualStyleBackColor = visualStyles;
            flat.BorderColor = border;
            flat.MouseOverBackColor = hover;
            flat.MouseDownBackColor = pressed;
        };
    }
}
