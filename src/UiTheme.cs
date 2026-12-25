using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SkillVoiceTimer
{
    public enum ThemeMode { System, Light, Dark }

    internal sealed class UiTheme
    {
        public static readonly UiTheme Light = new UiTheme(false);
        public static readonly UiTheme Dark = new UiTheme(true);
        public readonly bool IsDark;
        public readonly Color Window, Surface, Text, Muted, Border, Track, Accent, AccentText,
            Orange, Purple, Green, Hover, Selected;

        private UiTheme(bool dark)
        {
            IsDark = dark;
            Window = Pick(0xf3f6fb, 0x181c24);
            Surface = Pick(0xffffff, 0x20242d);
            Text = Pick(0x182331, 0xf3f5fb);
            Muted = Pick(0x59677b, 0xb0bed0);
            Border = Pick(0xdee4ed, 0x373f4f);
            Track = Pick(0xe8edf4, 0x3d4554);
            Accent = Pick(0x165fbd, 0x88bbff);
            AccentText = Pick(0xffffff, 0x071d37);
            Orange = Pick(0xa6490c, 0xffb461);
            Purple = Pick(0x7051b5, 0xc0a4ff);
            Green = Pick(0x08724e, 0x69d6a3);
            Hover = Pick(0xf5f8fc, 0x282f3d);
            Selected = Pick(0xedf5ff, 0x25354b);
        }

        private Color Pick(int light, int dark)
        {
            return Color.FromArgb(255, Color.FromArgb(IsDark ? dark : light));
        }

        public static UiTheme Resolve(ThemeMode mode)
        {
            if (mode != ThemeMode.System) return mode == ThemeMode.Dark ? Dark : Light;
            try
            {
                var value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1);
                return Equals(value, 0) ? Dark : Light;
            }
            catch (System.Security.SecurityException) { return Light; }
            catch (UnauthorizedAccessException) { return Light; }
            catch (System.IO.IOException) { return Light; }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public void ApplyTitleBar(Form form)
        {
            int dark = IsDark ? 1 : 0;
            // Windows 10 before 20H1 uses attribute 19. Older versions ignore both.
            if (DwmSetWindowAttribute(form.Handle, 20, ref dark, 4) != 0)
                DwmSetWindowAttribute(form.Handle, 19, ref dark, 4);
        }

        public void Apply(Form form)
        {
            ApplyControls(form);
            if (form.IsHandleCreated) ApplyTitleBar(form);
            else form.HandleCreated += (s, e) => ApplyTitleBar(form);
        }

        private void ApplyControls(Control control)
        {
            var button = control as Button;
            if (button != null)
            {
                StyleButton(button, false);
                return;
            }
            control.BackColor = Surface;
            control.ForeColor = Text;
            if (control is ComboBox || control is TextBox || control is NumericUpDown)
                control.BackColor = Window;
            if (control is Form || control is Panel || control is GroupBox)
                foreach (Control child in control.Controls) ApplyControls(child);
        }

        public void StyleButton(Button button, bool primary)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = primary ? Accent : Surface;
            button.ForeColor = primary ? AccentText : Text;
            button.FlatAppearance.BorderColor = primary ? Accent : Border;
            button.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Light(Accent, .12f) : Hover;
            button.FlatAppearance.MouseDownBackColor = primary ? ControlPaint.Dark(Accent, .07f) : Selected;
        }

        public void ApplyMenu(ContextMenuStrip menu)
        {
            menu.BackColor = Surface;
            menu.ForeColor = Text;
            menu.Renderer = new ToolStripProfessionalRenderer(new MenuColors(this)) { RoundedEdges = false };
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            private readonly UiTheme theme;
            public MenuColors(UiTheme theme) { this.theme = theme; }
            public override Color ToolStripDropDownBackground { get { return theme.Surface; } }
            public override Color ImageMarginGradientBegin { get { return theme.Surface; } }
            public override Color ImageMarginGradientMiddle { get { return theme.Surface; } }
            public override Color ImageMarginGradientEnd { get { return theme.Surface; } }
            public override Color MenuBorder { get { return theme.Border; } }
            public override Color MenuItemBorder { get { return theme.Selected; } }
            public override Color MenuItemSelected { get { return theme.Selected; } }
            public override Color CheckBackground { get { return theme.Accent; } }
            public override Color CheckSelectedBackground { get { return theme.Accent; } }
            public override Color SeparatorDark { get { return theme.Border; } }
            public override Color SeparatorLight { get { return theme.Surface; } }
        }

        public static void FillRound(Graphics g, Color color, Rectangle bounds, int radius)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            int d = Math.Min(2 * radius, Math.Min(bounds.Width, bounds.Height));
            using (var brush = new SolidBrush(color))
            {
                if (d <= 1) { g.FillRectangle(brush, bounds); return; }
                using (var path = new GraphicsPath())
                {
                    path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
                    path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
                    path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
                    path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();
                    var mode = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillPath(brush, path);
                    g.SmoothingMode = mode;
                }
            }
        }
    }
}
