using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SkillVoiceTimer
{
    internal static class SkillArt
    {
        private static SkillIcon IconFor(Skill skill)
        {
            if (skill.Icon != SkillIcon.Auto) return skill.Icon;
            var name = skill.Name ?? "";
            if (name.Contains("盾") || name.Contains("防御")) return SkillIcon.Shield;
            if (name.Contains("增益") || name.Contains("祝福")) return SkillIcon.Sparkles;
            if (name.Contains("爆发") || name.Contains("剑")) return SkillIcon.Sword;
            if (name.Contains("陷阱") || name.Contains("瞄准")) return SkillIcon.Target;
            if (name.Contains("风") || name.Contains("疾跑")) return SkillIcon.Wind;
            return SkillIcon.Bolt;
        }

        public static Color Ink(SkillColor color, SkillIcon icon, UiTheme theme)
        {
            if (color == SkillColor.Auto)
            {
                switch (icon)
                {
                    case SkillIcon.Sparkles: return theme.Purple;
                    case SkillIcon.Sword: return theme.Orange;
                    case SkillIcon.Target: return theme.Green;
                    default: return theme.Accent;
                }
            }
            switch (color)
            {
                case SkillColor.Purple: return theme.Purple;
                case SkillColor.Orange: return theme.Orange;
                case SkillColor.Green: return theme.Green;
                default: return theme.Accent;
            }
        }

        public static void Draw(Graphics g, Rectangle bounds, Skill skill, UiTheme theme)
        {
            var icon = IconFor(skill);
            var ink = Ink(skill.Color, icon, theme);
            int side = Math.Min(bounds.Width, bounds.Height);
            if (side <= 0) return;
            UiTheme.FillRound(g, Color.FromArgb(theme.IsDark ? 44 : 26, ink), bounds, side / 4);
            DrawGlyph(g, bounds, icon, ink);
        }

        // Draw on a 24-unit grid with the same proportions at every DPI and tile size.
        public static void DrawGlyph(Graphics g, Rectangle bounds, SkillIcon icon, Color ink)
        {
            float scale = Math.Min(bounds.Width, bounds.Height) / 31f;
            if (scale <= 0) return;
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(-12, -12);
                using (var pen = new Pen(ink, 1.8f) {
                    LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    switch (icon)
                    {
                        case SkillIcon.Shield:
                            g.DrawLines(pen, new[] { new Point(4, 10), new Point(4, 5), new Point(12, 2),
                                new Point(20, 5), new Point(20, 10) });
                            g.DrawBezier(pen, 4, 10, 4, 16, 7, 19, 12, 22);
                            g.DrawBezier(pen, 20, 10, 20, 16, 17, 19, 12, 22);
                            g.DrawLines(pen, new[] { new Point(8, 11), new Point(11, 14), new Point(16, 9) });
                            break;
                        case SkillIcon.Sparkles:
                            g.DrawBezier(pen, 10, 5, 9, 11, 8, 12, 2, 13);
                            g.DrawBezier(pen, 2, 13, 8, 14, 9, 15, 10, 21);
                            g.DrawBezier(pen, 10, 21, 11, 15, 12, 14, 18, 13);
                            g.DrawBezier(pen, 18, 13, 12, 12, 11, 11, 10, 5);
                            g.DrawLine(pen, 16, 5, 22, 5);
                            g.DrawLine(pen, 19, 2, 19, 8);
                            g.DrawLine(pen, 18, 19, 21, 19);
                            g.DrawLine(pen, 19.5f, 17.5f, 19.5f, 20.5f);
                            break;
                        case SkillIcon.Sword:
                            g.DrawLines(pen, new[] { new Point(7, 13), new Point(16, 4), new Point(21, 3),
                                new Point(20, 8), new Point(11, 17) });
                            g.DrawLine(pen, 5, 11, 13, 19);
                            g.DrawLine(pen, 9, 15, 4, 20);
                            g.DrawLine(pen, 3, 19, 5, 21);
                            break;
                        case SkillIcon.Target:
                            g.DrawEllipse(pen, 4, 4, 16, 16);
                            g.DrawEllipse(pen, 9, 9, 6, 6);
                            g.DrawLine(pen, 2, 12, 6, 12);
                            g.DrawLine(pen, 18, 12, 22, 12);
                            g.DrawLine(pen, 12, 2, 12, 6);
                            g.DrawLine(pen, 12, 18, 12, 22);
                            break;
                        case SkillIcon.Wind:
                            g.DrawLine(pen, 4, 8, 11, 8);
                            g.DrawBezier(pen, 11, 8, 16, 8, 13, 1, 10, 4);
                            g.DrawLine(pen, 2, 12, 19, 12);
                            g.DrawBezier(pen, 19, 12, 24, 12, 22, 5, 18, 8);
                            g.DrawLine(pen, 5, 16, 14, 16);
                            g.DrawBezier(pen, 14, 16, 19, 16, 17, 23, 13, 20);
                            break;
                        default:
                            g.DrawPolygon(pen, new[] { new Point(14, 2), new Point(4, 14), new Point(11, 14),
                                new Point(10, 22), new Point(20, 10), new Point(13, 10) });
                            break;
                    }
                }
            }
            finally { g.Restore(state); }
        }
    }
}
