using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    public sealed class MiniOptions
    {
        public bool TopMost { get; set; } = true;
        public int OpacityPercent { get; set; } = 95;
        public int FontSize { get; set; } = 10;
        public int? X { get; set; }
        public int? Y { get; set; }

        public MiniOptions Copy() { return (MiniOptions)MemberwiseClone(); }
    }

    internal sealed class MiniWindow : Form
    {
        private readonly MiniOptions options;
        private readonly Func<Skill, TimerDisplay> display;
        private readonly Action restoreMain;
        private readonly Action<MiniOptions> saveOptions;
        private readonly ToolbarButton listen = new ToolbarButton(Glyph.Play, "");
        private readonly Button settings = HeaderButton("迷你窗口设置", "\uE713");
        private readonly Button restore = HeaderButton("主窗口", "主窗口");
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolTip tips = new ToolTip { ShowAlways = true };
        private readonly VScrollBar scroll = new VScrollBar { AccessibleName = "滚动技能列表" };
        private readonly Font gearFont = new Font("Segoe MDL2 Assets", 12);
        private readonly Font titleFont = new Font("Microsoft YaHei UI", 10, FontStyle.Bold);
        private readonly Font labelFont = new Font("Microsoft YaHei UI", 9);
        private Font skillFont;
        private UiTheme theme;
        private Skill[] skills = new Skill[0];
        private string presetName;
        private bool listening;
        private bool clickThrough;
        private Point? dragOffset;
        private Point dragStart;
        private int headerHeight, rowHeight, visibleRows;

        public MiniWindow(MiniOptions options, UiTheme theme, Func<Skill, TimerDisplay> display,
            Action toggleListening, Action restoreMain, Action<MiniOptions> saveOptions)
        {
            this.options = options?.Copy() ?? new MiniOptions();
            this.options.OpacityPercent = Math.Max(50, Math.Min(100, this.options.OpacityPercent));
            this.options.FontSize = Math.Max(9, Math.Min(14, this.options.FontSize));
            this.display = display;
            this.restoreMain = restoreMain;
            this.saveOptions = saveOptions;

            Text = "技能语音提醒 · 迷你窗口";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            Font = labelFont;
            settings.Font = gearFont;
            tips.SetToolTip(settings, "迷你窗口设置");
            tips.SetToolTip(restore, "返回主窗口");
            listen.Click += (s, e) => toggleListening();
            settings.Click += (s, e) => menu.Show(settings, new Point(settings.Width, settings.Height),
                ToolStripDropDownDirection.BelowLeft);
            restore.Click += (s, e) => restoreMain();
            scroll.ValueChanged += (s, e) => Invalidate();
            Controls.AddRange(new Control[] { listen, settings, restore, scroll });
            BuildMenu();
            SetTheme(theme);
            ApplyOptions();
        }

        private static Button HeaderButton(string name, string text)
        {
            var button = new Button { Text = text, AccessibleName = name, Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        // Keep the game in the foreground, including when a timer repaints.
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20;
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE;
                if (clickThrough) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        public bool ClickThrough
        {
            get { return clickThrough; }
            set
            {
                if (clickThrough == value) return;
                clickThrough = value;
                listen.Visible = settings.Visible = restore.Visible = !value;
                ApplyOpacity();
                UpdateStyles();
                Invalidate();
            }
        }

        private void ApplyOpacity()
        {
            // Hit testing passes through a layered window. At exactly 1 WinForms removes WS_EX_LAYERED.
            Opacity = clickThrough && options.OpacityPercent == 100 ? 254.0 / 255 : options.OpacityPercent / 100.0;
        }

        private void BuildMenu()
        {
            var pin = new ToolStripMenuItem("始终置顶");
            pin.Click += (s, e) => { options.TopMost = !options.TopMost; ChangeOptions(); };
            menu.Opening += (s, e) => pin.Checked = options.TopMost;
            menu.Items.Add(pin);
            AddChoices("不透明度", "%", new[] { 50, 60, 70, 80, 90, 95, 100 },
                () => options.OpacityPercent, value => options.OpacityPercent = value);
            AddChoices("技能字号", " pt", new[] { 9, 10, 11, 12, 13, 14 },
                () => options.FontSize, value => options.FontSize = value);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("鼠标穿透（从托盘关闭）", null, (s, e) => ClickThrough = true);
            ContextMenuStrip = menu;
        }

        private void AddChoices(string label, string unit, int[] choices, Func<int> get, Action<int> set)
        {
            var submenu = new ToolStripMenuItem(label);
            foreach (int value in choices)
            {
                var choice = new ToolStripMenuItem(value + unit);
                submenu.DropDownOpening += (s, e) => choice.Checked = get() == value;
                choice.Click += (s, e) => { set(value); ChangeOptions(); };
                submenu.DropDownItems.Add(choice);
            }
            menu.Items.Add(submenu);
        }

        private void ChangeOptions()
        {
            ApplyOptions();
            saveOptions(options.Copy());
        }

        private void ApplyOptions()
        {
            TopMost = options.TopMost;
            ApplyOpacity();
            if (skillFont == null || skillFont.Size != options.FontSize)
            {
                skillFont?.Dispose();
                skillFont = new Font("Microsoft YaHei UI", options.FontSize);
            }
            FitToScreen();
        }

        public void SetTheme(UiTheme theme)
        {
            this.theme = theme;
            BackColor = theme.Surface;
            theme.ApplyMenu(menu);
            foreach (var item in menu.Items.OfType<ToolStripMenuItem>().Where(i => i.HasDropDownItems))
            {
                item.DropDown.BackColor = theme.Surface;
                item.DropDown.ForeColor = theme.Text;
                item.DropDown.Renderer = menu.Renderer;
            }
            listen.Theme = theme;
            listen.Invalidate();
            settings.BackColor = restore.BackColor = theme.Window;
            settings.ForeColor = theme.Muted;
            restore.ForeColor = theme.Accent;
            settings.FlatAppearance.MouseOverBackColor = restore.FlatAppearance.MouseOverBackColor = theme.Hover;
            settings.FlatAppearance.MouseDownBackColor = restore.FlatAppearance.MouseDownBackColor = theme.Selected;
            Invalidate();
        }

        public void UpdateSkills(SkillPreset preset, bool listening)
        {
            if (presetName != preset.Name) scroll.Value = 0;
            presetName = preset.Name;
            this.listening = listening;
            skills = preset.Skills.Where(skill => skill.Enabled).ToArray();
            listen.Enabled = listening || skills.Length > 0;
            listen.Symbol = listening ? Glyph.Pause : Glyph.Play;
            listen.AccessibleName = listening ? "暂停监听" : "开始监听";
            tips.SetToolTip(listen, listen.AccessibleName);
            listen.Invalidate();
            FitToScreen();
        }

        public void RefreshTimers()
        {
            if (Visible && listening && skills.Length > 0)
                Invalidate(new Rectangle(TimerLeft, headerHeight, ClientSize.Width - TimerLeft, ClientSize.Height - headerHeight));
        }

        private int Px(int value) { return (int)Math.Round(value * DeviceDpi / 96.0); }
        private int TimerLeft { get { return Px(138 + Math.Max(0, options.FontSize - 10) * 7); } }

        private void FitToScreen(bool moved = false)
        {
            if (dragOffset.HasValue || IsDisposed) return;
            bool saved = options.X.HasValue && options.Y.HasValue;
            var point = moved ? Location : saved ? new Point(options.X.Value, options.Y.Value) : MousePosition;
            // A drag spanning two monitors belongs to the screen containing most of the window.
            var work = (moved ? Screen.FromRectangle(Bounds) : Screen.FromPoint(point)).WorkingArea;
            headerHeight = Px(42);
            rowHeight = Px(42 + (options.FontSize - 10) * 3);
            int capacity = Math.Min(8, (work.Height - headerHeight - 2) / rowHeight);
            visibleRows = Math.Max(1, Math.Min(skills.Length, capacity));
            int width = Math.Min(work.Width, Px(320 + Math.Max(0, options.FontSize - 10) * 15));
            int height = headerHeight + visibleRows * rowHeight + 2;
            if (!moved && !saved) point = new Point(work.Right - width - Px(24), work.Top + Px(24));
            Bounds = new Rectangle(Math.Max(work.Left, Math.Min(point.X, work.Right - width)),
                Math.Max(work.Top, Math.Min(point.Y, work.Bottom - height)), width, height);
            if (moved || (!saved && Visible))
            {
                options.X = Left;
                options.Y = Top;
            }
            restore.SetBounds(width - Px(70), Px(5), Px(62), headerHeight - Px(10));
            settings.SetBounds(restore.Left - Px(34), Px(5), Px(32), headerHeight - Px(10));
            listen.SetBounds(settings.Left - Px(36), Px(5), Px(32), headerHeight - Px(10));
            scroll.SetBounds(width - scroll.Width - 1, headerHeight, scroll.Width, height - headerHeight - 1);
            scroll.Maximum = Math.Max(0, skills.Length - 1);
            scroll.LargeChange = visibleRows;
            scroll.Value = Math.Max(0, Math.Min(scroll.Value, skills.Length - visibleRows));
            scroll.Visible = skills.Length > visibleRows;
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) FitToScreen();
            else if (!Disposing) ClickThrough = false;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_DISPLAYCHANGE = 0x7E, WM_SETTINGCHANGE = 0x1A, WM_DPICHANGED = 0x2E0;
            base.WndProc(ref m);
            if (Visible && (m.Msg == WM_DISPLAYCHANGE || m.Msg == WM_SETTINGCHANGE || m.Msg == WM_DPICHANGED))
                FitToScreen();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < headerHeight)
            {
                dragStart = Location;
                dragOffset = e.Location;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = e.Y < headerHeight || dragOffset.HasValue ? Cursors.SizeAll : Cursors.Default;
            if (dragOffset.HasValue)
                Location = Point.Subtract(MousePosition, new Size(dragOffset.Value));
            string tip = "";
            if (!dragOffset.HasValue && e.Y < headerHeight) tip = presetName + " · 拖动标题栏移动窗口";
            else if (!dragOffset.HasValue && e.Y >= headerHeight && e.X < TimerLeft)
            {
                int index = scroll.Value + (e.Y - headerHeight) / rowHeight;
                if (index < skills.Length) tip = skills[index].Name + " · " + KeyChoices.Label(skills[index].Binding);
            }
            if (tip != tips.GetToolTip(this)) tips.SetToolTip(this, tip);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture || !dragOffset.HasValue || Disposing) return;
            dragOffset = null;
            if (dragStart == Location) return;
            FitToScreen(true);
            saveOptions(options.Copy());
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (scroll.Visible)
                scroll.Value = Math.Max(0, Math.Min(scroll.Value - Math.Sign(e.Delta), skills.Length - visibleRows));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            int width = ClientSize.Width;
            using (var border = new Pen(theme.Border))
            {
                if (e.ClipRectangle.Top < headerHeight)
                {
                    using (var fill = new SolidBrush(theme.Window))
                        g.FillRectangle(fill, 0, 0, width, headerHeight);
                    int statusX = (clickThrough ? settings.Left : listen.Left) - Px(65);
                    Glyphs.Draw(g, Glyph.Grip, theme.Muted, new Rectangle(Px(7), (headerHeight - Px(16)) / 2, Px(16), Px(16)));
                    DrawText(g, presetName, titleFont, theme.Text, Px(28), 0, statusX - Px(34), headerHeight);
                    var stateColor = listening ? theme.Green : theme.Muted;
                    UiTheme.FillRound(g, stateColor, new Rectangle(statusX, (headerHeight - Px(8)) / 2, Px(8), Px(8)), Px(4));
                    DrawText(g, listening ? "监听中" : "已暂停", labelFont, stateColor, statusX + Px(13), 0, Px(50), headerHeight);
                    if (clickThrough)
                        DrawText(g, "托盘可关闭穿透", labelFont, theme.Muted, settings.Left, 0, width - settings.Left, headerHeight);
                    g.DrawLine(border, 0, headerHeight - 1, width, headerHeight - 1);
                }
                int right = (scroll.Visible ? scroll.Left : width) - Px(12);
                if (skills.Length == 0)
                    DrawText(g, "请在主窗口勾选要监听的技能", labelFont, theme.Muted, Px(13), headerHeight, right - Px(13), rowHeight);
                for (int row = 0; row < visibleRows && scroll.Value + row < skills.Length; row++)
                {
                    var skill = skills[scroll.Value + row];
                    int top = headerHeight + row * rowHeight;
                    if (row > 0) g.DrawLine(border, Px(12), top, right, top);
                    if (e.ClipRectangle.Left < TimerLeft)
                    {
                        int side = Px(24);
                        SkillArt.Draw(g, new Rectangle(Px(12), top + (rowHeight - side) / 2, side, side), skill, theme);
                        DrawText(g, skill.Name, skillFont, theme.Text, Px(44), top, TimerLeft - Px(50), rowHeight);
                    }
                    if (right > TimerLeft)
                        display(skill).Draw(g, new Rectangle(TimerLeft, top + 1, right - TimerLeft, rowHeight - 1), skillFont, theme);
                }
                g.DrawRectangle(border, 0, 0, width - 1, ClientSize.Height - 1);
            }
        }

        private static void DrawText(Graphics g, string text, Font font, Color color, int x, int y, int width, int height)
        {
            if (width <= 0) return;
            TextRenderer.DrawText(g, text, font, new Rectangle(x, y, width, height), color, TimerDisplay.TextFlags);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
            restoreMain();
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                restoreMain();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tips.Dispose();
                menu.Dispose();
                skillFont?.Dispose();
                gearFont.Dispose();
                titleFont.Dispose();
                labelFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
