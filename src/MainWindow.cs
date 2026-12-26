using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    internal sealed partial class MainWindow : Form
    {
        private readonly SkillStore store;
        private TimerSettings settings;
        private List<Skill> CurrentSkills { get { return settings.Current.Skills; } }
        private readonly SkillTimers timers = new SkillTimers();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer pulse = new Timer { Interval = 100 };
        private readonly SkillGrid list;
        private readonly NotifyIcon tray = new NotifyIcon { Text = "技能语音提醒" };
        private readonly Icon appIcon = Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location);
        private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        private readonly ToolStripMenuItem trayListen = new ToolStripMenuItem("开始监听");
        private readonly ToolStripMenuItem through = new ToolStripMenuItem("鼠标穿透");
        private Voice voice;
        private MiniWindow mini;
        private UiTheme theme;
        private FormWindowState restoreState;
        private bool listening, modal, closing, updatingPresets;

        public MainWindow(SkillStore store, TimerSettings settings)
        {
            this.store = store;
            this.settings = settings;
            timers.Configure(CurrentSkills);
            list = new SkillGrid(uiFont, DisplayFor, PartnerOf);
            BuildLayout();
            presetBox.SelectedIndexChanged += (s, e) =>
            {
                if (updatingPresets || presetBox.SelectedIndex < 0 || presetBox.SelectedIndex == this.settings.ActiveIndex) return;
                var next = this.settings.Draft();
                next.ActiveIndex = presetBox.SelectedIndex;
                ApplyPresets(next, true);
            };
            volumeBox.Value = settings.Volume;
            percent.Text = settings.Volume + "%";
            volumeBox.ValueChanged += (s, e) =>
            {
                percent.Text = volumeBox.Value + "%";
                if (!volumeBox.Capture) SaveVolume();
            };
            volumeBox.MouseCaptureChanged += (s, e) => { if (!volumeBox.Capture) SaveVolume(); };
            compact.Click += (s, e) => ShowMini();
            listen.Click += (s, e) => ToggleListening();
            add.Click += (s, e) => EditSkill(null);
            preview.Click += (s, e) => PreviewSkill();
            list.CellMouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && e.RowIndex >= 0 && e.ColumnIndex == list.Columns["edit"].Index)
                    EditSkill((Skill)list.Rows[e.RowIndex].Tag);
            };
            list.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= list.Columns["技能名"].Index && e.ColumnIndex < list.Columns["edit"].Index)
                    EditSkill((Skill)list.Rows[e.RowIndex].Tag);
            };
            list.KeyDown += (s, e) =>
            {
                if (Selected == null || e.Modifiers != Keys.None) return;
                if (e.KeyCode == Keys.F2) { e.Handled = true; EditSkill(Selected); }
                if (e.KeyCode == Keys.Delete) { e.Handled = true; RemoveSkill(); }
            };
            list.Reorder += MoveSkill;
            list.SelectionChanged += (s, e) => UpdateActions();
            list.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (list.CurrentCell is DataGridViewCheckBoxCell && list.IsCurrentCellDirty)
                    list.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            list.CellValueChanged += OnSkillChecked;
            Resize += (s, e) =>
            {
                if (closing) return;
                tray.Visible = WindowState == FormWindowState.Minimized;
                if (WindowState == FormWindowState.Minimized) return;
                restoreState = WindowState;
                if (mini != null && mini.Visible) mini.Hide();
            };
            pulse.Tick += (s, e) => TickTimers();
            RefreshPresetBox();
            Populate(CurrentSkills.FirstOrDefault());
            ActiveControl = listen.Enabled ? (Control)listen : add;
            pulse.Start();
        }

        private Skill Selected { get { return list.CurrentRow?.Tag as Skill; } }

        private Skill PartnerOf(Skill skill)
        {
            return skill.ReserveForId.HasValue ? CurrentSkills.FirstOrDefault(s => s.Id == skill.ReserveForId) : null;
        }

        private TimerDisplay DisplayFor(Skill skill)
        {
            return new TimerDisplay(timers, skill, clock.ElapsedMilliseconds, listening, PartnerOf(skill));
        }

        private void Populate(Skill selected)
        {
            list.Rows.Clear();
            foreach (var skill in CurrentSkills)
            {
                var keys = KeyChoices.Label(skill.Binding);
                var timing = SkillGrid.Timing(skill);
                int index = list.Rows.Add("", skill.Enabled, skill.Name, keys, timing,
                    timers.Status(skill.Binding, clock.ElapsedMilliseconds), "编辑");
                var row = list.Rows[index];
                row.Tag = skill;
                row.Cells["grip"].ToolTipText = "拖动调整顺序";
                row.Cells["edit"].ToolTipText = "编辑技能 · 右键查看更多操作";
                row.Cells["技能键"].ToolTipText = keys;
                row.Cells["持续时间"].ToolTipText = timing;
                var partner = PartnerOf(skill);
                row.Cells["技能名"].ToolTipText = skill.Name +
                    (partner == null ? "" : Environment.NewLine + SkillGrid.LinkLabel(skill, partner));
                if (skill == selected) list.CurrentCell = row.Cells["技能名"];
            }
            RefreshListeningStatus();
            UpdateActions();
        }

        private void MoveSelected(int delta)
        {
            if (Selected != null) MoveSkill(list.CurrentRow.Index, list.CurrentRow.Index + delta);
        }

        private void MoveSkill(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= CurrentSkills.Count || to >= CurrentSkills.Count) return;
            var updated = new List<Skill>(CurrentSkills);
            var skill = updated[from];
            updated.RemoveAt(from);
            updated.Insert(to, skill);
            Apply(updated, skill);
        }

        private void SaveVolume()
        {
            if (closing || volumeBox.Value == settings.Volume) return;
            var next = settings.Draft();
            next.Volume = volumeBox.Value;
            if (!SaveSettings(next)) volumeBox.Value = settings.Volume;
        }

        private void PreviewSkill()
        {
            var selected = Selected;
            if (selected != null && OpenVoice() && !voice.Busy) Speak(selected.Name);
        }

        private void ShowMini()
        {
            if (mini == null || mini.IsDisposed)
                mini = new MiniWindow(settings.Mini, theme, DisplayFor, ToggleListening, RestoreWindow, options =>
                {
                    var next = settings.Draft();
                    next.Mini = options;
                    SaveSettings(next);
                });
            mini.UpdateSkills(settings.Current, listening);
            restoreState = WindowState;
            WindowState = FormWindowState.Minimized;
            mini.Show();
        }

        private void OnSkillChecked(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != list.Columns["enabled"].Index) return;
            var row = list.Rows[e.RowIndex];
            var skill = row.Tag as Skill;
            bool enabled = Equals(row.Cells["enabled"].Value, true);
            if (skill == null || skill.Enabled == enabled) return;

            skill.Enabled = enabled;
            try { store.Save(settings); }
            catch (Exception ex)
            {
                skill.Enabled = !enabled;
                row.Cells["enabled"].Value = skill.Enabled;
                Alert("监听选项保存失败。", ex);
                return;
            }
            timers.Configure(CurrentSkills);
            row.Cells["计时状态"].Value = timers.Status(skill.Binding, clock.ElapsedMilliseconds);
            RefreshListeningStatus();
            UpdateActions();
        }

        private void RefreshListeningStatus()
        {
            string state = listening ? "正在监听" : "监听已暂停";
            status.Text = "已勾选 " + CurrentSkills.Count(s => s.Enabled) + " / " + CurrentSkills.Count + " 个技能";
            tray.Text = state + " · " + settings.Current.Name;
            header.Invalidate();
            list.InvalidateColumn(list.Columns["计时状态"].Index);
            if (mini != null && mini.Visible) mini.UpdateSkills(settings.Current, listening);
        }

        private void UpdateActions()
        {
            preview.Enabled = Selected != null && (voice == null || !voice.Busy);
            listen.Enabled = trayListen.Enabled = listening || timers.HasEnabledBindings;
        }

        private void RestoreWindow()
        {
            WindowState = restoreState == FormWindowState.Maximized ? restoreState : FormWindowState.Normal;
            Activate();
        }

        private void EditSkill(Skill original)
        {
            modal = true;
            try
            {
                using (var editor = new SkillEditor(CurrentSkills, original, theme))
                {
                    if (editor.ShowDialog(this) != DialogResult.OK) return;
                    var updated = new List<Skill>(CurrentSkills);
                    if (original == null) updated.Add(editor.Result);
                    else updated[updated.IndexOf(original)] = editor.Result;
                    Apply(updated, editor.Result, original);
                }
            }
            finally { modal = false; }
        }

        private void RemoveSkill()
        {
            var selected = Selected;
            if (selected == null) return;
            modal = true;
            try
            {
                if (MessageBox.Show(this, "删除技能“" + selected.Name + "”？", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                var updated = settings.Current.Without(selected);
                Apply(updated, updated.FirstOrDefault());
            }
            finally { modal = false; }
        }

        private void Apply(List<Skill> updated, Skill selected, Skill edited = null)
        {
            var next = settings.Draft();
            next.Current.Skills = updated;
            if (!SaveSettings(next)) return;
            timers.Configure(CurrentSkills, edited);
            if (CurrentSkills.Count == 0 && listening) ToggleListening();
            Populate(selected);
        }

        private bool SaveSettings(TimerSettings next)
        {
            try { store.Save(next); }
            catch (Exception ex) { Alert("设置保存失败。", ex); return false; }
            settings = next;
            return true;
        }

        private void RefreshPresetBox()
        {
            updatingPresets = true;
            try
            {
                presetBox.Items.Clear();
                presetBox.Items.AddRange(settings.Presets.Select(p => p.Name).ToArray());
                presetBox.SelectedIndex = settings.ActiveIndex;
                deletePreset.Enabled = settings.Presets.Count > 1;
            }
            finally { updatingPresets = false; }
        }

        private void EditPreset(bool rename)
        {
            modal = true;
            try
            {
                using (var dialog = new PresetEditor(settings, rename, theme))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    var next = settings.Draft();
                    if (rename) next.Current.Name = dialog.PresetName;
                    else
                    {
                        var preset = new SkillPreset { Name = dialog.PresetName };
                        if (dialog.CopySkills) preset.Skills = CurrentSkills.Select(s => s.Copy()).ToList();
                        next.Presets.Add(preset);
                        next.ActiveIndex = next.Presets.Count - 1;
                    }
                    ApplyPresets(next, !rename);
                }
            }
            finally { modal = false; }
        }

        private void RemovePreset()
        {
            if (settings.Presets.Count <= 1) return;
            modal = true;
            try
            {
                if (MessageBox.Show(this, "删除预设“" + settings.Current.Name + "”及其中的技能？", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                var next = settings.Draft();
                next.Presets.RemoveAt(next.ActiveIndex);
                next.ActiveIndex = Math.Min(next.ActiveIndex, next.Presets.Count - 1);
                ApplyPresets(next, true);
            }
            finally { modal = false; }
        }

        private void ApplyPresets(TimerSettings next, bool switched)
        {
            bool saved = SaveSettings(next);
            RefreshPresetBox();
            if (!saved) return;
            if (switched)
            {
                if (voice != null) voice.Cancel();
                timers.SwitchPreset(CurrentSkills);
                if (listening)
                {
                    foreach (var key in CurrentSkills.Select(s => s.Key).Distinct())
                        if (KeyChoices.ModifierFlag(key) == Keys.None && KeyboardInput.IsDown(key))
                            timers.KeyEvent(key, false, false, clock.ElapsedMilliseconds);
                }
                Populate(CurrentSkills.FirstOrDefault());
            }
            else RefreshListeningStatus();
        }

        private bool OpenVoice()
        {
            if (voice != null) return true;
            try
            {
                voice = new Voice(action =>
                {
                    if (!closing && IsHandleCreated) BeginInvoke(action);
                });
                voice.Failed += VoiceFailed;
                return true;
            }
            catch (Exception ex) { Alert("无法开启语音播报。", ex); return false; }
        }

        private void VoiceFailed(string message)
        {
            if (listening) ToggleListening();
            if (voice != null) { voice.Dispose(); voice = null; }
            Alert("语音播报失败。", new InvalidOperationException(message));
        }

        private void Speak(string name)
        {
            try { voice.Speak(name, settings.Volume); }
            catch (Exception ex) { VoiceFailed(ex.GetBaseException().Message); }
        }

        private void ToggleListening()
        {
            if (!listening && (!timers.HasEnabledBindings || !OpenVoice())) return;
            try { KeyboardInput.Register(Handle, !listening); }
            catch (Exception ex) { Alert("键盘监听设置失败。", ex); return; }
            listening = !listening;
            if (listening)
            {
                foreach (var key in KeyChoices.SidedModifiers)
                    if (KeyboardInput.IsDown(key)) timers.KeyEvent(key, false, false, clock.ElapsedMilliseconds);
            }
            else
            {
                timers.Clear();
                if (voice != null) voice.Cancel();
            }
            listen.Symbol = listening ? Glyph.Pause : Glyph.Play;
            listen.Text = trayListen.Text = listening ? "暂停监听" : "开始监听";
            RefreshListeningStatus();
            UpdateActions();
        }

        private void Alert(string title, Exception ex)
        {
            if (WindowState == FormWindowState.Minimized) RestoreWindow();
            status.Text = title;
            MessageBox.Show(this, title + Environment.NewLine + ex.GetBaseException().Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        protected override void WndProc(ref Message m)
        {
            const int WmSettingChange = 0x001a;
            if (m.Msg == WmSettingChange && !closing && theme != null && settings.Theme == ThemeMode.System &&
                theme != UiTheme.Resolve(settings.Theme)) ApplyTheme();
            if (m.Msg == KeyboardInput.WmInput && listening)
            {
                Keys key;
                bool released;
                if (KeyboardInput.Read(m.LParam, out key, out released))
                {
                    bool listCommand = list.ContainsFocus && (key == Keys.F2 || key == Keys.Delete ||
                        (key == Keys.Space && list.CurrentCell is DataGridViewCheckBoxCell));
                    bool editingSettings = presetBox.ContainsFocus || volumeBox.ContainsFocus || listCommand ||
                        themes.Visible || presets.Visible || actions.Visible || trayMenu.Visible;
                    timers.KeyEvent(key, released, !modal && !editingSettings, clock.ElapsedMilliseconds);
                }
            }
            base.WndProc(ref m);
        }

        private void TickTimers()
        {
            long now = clock.ElapsedMilliseconds;
            if (listening)
            {
                var due = timers.TakeDue(now, !voice.Busy);
                if (due != null) Speak(due.Name);
            }
            if (mini != null && mini.Visible) mini.RefreshTimers();
            if (Visible && WindowState != FormWindowState.Minimized)
            {
                foreach (DataGridViewRow row in list.Rows)
                {
                    string current = timers.Status(((Skill)row.Tag).Binding, now);
                    var cell = row.Cells["计时状态"];
                    if (!Equals(cell.Value, current)) cell.Value = current;
                    else if (listening && row.Displayed && timers.GetState(((Skill)row.Tag).Binding, now, out _) == ReminderState.Pending)
                        list.InvalidateCell(cell);
                }
                UpdateActions();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !closing)
            {
                closing = true;
                pulse.Dispose();
                if (listening && IsHandleCreated)
                {
                    try { KeyboardInput.Register(Handle, false); }
                    catch (System.ComponentModel.Win32Exception) { /* Windows also removes the target on teardown. */ }
                }
                listening = false;
                if (voice != null) voice.Dispose();
                tray.Visible = false;
                tray.Dispose();
                appIcon?.Dispose();
                mini?.Dispose();
                trayMenu.Dispose();
                actions.Dispose();
                themes.Dispose();
                presets.Dispose();
                tips.Dispose();
                heading.Dispose();
                uiFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
