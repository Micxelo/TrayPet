using System.ComponentModel;
using System.Drawing.Drawing2D;
using static TrayPet.Themes.WindowNative;

namespace TrayPet.Themes;

public sealed class NeoMenuItem(string text, string glyph, EventHandler onClick)
    : ToolStripMenuItem(text, null, onClick)
{
    public string Glyph { get; set; } = glyph;

    public override Size GetPreferredSize(Size constrainingSize)
    {
        var size = base.GetPreferredSize(constrainingSize);
        size.Width = Math.Max(size.Width, Owner?.MinimumSize.Width ?? 0);
        size.Height = Math.Max(size.Height, Owner?.LogicalToDeviceUnits(26) ?? 26);
        return size;
    }
}

public sealed class NeoContextMenuStrip : ContextMenuStrip
{
    private bool useNativeCorners;

    protected override Padding DefaultPadding
    {
        get
        {
            var padding = base.DefaultPadding;
            padding.Top = padding.Bottom = LogicalToDeviceUnits(4);
            return padding;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        useNativeCorners = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) &&
            SetAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND);
        UpdateCorners();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (IsHandleCreated)
            UpdateCorners();
    }

    private void UpdateCorners()
    {
        if (useNativeCorners || SystemInformation.HighContrast)
        {
            Region = null;
            return;
        }

        int radius = LogicalToDeviceUnits(7);
        if (Width < radius * 2 || Height < radius * 2)
            return;

        using var path = new GraphicsPath();
        path.AddRoundedRectangle(ClientRectangle, new Size(radius, radius));
        Region = new Region(path);
    }

    protected override void OnOpening(CancelEventArgs e)
    {
        MinimumSize = new Size(LogicalToDeviceUnits(176), 0);
        ApplyTheme();
        base.OnOpening(e);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (Visible && m.Msg is WM_SETTINGCHANGE or WM_THEMECHANGED or WM_SYSCOLORCHANGE)
            ApplyTheme();
    }

    private void ApplyTheme()
    {
        if (SystemInformation.HighContrast)
        {
            RenderMode = ToolStripRenderMode.System;
            ResetBackColor();
            ResetForeColor();
        }
        else
        {
            bool dark = NeoForm.ReadDarkTheme();
            BackColor = dark ? Color.FromArgb(44, 44, 44) : Color.FromArgb(250, 250, 250);
            ForeColor = dark ? Color.WhiteSmoke : Color.FromArgb(28, 28, 28);
            Renderer = new MenuRenderer(dark);
        }
        UpdateCorners();
    }

    private sealed class MenuRenderer(bool dark) : ToolStripRenderer
    {
        private readonly Color hover = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(235, 235, 235);
        private readonly Color line = dark ? Color.FromArgb(72, 72, 72) : Color.FromArgb(222, 222, 222);
        private readonly Color secondary = dark ? Color.Silver : Color.DimGray;

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(e.ToolStrip.BackColor);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            int radius = e.ToolStrip.LogicalToDeviceUnits(7);
            using var pen = new Pen(line);
            var bounds = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            e.Graphics.DrawRoundedRectangle(pen, bounds, new Size(radius, radius));
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected && e.Item.Enabled)
            {
                var bounds = new Rectangle(Point.Empty, e.Item.Size);
                int radius = e.ToolStrip?.LogicalToDeviceUnits(4) ?? 4;
                bounds.Inflate(-radius, -1);
                using var brush = new SolidBrush(hover);
                var smoothing = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillRoundedRectangle(brush, bounds, new Size(radius, radius));
                e.Graphics.SmoothingMode = smoothing;
            }

            if (e.Item is NeoMenuItem { Checked: false, Image: null } item)
                DrawGlyph(e, item.Glyph);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            DrawGlyph(e, e.Item is ToolStripMenuItem { CheckState: CheckState.Indeterminate } ? "\uE738" : "\uE73E");
        }

        private static void DrawGlyph(ToolStripItemRenderEventArgs e, string glyph)
        {
            int width = e.ToolStrip?.LogicalToDeviceUnits(34) ?? 34;
            int x = e.Item.RightToLeft == RightToLeft.Yes ? e.Item.Width - width : 0;
            var bounds = new Rectangle(x, 0, width, e.Item.Height);
            string family = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
                ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
            using var font = new Font(family, 9);
            TextRenderer.DrawText(e.Graphics, glyph, font, bounds,
                e.Item.Enabled ? e.Item.ForeColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            bool shortcut = e.Text != e.Item.Text;
            e.TextColor = !e.Item.Enabled ? SystemColors.GrayText :
                shortcut ? secondary : e.Item.ForeColor;
            if (e.Item is NeoMenuItem && e.ToolStrip is { } menu)
            {
                bool rtl = e.Item.RightToLeft == RightToLeft.Yes;
                int leading = menu.LogicalToDeviceUnits(32);
                int trailing = menu.LogicalToDeviceUnits(14);
                e.TextRectangle = new Rectangle(rtl ? trailing : leading, 0,
                    e.Item.Width - leading - trailing, e.Item.Height);
                e.TextFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | (e.TextFormat & TextFormatFlags.HidePrefix);
                if (shortcut != rtl)
                    e.TextFormat |= TextFormatFlags.Right;
                if (rtl)
                    e.TextFormat |= TextFormatFlags.RightToLeft;
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(line);
            int inset = e.ToolStrip?.LogicalToDeviceUnits(9) ?? 9;
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, inset, y, e.Item.Width - inset, y);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item?.Enabled == true ? secondary : SystemColors.GrayText;
            base.OnRenderArrow(e);
        }
    }
}
