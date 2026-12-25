using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SkillVoiceTimer
{
    internal sealed class SkillGrid : DataGridView
    {
        private readonly Func<Skill, TimerDisplay> display;
        private readonly Func<Skill, Skill> partnerOf;
        private readonly Font strong, detail;
        private UiTheme theme = UiTheme.Light;
        private int hoverRow = -1;
        private int dragRow = -1, insertAt = -1;
        public event Action<int, int> Reorder;

        public SkillGrid(Font font, Func<Skill, TimerDisplay> display, Func<Skill, Skill> partnerOf)
        {
            this.display = display;
            this.partnerOf = partnerOf;
            Font = font;
            strong = new Font(font, FontStyle.Bold);
            detail = new Font(font.FontFamily, Math.Max(8, font.Size - 1));
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            AccessibleName = "技能列表";
            EnableHeadersVisualStyles = false;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = AllowUserToResizeColumns = false;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            RowHeadersVisible = MultiSelect = false;
            BorderStyle = BorderStyle.None;
            CellBorderStyle = DataGridViewCellBorderStyle.None;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            ScrollBars = ScrollBars.Vertical;
            Columns.Add(new DataGridViewTextBoxColumn { Name = "grip", HeaderText = "", ReadOnly = true });
            Columns.Add(new DataGridViewCheckBoxColumn { Name = "enabled", HeaderText = "监听" });
            Columns["enabled"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            Columns.Add("技能名", "技能");
            Columns.Add("技能键", "快捷键");
            Columns.Add("持续时间", "持续 / 提前");
            Columns.Add("计时状态", "距提醒");
            Columns.Add("edit", "");
            int[] weights = { 0, 0, 182, 160, 138, 215, 0 };
            foreach (DataGridViewColumn column in Columns)
            {
                column.SortMode = DataGridViewColumnSortMode.NotSortable;
                column.ReadOnly = column.Name != "enabled";
                int weight = weights[column.Index];
                if (weight == 0) column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                else column.FillWeight = weight;
            }
            SetMetrics();
        }

        private int Px(int value) { return (int)Math.Round(value * DeviceDpi / 96.0); }

        private void SetMetrics()
        {
            ColumnHeadersHeight = Px(36);
            Columns["grip"].Width = Px(34);
            Columns["enabled"].Width = Px(54);
            Columns["edit"].Width = Px(48);
            RowTemplate.Height = Px(59);
            foreach (DataGridViewRow row in Rows) row.Height = RowTemplate.Height;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetMetrics();
        }

        public void SetTheme(UiTheme palette)
        {
            theme = palette;
            BackgroundColor = DefaultCellStyle.BackColor = theme.Surface;
            DefaultCellStyle.ForeColor = theme.Text;
            DefaultCellStyle.SelectionBackColor = theme.Selected;
            ColumnHeadersDefaultCellStyle.BackColor = theme.Window;
            Invalidate();
        }

        private static Rectangle Center(Rectangle area, int size)
        {
            return new Rectangle(area.Left + (area.Width - size) / 2, area.Top + (area.Height - size) / 2, size, size);
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            if (e.ColumnIndex < 0) { base.OnCellPainting(e); return; }
            var g = e.Graphics;
            var rect = e.CellBounds;
            bool header = e.RowIndex < 0;
            var bg = header ? theme.Window : Rows[e.RowIndex].Selected ? theme.Selected :
                hoverRow == e.RowIndex ? theme.Hover : theme.Surface;
            using (var brush = new SolidBrush(bg)) g.FillRectangle(brush, rect);
            using (var pen = new Pen(theme.Border)) g.DrawLine(pen, rect.Left, rect.Bottom - 1, rect.Right, rect.Bottom - 1);

            var name = Columns[e.ColumnIndex].Name;
            var content = Rectangle.Inflate(rect, -Px(8), 0);
            if (header)
            {
                var flags = TimerDisplay.TextFlags;
                if (name == "enabled") flags |= TextFormatFlags.HorizontalCenter;
                TextRenderer.DrawText(g, Columns[e.ColumnIndex].HeaderText, Font, content, theme.Muted, flags);
            }
            else
            {
                var skill = Rows[e.RowIndex].Tag as Skill;
                if (skill != null) DrawCell(g, name, skill, rect, content, bg);
                if (Focused && CurrentCellAddress == new Point(e.ColumnIndex, e.RowIndex) && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(rect, -2, -2), theme.Text, bg);
            }
            e.Handled = true;
        }

        private void DrawCell(Graphics g, string name, Skill skill, Rectangle rect, Rectangle content, Color bg)
        {
            var fg = skill.Enabled ? theme.Text : theme.Muted;
            switch (name)
            {
                case "grip":
                    Glyphs.Draw(g, Glyph.Grip, theme.Muted, Center(rect, Px(16)));
                    break;
                case "enabled":
                    var check = Center(rect, Px(16));
                    UiTheme.FillRound(g, skill.Enabled ? theme.Accent : theme.Muted, check, Px(4));
                    if (skill.Enabled) Glyphs.Draw(g, Glyph.Check, theme.AccentText, check);
                    else UiTheme.FillRound(g, bg, Rectangle.Inflate(check, -1, -1), Px(3));
                    break;
                case "技能名":
                    var icon = Center(rect, Px(32));
                    icon.X = content.Left;
                    SkillArt.Draw(g, icon, skill, theme);
                    var title = Rectangle.FromLTRB(icon.Right + Px(10), rect.Top, content.Right, rect.Bottom);
                    var partner = partnerOf(skill);
                    if (partner != null)
                    {
                        title.Y -= Px(10);
                        var link = title;
                        link.Y += Px(21);
                        TextRenderer.DrawText(g, LinkLabel(skill, partner), detail, link, theme.Purple, TimerDisplay.TextFlags);
                    }
                    TextRenderer.DrawText(g, skill.Name, strong, title, fg, TimerDisplay.TextFlags);
                    break;
                case "技能键":
                    DrawShortcut(g, KeyChoices.Label(skill.Binding), content, fg);
                    break;
                case "持续时间":
                    TextRenderer.DrawText(g, Timing(skill), Font, content, fg, TimerDisplay.TextFlags);
                    break;
                case "计时状态":
                    display(skill).Draw(g, content, Font, theme);
                    break;
                case "edit":
                    Glyphs.Draw(g, Glyph.Edit, theme.Muted, Center(rect, Px(17)));
                    break;
            }
        }

        public static string Timing(Skill skill) { return skill.Duration + " 秒 / " + skill.Lead + " 秒"; }
        public static string LinkLabel(Skill skill, Skill partner)
        {
            return "关联" + partner.Name + " · " + (skill.Duration + skill.BufferSeconds) + " 秒";
        }

        private void DrawShortcut(Graphics g, string label, Rectangle bounds, Color color)
        {
            var parts = label.Split(new[] { " + " }, StringSplitOptions.None);
            var widths = parts.Select(k => Math.Max(Px(27), Px(14) +
                TextRenderer.MeasureText(g, k, detail, Size.Empty, TimerDisplay.TextFlags).Width)).ToArray();
            if (widths.Sum() + Px(18) * (parts.Length - 1) > bounds.Width)
            {
                TextRenderer.DrawText(g, label, detail, bounds, color, TimerDisplay.TextFlags);
                return;
            }
            var cap = new Rectangle(bounds.Left, bounds.Top + (bounds.Height - Px(25)) / 2, 0, Px(25));
            var center = TimerDisplay.TextFlags | TextFormatFlags.HorizontalCenter;
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    cap.Width = Px(18);
                    TextRenderer.DrawText(g, "+", detail, cap, theme.Muted, center);
                    cap.X = cap.Right;
                }
                cap.Width = widths[i];
                UiTheme.FillRound(g, theme.Border, cap, Px(5));
                UiTheme.FillRound(g, theme.Window, Rectangle.Inflate(cap, -1, -1), Px(4));
                TextRenderer.DrawText(g, parts[i], detail, cap, color, center);
                cap.X = cap.Right;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            var hit = HitTest(e.X, e.Y);
            if (hit.RowIndex >= 0 && hit.ColumnIndex >= 0)
            {
                if (e.Button == MouseButtons.Right)
                    CurrentCell = Rows[hit.RowIndex].Cells["技能名"];
                if (e.Button == MouseButtons.Left && hit.ColumnIndex == Columns["grip"].Index)
                {
                    Focus();
                    CurrentCell = Rows[hit.RowIndex].Cells["技能名"];
                    dragRow = hit.RowIndex;
                    Capture = true;
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hit = HitTest(e.X, e.Y);
            if (dragRow >= 0)
            {
                Cursor = Cursors.SizeNS;
                int row = hit.RowIndex;
                if (row < 0)
                {
                    bool up = e.Y < ColumnHeadersHeight;
                    int first = FirstDisplayedScrollingRowIndex;
                    if (first < 0) return;
                    int last = Math.Min(RowCount - 1, first + DisplayedRowCount(false) - 1);
                    if (up && first > 0) FirstDisplayedScrollingRowIndex--;
                    if (!up && last < RowCount - 1) FirstDisplayedScrollingRowIndex++;
                    insertAt = up ? FirstDisplayedScrollingRowIndex : Math.Min(RowCount, last + 1);
                }
                else
                {
                    var r = GetRowDisplayRectangle(row, false);
                    insertAt = row + (e.Y >= r.Top + r.Height / 2 ? 1 : 0);
                }
                Invalidate();
                return;
            }
            base.OnMouseMove(e);
            SetHover(hit.RowIndex);
            string name = hit.ColumnIndex < 0 ? "" : Columns[hit.ColumnIndex].Name;
            Cursor = hit.RowIndex < 0 ? Cursors.Default : name == "grip" ? Cursors.SizeNS :
                name == "edit" || name == "enabled" ? Cursors.Hand : Cursors.Default;
        }

        private void SetHover(int index)
        {
            if (index == hoverRow) return;
            if (hoverRow >= 0 && hoverRow < RowCount) InvalidateRow(hoverRow);
            hoverRow = index;
            if (hoverRow >= 0) InvalidateRow(hoverRow);
        }

        protected override void OnMouseLeave(EventArgs e) { SetHover(-1); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragRow < 0) { base.OnMouseUp(e); return; }
            int from = dragRow;
            int to = insertAt > dragRow ? insertAt - 1 : insertAt;
            Capture = false;
            CancelDrag();
            if (to >= 0 && ClientRectangle.Contains(e.Location)) Reorder?.Invoke(from, to);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) CancelDrag();
        }

        private void CancelDrag()
        {
            if (dragRow < 0) return;
            dragRow = insertAt = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            using (var pen = new Pen(theme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (insertAt >= 0 && RowCount > 0)
            {
                var r = GetRowDisplayRectangle(Math.Min(insertAt, RowCount - 1), false);
                int y = insertAt == RowCount ? r.Bottom - 1 : r.Top;
                using (var pen = new Pen(theme.Accent, Px(2))) g.DrawLine(pen, 0, y, Width, y);
            }
            if (RowCount == 0)
                TextRenderer.DrawText(g, "点击「添加技能」设置快捷键和提醒时间", Font, ClientRectangle, theme.Muted,
                    TimerDisplay.TextFlags | TextFormatFlags.HorizontalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { strong?.Dispose(); detail?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
