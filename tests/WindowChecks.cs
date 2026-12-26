using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SkillVoiceTimer;

internal static partial class Checks
{
    private const BindingFlags WindowMembers = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T WindowField<T>(MainWindow window, string name)
    {
        return (T)typeof(MainWindow).GetField(name, WindowMembers).GetValue(window);
    }

    private static IEnumerable<T> Descendants<T>(Control parent) where T : Control
    {
        foreach (Control child in parent.Controls)
        {
            if (child is T match) yield return match;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static ToolStripMenuItem MenuItem(ContextMenuStrip menu, string text)
    {
        return menu.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == text);
    }

    private static TimerSettings SampleWindowSettings()
    {
        var burst = new Skill { Name = "爆发", Key = Keys.B, Duration = 120,
            Icon = SkillIcon.Sword, Color = SkillColor.Orange };
        var settings = TimerSettings.FromSkills(new List<Skill>
        {
            new Skill { Name = "护盾", Key = Keys.F1, Duration = 60, Lead = 5,
                Icon = SkillIcon.Shield, Color = SkillColor.Blue },
            new Skill { Name = "增益", Key = Keys.A, Duration = 30, ReserveForId = burst.Id,
                Icon = SkillIcon.Sparkles, Color = SkillColor.Purple },
            burst,
            new Skill { Name = "陷阱", Key = Keys.Q, Modifiers = Keys.Control, Duration = 120, Lead = 10,
                Icon = SkillIcon.Target, Color = SkillColor.Green },
            new Skill { Name = "疾跑", Key = Keys.Home, Duration = 45, Lead = 3, Enabled = false,
                Icon = SkillIcon.Wind, Color = SkillColor.Blue }
        });
        settings.Current.Name = "日常刷怪";
        settings.Volume = 75;
        return settings;
    }

    private static void CheckWindowFeatures(SkillStore store)
    {
        var settings = SampleWindowSettings();
        store.Save(settings);
        using (var audio = new MemoryStream())
        using (var window = new MainWindow(store, store.Load()))
        {
            window.Show();
            Application.DoEvents();
            InstallTestVoice(window, audio);
            var start = Descendants<Button>(window).Single(button => button.Text == "开始监听");
            start.PerformClick();
            var clock = WindowField<Stopwatch>(window, "clock");
            clock.Stop();
            var now = clock.ElapsedMilliseconds;
            var timers = WindowField<SkillTimers>(window, "timers");
            // Backdate actual key presses against the frozen clock so all previews show the same deadlines.
            Press(timers, Keys.B, now - 90000);
            Press(timers, Keys.F1, now - 50000);
            timers.KeyEvent(Keys.LControlKey, false, true, now - 46000);
            Press(timers, Keys.Q, now - 46000);
            timers.KeyEvent(Keys.LControlKey, true, true, now - 46000);
            Press(timers, Keys.A, now - 30000);
            typeof(MainWindow).GetMethod("TickTimers", WindowMembers).Invoke(window, null);
            var grid = Descendants<DataGridView>(window).Single();
            var expected = new[] { "5 秒后提醒", "本轮已留用", "30 秒后提醒", "64 秒后提醒", "未勾选" };
            Check(grid.Rows.Cast<DataGridViewRow>().Select(row => row.Cells["计时状态"].Value).SequenceEqual(expected),
                "main window shows active, reserved and disabled skills with the right countdowns");

            var menu = Descendants<Button>(window).Single(button => button.AccessibleName == "主题").ContextMenuStrip;
            MenuItem(menu, "浅色").PerformClick();
            Application.DoEvents();
            Check(store.Load().Theme == ThemeMode.Light, "light theme choice is saved");
            CapturePreview(window, "SKILL_TIMER_MAIN_PREVIEW");
            MenuItem(menu, "深色").PerformClick();
            Application.DoEvents();
            Check(store.Load().Theme == ThemeMode.Dark, "dark theme choice is saved");
            CapturePreview(window, "SKILL_TIMER_DARK_PREVIEW");

            CheckMiniWindow(window, store);
            CheckReordering(grid, store, timers, now);
            CheckGridDrag(grid, store);
            CheckMiniListening(window, timers, now);
            MenuItem(menu, "跟随系统").PerformClick();
            Check(store.Load().Theme == ThemeMode.System, "returning to the system theme is saved");
            window.Close();
        }
    }

    private static IntPtr GridPoint(DataGridView grid, int row, string column, bool bottom = false)
    {
        var bounds = grid.GetCellDisplayRectangle(grid.Columns[column].Index, row, false);
        int x = bounds.Left + bounds.Width / 2;
        int y = bottom ? bounds.Bottom - 5 : bounds.Top + bounds.Height / 2;
        return (IntPtr)((y << 16) | x);
    }

    private static void CheckGridDrag(DataGridView grid, SkillStore store)
    {
        const uint down = 0x201, move = 0x200, up = 0x202;
        var start = GridPoint(grid, 0, "grip");
        var end = GridPoint(grid, 2, "grip", true);
        SendMessage(grid.Handle, down, (IntPtr)1, start);
        SendMessage(grid.Handle, move, (IntPtr)1, end);
        SendMessage(grid.Handle, up, IntPtr.Zero, end);
        Application.DoEvents();
        Check(store.Load().Current.Skills[2].Binding == Keys.F1 && ((Skill)grid.Rows[2].Tag).Binding == Keys.F1,
            "dragging the grip across rows saves the new order");
        Check(!grid.Capture, "dragging releases the mouse after dropping");
    }

    private static void CheckReordering(DataGridView grid, SkillStore store, SkillTimers timers, long now)
    {
        grid.CurrentCell = grid.Rows[0].Cells["技能名"];
        MenuItem(grid.ContextMenuStrip, "下移").PerformClick();
        var moved = store.Load();
        Check(moved.Current.Skills[1].Binding == Keys.F1 && ((Skill)grid.Rows[1].Tag).Binding == Keys.F1 &&
            moved.Current.Skills[0].ReserveForId == moved.Current.Skills[2].Id && moved.Theme == ThemeMode.Dark,
            "moving a skill down persists the order and preserves links and theme");
        grid.CurrentCell = grid.Rows[1].Cells["技能名"];
        MenuItem(grid.ContextMenuStrip, "上移").PerformClick();
        Check(store.Load().Current.Skills[0].Binding == Keys.F1 && timers.TakeDue(now + 4999) == null &&
            timers.TakeDue(now + 5000)?.Binding == Keys.F1 && timers.Status(Keys.A, now) == "本轮已留用",
            "moving back preserves the original deadline and reserved skills");
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr window, int index);

    private static bool ClickThrough(Form window)
    {
        const int extendedStyle = -20;
        const int transparent = 0x20;
        return (GetWindowLong(window.Handle, extendedStyle) & transparent) != 0;
    }

    private static void CheckMiniListening(MainWindow window, SkillTimers timers, long now)
    {
        var main = Descendants<Button>(window).Single(button => button.Text == "暂停监听");
        var tray = MenuItem(WindowField<ContextMenuStrip>(window, "trayMenu"), "暂停监听");
        Descendants<Button>(window).Single(button => button.Text == "迷你窗口").PerformClick();
        Application.DoEvents();
        var mini = Application.OpenForms.OfType<MiniWindow>().Single(form => form.Visible);
        var listen = Descendants<ToolbarButton>(mini).Single(button => button.AccessibleName == "暂停监听");
        Press(timers, Keys.F1, now);
        listen.PerformClick();
        Check(listen.Symbol == Glyph.Play && listen.AccessibleName == "开始监听" &&
            main.Text == "开始监听" && tray.Text == main.Text && timers.Status(Keys.F1, now) == "等待按键",
            "pausing from the mini window clears active timers and updates the main and tray actions");
        listen.PerformClick();
        Check(listen.Symbol == Glyph.Pause && listen.AccessibleName == "暂停监听" &&
            main.Text == "暂停监听" && tray.Text == main.Text && mini.Visible &&
            window.WindowState == FormWindowState.Minimized && timers.Status(Keys.F1, now) == "等待按键",
            "starting from the mini window waits for fresh presses without restoring the main window");
        tray.PerformClick();
        Check(listen.Symbol == Glyph.Play && listen.AccessibleName == "开始监听",
            "pausing from the tray updates the mini window");
        Descendants<Button>(mini).Single(button => button.AccessibleName == "主窗口").PerformClick();
        Application.DoEvents();
    }

    private static void CheckMiniWindow(MainWindow window, SkillStore store)
    {
        var handle = window.Handle;
        Descendants<Button>(window).Single(button => button.Text == "迷你窗口").PerformClick();
        Application.DoEvents();
        var mini = Application.OpenForms.OfType<MiniWindow>().Single(form => form.Visible);
        Check(mini.TopMost && !mini.ShowInTaskbar && window.Visible && window.ShowInTaskbar &&
            window.WindowState == FormWindowState.Minimized, "mini window stays on top with the main taskbar button available");
        CapturePreview(mini, "SKILL_TIMER_MINI_PREVIEW");
        MenuItem(mini.ContextMenuStrip, "始终置顶").PerformClick();
        MenuItem(mini.ContextMenuStrip, "不透明度").DropDownItems.OfType<ToolStripMenuItem>()
            .Single(item => item.Text == "100%").PerformClick();
        MenuItem(mini.ContextMenuStrip, "技能字号").DropDownItems.OfType<ToolStripMenuItem>()
            .Single(item => item.Text == "12 pt").PerformClick();
        var saved = store.Load().Mini;
        Check(!mini.TopMost && !saved.TopMost && saved.FontSize == 12 && saved.OpacityPercent == 100 &&
            mini.Opacity == 1, "mini window applies and saves stacking, font and opacity choices");
        var menu = WindowField<ContextMenuStrip>(window, "trayMenu");
        var toggle = MenuItem(menu, "鼠标穿透");
        var listen = Descendants<Button>(mini).Single(button => button.AccessibleName == "暂停监听");
        Check(!ClickThrough(mini), "the mini window starts with mouse interaction enabled");
        toggle.PerformClick();
        Application.DoEvents();
        Check(ClickThrough(mini) && !listen.Visible && (GetWindowLong(mini.Handle, -20) & 0x80000) != 0,
            "tray menu enables layered click-through even at full opacity");
        toggle.PerformClick();
        Application.DoEvents();
        Check(!ClickThrough(mini) && listen.Visible && mini.Opacity == 1, "tray menu restores mouse interaction and full opacity");
        toggle.PerformClick();
        SendMessage(handle, WmSysCommand, (IntPtr)ScRestore, IntPtr.Zero);
        Application.DoEvents();
        Check(!mini.Visible && window.Visible && window.WindowState == FormWindowState.Normal && window.Handle == handle,
            "native taskbar restore returns to the same main window and dismisses the mini window");
        Descendants<Button>(window).Single(button => button.Text == "迷你窗口").PerformClick();
        Application.DoEvents();
        mini = Application.OpenForms.OfType<MiniWindow>().Single(form => form.Visible);
        Check(!ClickThrough(mini), "reopening the mini window leaves the restore button reachable");
        Descendants<Button>(mini).Single(button => button.AccessibleName == "主窗口").PerformClick();
        Application.DoEvents();
        Check(!mini.Visible && window.WindowState == FormWindowState.Normal,
            "the mini window's restore button returns to the main window");
    }
}
