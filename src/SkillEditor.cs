using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    internal sealed class SkillEditor : Form
    {
        private readonly UiTheme palette;
        private readonly List<Skill> targets;
        private readonly Skill preview = new Skill();
        private readonly ToolTip optionTips = new ToolTip();
        private readonly TextBox nameBox = new TextBox { MaxLength = 40 };
        private readonly ShortcutButton keyButton;
        private readonly NumericUpDown duration = new NumericUpDown { Minimum = 1, Maximum = 86400 };
        private readonly NumericUpDown lead = new NumericUpDown { Minimum = 0, Maximum = 86399 };
        private readonly ComboBox reserveFor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly NumericUpDown buffer = new NumericUpDown { Minimum = 0, Maximum = 86400 };
        private readonly Label hint = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true, UseMnemonic = false, Padding = new Padding(58, 4, 12, 4), Margin = new Padding(0, 4, 0, 16) };
        private readonly Button save = new Button { Text = "保存", Size = new Size(96, 36), Margin = Padding.Empty };
        public Skill Result { get; private set; }

        public SkillEditor(List<Skill> skills, Skill original, UiTheme theme = null)
        {
            palette = theme ?? UiTheme.Light;
            Disposed += (s, e) => optionTips.Dispose();
            targets = skills.Where(s => s != original).ToList();
            var others = targets.ToDictionary(s => s.Binding, s => s.Name);
            keyButton = new ShortcutButton(original == null ? Keys.None : original.Binding, others);
            Deactivate += (s, e) => keyButton.EndCapture();
            SuspendLayout();
            Text = original == null ? "添加技能" : "编辑技能";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(568, 450);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22, 18, 22, 20),
                ColumnCount = 2, RowCount = 10 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < 4; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            }
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            Controls.Add(grid);
            AddField(grid, 0, 0, "技能名", nameBox);
            AddField(grid, 1, 0, "快捷键", keyButton);
            AddField(grid, 0, 1, "持续时间（秒）", duration);
            AddField(grid, 1, 1, "提前提醒（秒）", lead);
            AddField(grid, 0, 2, "为哪个技能留用", reserveFor);
            AddField(grid, 1, 2, "操作余量（秒）", buffer);
            preview.Icon = original?.Icon ?? SkillIcon.Auto;
            preview.Color = original?.Color ?? SkillColor.Auto;
            var icons = Choices(preview.Icon, new[] { "自动", "护盾", "星光", "剑", "目标", "风", "闪电" },
                icon => preview.Icon = icon);
            var colors = Choices(preview.Color, new[] { "自动", "蓝色", "紫色", "橙色", "绿色" },
                color => { preview.Color = color; icons.Invalidate(true); });
            AddField(grid, 0, 3, "技能图标", icons);
            AddField(grid, 1, 3, "图标颜色", colors);
            grid.Controls.Add(hint, 0, 8);
            grid.SetColumnSpan(hint, 2);
            hint.Paint += (s, e) =>
            {
                int size = hint.Padding.Left * 3 / 5;
                SkillArt.Draw(e.Graphics, new Rectangle((hint.Padding.Left - size) / 2, (hint.Height - size) / 2,
                    size, size), preview, palette);
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty,
                WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "取消", Size = save.Size, Margin = new Padding(0, 0, 10, 0),
                DialogResult = DialogResult.Cancel };
            buttons.Controls.Add(save);
            buttons.Controls.Add(cancel);
            grid.Controls.Add(buttons, 0, 9);
            grid.SetColumnSpan(buttons, 2);
            CancelButton = cancel;
            AcceptButton = save;
            palette.Apply(this);
            foreach (var caption in grid.Controls.OfType<Label>()) caption.ForeColor = palette.Muted;
            palette.StyleButton(save, true);
            hint.BackColor = palette.Window;
            hint.ForeColor = palette.Text;

            nameBox.Text = original == null ? "" : original.Name;
            duration.Value = original == null ? 60 : original.Duration;
            lead.Value = original == null ? 5 : original.Lead;
            reserveFor.Items.Add("不关联");
            foreach (var target in targets)
                reserveFor.Items.Add(target.Name + "（" + KeyChoices.Label(target.Binding) + "）");
            reserveFor.SelectedIndex = targets.FindIndex(s => s.Id == original?.ReserveForId) + 1;
            buffer.Value = original?.BufferSeconds ?? 3;
            reserveFor.SelectedIndexChanged += (s, e) => RefreshHint();
            buffer.ValueChanged += (s, e) => RefreshHint();
            nameBox.TextChanged += (s, e) => RefreshHint();
            keyButton.CaptureChanged += (s, e) =>
            {
                palette.StyleButton(keyButton, keyButton.Recording);
                RefreshHint();
            };
            duration.ValueChanged += (s, e) => RefreshHint();
            lead.ValueChanged += (s, e) => RefreshHint();
            save.Click += (s, e) =>
            {
                Result = new Skill { Name = nameBox.Text.Trim(), Enabled = original == null || original.Enabled,
                    Icon = preview.Icon, Color = preview.Color,
                    Id = original?.Id ?? Guid.NewGuid(),
                    ReserveForId = reserveFor.SelectedIndex > 0 ? targets[reserveFor.SelectedIndex - 1].Id : (Guid?)null,
                    BufferSeconds = (int)buffer.Value,
                    Key = keyButton.Binding & Keys.KeyCode,
                    Modifiers = keyButton.Binding & KeyChoices.StandardModifiers,
                    WithWindowsKey = (keyButton.Binding & KeyChoices.Win) != 0,
                    Duration = (int)duration.Value, Lead = (int)lead.Value };
                DialogResult = DialogResult.OK;
            };
            RefreshHint();
            ResumeLayout();
        }

        private static void AddField(TableLayoutPanel panel, int column, int row, string caption, Control input)
        {
            int left = column == 0 ? 0 : 10;
            int right = column == 0 ? 10 : 0;
            panel.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left,
                Margin = new Padding(left, 0, right, 0) }, column, row * 2);
            input.Margin = new Padding(left, 3, right, 11);
            input.Dock = DockStyle.Fill;
            input.AccessibleName = caption;
            panel.Controls.Add(input, column, row * 2 + 1);
        }

        private void RefreshHint()
        {
            preview.Name = nameBox.Text.Trim();
            hint.Invalidate();
            buffer.Enabled = reserveFor.SelectedIndex > 0;
            save.Enabled = false;
            if (keyButton.Recording) hint.Text = keyButton.Hint;
            else if (string.IsNullOrWhiteSpace(nameBox.Text)) hint.Text = "输入希望听到的技能名。";
            else if (keyButton.Binding == Keys.None) hint.Text = "点击“录入快捷键”，按下游戏中使用的按键。";
            else if (lead.Value >= duration.Value) hint.Text = "提前量必须小于持续时间。";
            else
            {
                hint.Text = buffer.Enabled
                    ? string.Format("按键后第 {0} 秒提醒。当「{1}」剩余 CD ≤ {2} 秒时，跳过本次播报。",
                        duration.Value - lead.Value, targets[reserveFor.SelectedIndex - 1].Name, duration.Value + buffer.Value)
                    : string.Format("按键后第 {0} 秒播报“{1}”。", duration.Value - lead.Value, nameBox.Text.Trim());
                save.Enabled = true;
            }
        }

        private TableLayoutPanel Choices<T>(T selected, string[] labels, Action<T> choose)
        {
            var panel = new TableLayoutPanel { RowCount = 1, ColumnCount = labels.Length };
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            int index = 0;
            foreach (T value in Enum.GetValues(typeof(T)))
            {
                panel.ColumnStyles.Add(index == 0 ? new ColumnStyle(SizeType.Absolute, 48)
                    : new ColumnStyle(SizeType.Percent, 1));
                var option = new ArtChoice(palette, preview) { AccessibleName = labels[index], Tag = value,
                    Checked = value.Equals(selected), Margin = new Padding(index == 0 ? 0 : 3, 0, 0, 0) };
                optionTips.SetToolTip(option, index > 0 ? labels[index] :
                    typeof(T) == typeof(SkillIcon) ? "按技能名自动选择图标" : "使用图标的默认颜色");
                option.CheckedChanged += (s, e) =>
                {
                    if (!option.Checked) return;
                    choose(value);
                    hint.Invalidate();
                };
                panel.Controls.Add(option, index++, 0);
            }
            return panel;
        }

        private sealed class ArtChoice : RadioButton
        {
            private readonly UiTheme theme;
            private readonly Skill preview;

            public ArtChoice(UiTheme theme, Skill preview)
            {
                this.theme = theme;
                this.preview = preview;
                Appearance = Appearance.Button;
                Dock = DockStyle.Fill;
                Cursor = Cursors.Hand;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                int size = Math.Min(Width, Height);
                if (size < 8) return;
                int border = Checked ? Math.Max(2, size / 16) : Math.Max(1, size / 32);
                UiTheme.FillRound(g, Checked ? theme.Accent : theme.Border, ClientRectangle, size / 5);
                var inner = Rectangle.Inflate(ClientRectangle, -border, -border);
                UiTheme.FillRound(g, Checked ? theme.Selected : theme.Surface, inner, size / 5 - border);
                if (Tag is SkillIcon icon && icon != SkillIcon.Auto)
                    SkillArt.DrawGlyph(g, inner, icon, SkillArt.Ink(preview.Color, icon, theme));
                else if (Tag is SkillColor color && color != SkillColor.Auto)
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    int diameter = size / 2;
                    using (var brush = new SolidBrush(SkillArt.Ink(color, SkillIcon.Auto, theme)))
                        g.FillEllipse(brush, (Width - diameter) / 2, (Height - diameter) / 2, diameter, diameter);
                }
                else
                    TextRenderer.DrawText(g, AccessibleName, Font, inner, theme.Text, TextFormatFlags.HorizontalCenter
                        | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(inner, -2, -2));
            }
        }
    }
}
