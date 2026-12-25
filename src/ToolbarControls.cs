using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    internal enum Glyph { None, Watch, Mini, Play, Pause, Add, Edit, More, Speaker, Link, Sun, Moon, Grip, Check, Down }

    // Draw on a 20-unit grid so toolbar icons don't depend on a particular Windows icon font.
    internal static class Glyphs
    {
        public static void Draw(Graphics g, Glyph glyph, Color color, Rectangle bounds)
        {
            var state = g.Save();
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(bounds.Width / 20f, bounds.Height / 20f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(color))
            {
                switch (glyph)
                {
                    case Glyph.Watch:
                        g.DrawLine(p, 8, 1, 12, 1);
                        g.DrawLine(p, 10, 1, 10, 4);
                        g.DrawEllipse(p, 3, 4, 14, 14);
                        g.DrawLine(p, 10, 11, 13, 8);
                        break;
                    case Glyph.Mini:
                        g.DrawRectangle(p, 1.5f, 3, 17, 14);
                        g.FillRectangle(b, 9, 9, 7, 5.5f);
                        break;
                    case Glyph.Play:
                        g.FillPolygon(b, new[] { new Point(5, 2), new Point(17, 10), new Point(5, 18) });
                        break;
                    case Glyph.Pause:
                        g.FillRectangle(b, 4, 3, 4, 14);
                        g.FillRectangle(b, 12, 3, 4, 14);
                        break;
                    case Glyph.Add:
                        g.DrawLine(p, 3, 10, 17, 10);
                        g.DrawLine(p, 10, 3, 10, 17);
                        break;
                    case Glyph.Edit:
                        g.DrawPolygon(p, new[] { new Point(3, 17), new Point(4, 12), new Point(14, 2),
                            new Point(18, 6), new Point(8, 16) });
                        g.DrawLine(p, 12, 4, 16, 8);
                        break;
                    case Glyph.More:
                        for (int x = 4; x <= 16; x += 6) g.FillEllipse(b, x - 1.5f, 8.5f, 3, 3);
                        break;
                    case Glyph.Speaker:
                        g.DrawPolygon(p, new[] { new Point(2, 7), new Point(5, 7), new Point(10, 3),
                            new Point(10, 17), new Point(5, 13), new Point(2, 13) });
                        g.DrawArc(p, 7, 5, 7, 10, -52, 104);
                        g.DrawArc(p, 7, 2, 11, 16, -49, 98);
                        break;
                    case Glyph.Link:
                        g.DrawArc(p, 1, 6, 9, 8, 60, 240);
                        g.DrawArc(p, 10, 6, 9, 8, -120, 240);
                        g.DrawLine(p, 6, 10, 14, 10);
                        break;
                    case Glyph.Sun:
                        g.DrawEllipse(p, 6, 6, 8, 8);
                        for (int i = 0; i < 8; i++)
                        {
                            g.DrawLine(p, 10, 1, 10, 3);
                            g.TranslateTransform(10, 10);
                            g.RotateTransform(45);
                            g.TranslateTransform(-10, -10);
                        }
                        break;
                    case Glyph.Moon:
                        using (var path = new GraphicsPath())
                        {
                            path.AddBezier(9, 2, -3, 5, 3, 24, 18, 14);
                            path.AddBezier(18, 14, 11, 15, 6, 9, 9, 2);
                            g.DrawPath(p, path);
                        }
                        break;
                    case Glyph.Grip:
                        for (int y = 4; y <= 16; y += 6)
                            for (int x = 7; x <= 13; x += 6) g.FillEllipse(b, x - 1.5f, y - 1.5f, 3, 3);
                        break;
                    case Glyph.Check:
                        p.Width = 2.4f;
                        g.DrawLines(p, new[] { new Point(4, 10), new Point(8, 14), new Point(16, 6) });
                        break;
                    case Glyph.Down:
                        g.DrawLines(p, new[] { new Point(5, 8), new Point(10, 13), new Point(15, 8) });
                        break;
                }
            }
            g.Restore(state);
        }
    }

    internal sealed class ToolbarButton : Button
    {
        public UiTheme Theme = UiTheme.Light;
        public Glyph Symbol;
        private readonly bool primary;
        private bool hover, pressed;

        public ToolbarButton(Glyph symbol, string text, bool primary = false)
        {
            this.primary = primary;
            Text = text;
            Symbol = symbol;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            DoubleBuffered = true;
            UseVisualStyleBackColor = false;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; base.OnMouseUp(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int r = Height / 5;
            var fg = !Enabled ? Theme.Muted : primary ? Theme.AccentText : Theme.Text;
            var bg = primary && Enabled ? Theme.Accent : pressed || hover ? Theme.Selected : Theme.Surface;
            if (Enabled && primary && hover) bg = pressed ? ControlPaint.Dark(bg, .1f) : ControlPaint.Light(bg, .12f);
            g.Clear(Parent.BackColor);
            UiTheme.FillRound(g, Focused && ShowFocusCues ? Theme.Accent : primary && Enabled ? bg : Theme.Border, ClientRectangle, r);
            UiTheme.FillRound(g, bg, Rectangle.Inflate(ClientRectangle, -1, -1), r - 1);
            int icon = Height / 2;
            int label = Text.Length == 0 ? 0 : TimerDisplay.Measure(g, Text, Font);
            int x = (Width - label - icon - (label > 0 ? r : 0)) / 2;
            Glyphs.Draw(g, Symbol, fg, new Rectangle(x, (Height - icon) / 2, icon, icon));
            if (label > 0)
                TextRenderer.DrawText(g, Text, Font, Rectangle.FromLTRB(x + icon + r, 0, Width - 3, Height), fg, TimerDisplay.TextFlags);
            if (Focused && ShowFocusCues && primary)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), fg, bg);
        }
    }

    // Keep native keyboard navigation, accessibility and dropdown behavior. Only paint the closed field.
    internal sealed class PresetSelector : ComboBox
    {
        public UiTheme Theme = UiTheme.Light;

        protected override void WndProc(ref Message m)
        {
            const int WmPaint = 0x000F, WmPrintClient = 0x0318;
            base.WndProc(ref m);
            if ((m.Msg != WmPaint && m.Msg != WmPrintClient) || !IsHandleCreated || Width < Height) return;
            using (var g = m.WParam == IntPtr.Zero ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(m.WParam))
            {
                int pad = Height / 3;
                using (var background = new SolidBrush(Theme.Surface)) g.FillRectangle(background, ClientRectangle);
                UiTheme.FillRound(g, Focused && ShowFocusCues ? Theme.Accent : Theme.Border, ClientRectangle, Height / 5);
                UiTheme.FillRound(g, Theme.Surface, Rectangle.Inflate(ClientRectangle, -1, -1), Height / 5 - 1);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(pad, 0, Width - Height - pad, Height), Theme.Text,
                    TimerDisplay.TextFlags);
                Glyphs.Draw(g, Glyph.Down, Theme.Muted, new Rectangle(Width - Height * 3 / 4, Height / 4, Height / 2, Height / 2));
            }
        }
    }

    internal sealed class VolumeSlider : Control
    {
        private int volume;
        public UiTheme Theme = UiTheme.Light;
        public event EventHandler ValueChanged;
        public int Value
        {
            get { return volume; }
            set
            {
                int next = Math.Max(0, Math.Min(100, value));
                if (next == volume) return;
                volume = next;
                AccessibleDescription = volume + "%";
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public VolumeSlider()
        {
            AccessibleRole = AccessibleRole.Slider;
            AccessibleName = "语音音量百分比";
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            TabStop = true;
        }

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down ||
                key == Keys.Home || key == Keys.End || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Value--; break;
                case Keys.Right: case Keys.Up: Value++; break;
                case Keys.Home: Value = 0; break;
                case Keys.End: Value = 100; break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
        }

        private void Seek(int x)
        {
            int pad = Height / 3;
            Value = (int)Math.Round((x - pad) * 100.0 / Math.Max(1, Width - 2 * pad));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { Focus(); Capture = true; Seek(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left) Seek(e.X);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int pad = Height / 3, h = Math.Max(4, Height / 7), r = Height / 4;
            var bar = new Rectangle(pad, (Height - h) / 2, Width - 2 * pad, h);
            UiTheme.FillRound(g, Theme.Track, bar, h / 2);
            bar.Width = (int)Math.Round(bar.Width * Value / 100.0);
            UiTheme.FillRound(g, Theme.Accent, bar, h / 2);
            UiTheme.FillRound(g, Theme.Accent, new Rectangle(bar.Right - r, Height / 2 - r, 2 * r, 2 * r), r);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle, Theme.Text, Theme.Surface);
        }
    }
}
