using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    internal sealed class PresetEditor : Form
    {
        private readonly TextBox nameBox = new TextBox { MaxLength = 40, Dock = DockStyle.Fill, AccessibleName = "预设名称" };
        private readonly CheckBox copy = new CheckBox { AutoSize = true, Checked = true };
        public string PresetName { get { return nameBox.Text.Trim(); } }
        public bool CopySkills { get { return copy.Checked; } }

        public PresetEditor(TimerSettings settings, bool rename, UiTheme theme = null)
        {
            theme = theme ?? UiTheme.Light;
            SuspendLayout();
            Text = rename ? "重命名预设" : "新建预设";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            ClientSize = new Size(398, rename ? 174 : 208);
            var layout = new TableLayoutPanel { Padding = new Padding(22, 18, 22, 20), ColumnCount = 1,
                Dock = DockStyle.Fill };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            if (!rename) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            Controls.Add(layout);
            layout.Controls.Add(new Label { Text = "预设名称", Margin = Padding.Empty, Anchor = AnchorStyles.Left, AutoSize = true });
            nameBox.Margin = new Padding(0, 3, 0, 5);
            layout.Controls.Add(nameBox);
            if (!rename)
            {
                copy.Text = "复制当前预设的技能、联动和勾选状态";
                copy.Anchor = AnchorStyles.Left;
                copy.Margin = Padding.Empty;
                layout.Controls.Add(copy);
            }
            var feedback = new Label { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
            layout.Controls.Add(feedback);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty,
                WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
            var save = new Button { Text = rename ? "保存" : "创建", Size = new Size(96, 36), Margin = Padding.Empty,
                DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "取消", Size = save.Size, Margin = new Padding(0, 0, 10, 0),
                DialogResult = DialogResult.Cancel };
            buttons.Controls.AddRange(new Control[] { save, cancel });
            layout.Controls.Add(buttons);
            CancelButton = cancel;
            AcceptButton = save;
            theme.Apply(this);
            theme.StyleButton(save, true);
            feedback.ForeColor = theme.Orange;
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var preset in settings.Presets)
                if (!rename || preset != settings.Current) existing.Add(preset.Name);
            nameBox.TextChanged += (s, e) =>
            {
                bool duplicate = existing.Contains(PresetName);
                feedback.Text = duplicate ? "这个名称已经被使用。" : "";
                save.Enabled = PresetName.Length > 0 && !duplicate;
            };
            save.Enabled = false;
            nameBox.Text = rename ? settings.Current.Name : "";
            Shown += (s, e) => { nameBox.Focus(); nameBox.SelectAll(); };
            ResumeLayout();
        }
    }
}
