using System;
using System.Drawing;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    // Both windows render the same snapshot. Only SkillTimers advances reminder state.
    internal struct TimerDisplay
    {
        internal const TextFormatFlags TextFlags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis |
            TextFormatFlags.PreserveGraphicsClipping;

        internal static int Measure(Graphics g, string text, Font font)
        {
            // Measure the whole label. Using EndEllipsis with Size.Empty measures a truncated label on Windows.
            return TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        }
        internal readonly string Caption;
        private readonly double fraction;
        private readonly bool urgent, reserved;

        public TimerDisplay(SkillTimers timers, Skill skill, long now, bool listening, Skill partner)
        {
            long remaining;
            var state = timers.GetState(skill.Binding, now, out remaining);
            reserved = state == ReminderState.Reserved;
            urgent = remaining <= 5000;
            fraction = remaining / (skill.DelaySeconds * 1000.0);
            if (state == ReminderState.Disabled) Caption = "未勾选";
            else if (!listening) Caption = "已暂停";
            else if (reserved && partner != null) Caption = "留给" + partner.Name;
            else if (remaining == 0) Caption = SkillTimers.StateLabel(state);
            else
            {
                long seconds = (remaining + 999) / 1000;
                Caption = (seconds >= 3600 ? seconds / 3600 + ":" : "") +
                    (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            }
            if (!listening) fraction = 0;
        }

        public void Draw(Graphics g, Rectangle bounds, Font font, UiTheme theme)
        {
            if (bounds.Width <= 0) return;
            if (fraction <= 0)
            {
                if (reserved)
                {
                    int size = font.Height;
                    Glyphs.Draw(g, Glyph.Link, theme.Purple,
                        new Rectangle(bounds.X, bounds.Y + (bounds.Height - size) / 2, size, size));
                    bounds.X += size + 5;
                    bounds.Width -= size + 5;
                }
                if (bounds.Width > 0) TextRenderer.DrawText(g, Caption, font, bounds,
                    reserved ? theme.Purple : theme.Muted, TextFlags);
                return;
            }
            var accent = urgent ? theme.Orange : theme.Accent;
            int textWidth = Measure(g, Caption, font) + 3;
            int barWidth = bounds.Width - textWidth - font.Height / 2;
            if (barWidth > font.Height)
            {
                int h = Math.Max(4, font.Height / 3);
                var bar = new Rectangle(bounds.Left, bounds.Top + (bounds.Height - h) / 2, barWidth, h);
                UiTheme.FillRound(g, theme.Track, bar, h / 2);
                bar.Width = Math.Max(2, (int)Math.Round(bar.Width * Math.Min(1, fraction)));
                UiTheme.FillRound(g, accent, bar, h / 2);
            }
            TextRenderer.DrawText(g, Caption, font, bounds, urgent ? theme.Orange : theme.Text,
                TextFlags | TextFormatFlags.Right);
        }
    }
}
