using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    internal sealed partial class MainWindow
    {
        private readonly TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        private readonly Panel header = Section(), toolbar = Section(), footer = Section();
        private readonly ToolbarButton appearance = new ToolbarButton(Glyph.Moon, "") { AccessibleName = "主题" };
        private readonly ToolbarButton compact = new ToolbarButton(Glyph.Mini, "迷你窗口");
        private readonly ToolbarButton manage = new ToolbarButton(Glyph.More, "") { AccessibleName = "管理预设" };
        private readonly ToolbarButton add = new ToolbarButton(Glyph.Add, "添加技能");
        private readonly ToolbarButton listen = new ToolbarButton(Glyph.Play, "开始监听", true);
        private readonly ToolbarButton preview = new ToolbarButton(Glyph.Speaker, "试听");
        private readonly PresetSelector presetBox = new PresetSelector { DropDownStyle = ComboBoxStyle.DropDownList,
            DrawMode = DrawMode.OwnerDrawFixed, FlatStyle = FlatStyle.Flat, AccessibleName = "当前预设" };
        private readonly VolumeSlider volumeBox = new VolumeSlider();
        private readonly Label volumeLabel = new Label { Text = "语音音量", TextAlign = ContentAlignment.MiddleRight };
        private readonly Label percent = new Label { TextAlign = ContentAlignment.MiddleRight };
        private readonly Label status = new Label { TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly ContextMenuStrip presets = new ContextMenuStrip(), themes = new ContextMenuStrip(),
            actions = new ContextMenuStrip();
        private readonly ToolStripMenuItem deletePreset = new ToolStripMenuItem("删除预设");
        private readonly ToolTip tips = new ToolTip();
        private readonly Font heading = new Font("Microsoft YaHei UI", 13, FontStyle.Bold);
        private readonly Font uiFont = new Font("Microsoft YaHei UI", 10);

        private static Panel Section()
        {
            return new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        }

        private int Px(int value) { return (int)Math.Round(value * DeviceDpi / 96.0); }

        private void BuildLayout()
        {
            SuspendLayout();
            Text = "技能语音提醒";
            tray.Icon = Icon = appIcon ?? SystemIcons.Application;
            AutoScaleMode = AutoScaleMode.None;
            Font = uiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Px(900), Px(532));
            MinimumSize = SizeFromClientSize(new Size(Px(744), Px(358)));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(60)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(68)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(64)));
            Controls.Add(layout);
            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(toolbar, 0, 1);
            list.Margin = new Padding(Px(20), 0, Px(20), 0);
            layout.Controls.Add(list, 0, 2);
            layout.Controls.Add(footer, 0, 3);

            header.Controls.AddRange(new Control[] { appearance, compact });
            header.Paint += DrawHeading;
            header.Resize += (s, e) =>
            {
                Place(compact, header.Width - Px(136), 116);
                Place(appearance, compact.Left - Px(46), 36);
            };
            toolbar.Controls.AddRange(new Control[] { presetBox, manage, add, listen });
            presetBox.ItemHeight = Px(28);
            presetBox.DropDownWidth = Px(300);
            presetBox.DrawItem += DrawPreset;
            toolbar.Resize += (s, e) =>
            {
                presetBox.SetBounds(Px(20), (toolbar.Height - presetBox.Height) / 2, Px(204), presetBox.Height);
                Place(manage, presetBox.Right + Px(8), 36);
                Place(listen, toolbar.Width - Px(138), 118);
                Place(add, listen.Left - Px(124), 114);
            };
            footer.Controls.AddRange(new Control[] { status, preview, volumeLabel, volumeBox, percent });
            footer.Resize += (s, e) =>
            {
                Place(percent, footer.Width - Px(66), 46);
                Place(volumeBox, percent.Left - Px(142), 142);
                Place(volumeLabel, volumeBox.Left - Px(84), 78);
                Place(preview, volumeLabel.Left - Px(104), 90);
                status.SetBounds(Px(20), 0, Math.Max(0, preview.Left - Px(36)), footer.Height);
            };
            tips.SetToolTip(appearance, "主题 · 跟随系统、浅色或深色");
            tips.SetToolTip(compact, "仅显示已勾选的技能，点击任务栏可回到主窗口");
            tips.SetToolTip(manage, "管理预设 · 新建、重命名或删除");
            tips.SetToolTip(preview, "试听选中的技能");
            tips.SetToolTip(volumeBox, "拖动调整音量，也可以用方向键微调");
            ConfigureMenus();
            ApplyTheme();
            ResumeLayout(true);
        }

        private void Place(Control control, int left, int width)
        {
            int height = Px(36);
            control.SetBounds(left, (control.Parent.Height - height) / 2, Px(width), height);
        }

        private void DrawHeading(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            int top = (header.Height - Px(34)) / 2;
            var tile = new Rectangle(Px(20), top, Px(34), Px(34));
            UiTheme.FillRound(g, UiTheme.Light.Accent, tile, Px(9));
            Glyphs.Draw(g, Glyph.Watch, Color.White, Rectangle.Inflate(tile, -Px(6), -Px(6)));
            var title = new Rectangle(tile.Right + Px(11), 0, Px(130), header.Height);
            TextRenderer.DrawText(g, Text, heading, title, theme.Text, TimerDisplay.TextFlags);
            int x = title.X + TimerDisplay.Measure(g, Text, heading) + Px(18);
            var color = listening ? theme.Green : theme.Muted;
            UiTheme.FillRound(g, color, new Rectangle(x, header.Height / 2 - Px(4), Px(8), Px(8)), Px(4));
            TextRenderer.DrawText(g, listening ? "监听中" : "已暂停", Font,
                new Rectangle(x + Px(15), 0, Px(92), header.Height), color, TimerDisplay.TextFlags);
            using (var pen = new Pen(theme.Border)) g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        }

        private void DrawPreset(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= presetBox.Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(selected ? theme.Selected : theme.Window)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, (string)presetBox.Items[e.Index], Font,
                Rectangle.Inflate(e.Bounds, -Px(8), 0), theme.Text, TimerDisplay.TextFlags);
            if (presetBox.Focused && ShowFocusCues) e.DrawFocusRectangle();
        }

        private void ConfigureMenus()
        {
            themes.Items.Add("跟随系统", null, (s, e) => ChooseTheme(ThemeMode.System));
            themes.Items.Add("浅色", null, (s, e) => ChooseTheme(ThemeMode.Light));
            themes.Items.Add("深色", null, (s, e) => ChooseTheme(ThemeMode.Dark));
            appearance.ContextMenuStrip = themes;
            appearance.Click += (s, e) => themes.Show(appearance, 0, appearance.Height);
            presets.Items.Add("新建预设", null, (s, e) => EditPreset(false));
            presets.Items.Add("重命名", null, (s, e) => EditPreset(true));
            presets.Items.Add(deletePreset);
            deletePreset.Click += (s, e) => RemovePreset();
            manage.ContextMenuStrip = presets;
            manage.Click += (s, e) => presets.Show(manage, 0, manage.Height);
            actions.Items.Add("编辑", null, (s, e) => EditSkill(Selected));
            var test = actions.Items.Add("试听", null, (s, e) => PreviewSkill());
            actions.Items.Add(new ToolStripSeparator());
            var up = actions.Items.Add("上移", null, (s, e) => MoveSelected(-1));
            var down = actions.Items.Add("下移", null, (s, e) => MoveSelected(1));
            actions.Items.Add(new ToolStripSeparator());
            actions.Items.Add("删除", null, (s, e) => RemoveSkill());
            actions.Opening += (s, e) =>
            {
                if (Selected == null) { e.Cancel = true; return; }
                int index = list.CurrentRow.Index;
                up.Enabled = index > 0;
                down.Enabled = index < CurrentSkills.Count - 1;
                test.Enabled = preview.Enabled;
            };
            list.ContextMenuStrip = actions;
            trayMenu.Items.Add("打开主窗口", null, (s, e) => RestoreWindow());
            trayMenu.Items.Add(trayListen);
            trayMenu.Items.Add(through);
            trayMenu.Items.Add("退出", null, (s, e) => Close());
            trayListen.Click += (s, e) => ToggleListening();
            through.Click += (s, e) =>
            {
                if (mini != null && mini.Visible) mini.ClickThrough = !mini.ClickThrough;
            };
            trayMenu.Opening += (s, e) =>
            {
                through.Visible = mini != null && mini.Visible;
                through.Checked = through.Visible && mini.ClickThrough;
            };
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += (s, e) => RestoreWindow();
        }

        private void ChooseTheme(ThemeMode mode)
        {
            var next = settings.Draft();
            next.Theme = mode;
            if (SaveSettings(next)) ApplyTheme();
        }

        private void ApplyTheme()
        {
            theme = UiTheme.Resolve(settings.Theme);
            if (IsHandleCreated) theme.ApplyTitleBar(this);
            layout.BackColor = toolbar.BackColor = footer.BackColor = BackColor = theme.Surface;
            presetBox.Theme = theme;
            presetBox.BackColor = header.BackColor = theme.Window;
            presetBox.ForeColor = percent.ForeColor = ForeColor = theme.Text;
            volumeLabel.ForeColor = status.ForeColor = theme.Muted;
            volumeBox.Theme = theme;
            appearance.Symbol = theme.IsDark ? Glyph.Sun : Glyph.Moon;
            foreach (var button in new[] { appearance, compact, manage, add, listen, preview }) button.Theme = theme;
            for (int i = 0; i < themes.Items.Count; i++)
                ((ToolStripMenuItem)themes.Items[i]).Checked = i == (int)settings.Theme;
            foreach (var menu in new[] { themes, presets, actions, trayMenu }) theme.ApplyMenu(menu);
            list.SetTheme(theme);
            mini?.SetTheme(theme);
            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            theme?.ApplyTitleBar(this);
        }
    }
}
