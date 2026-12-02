using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PocketCat
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool acquired;
            using (var mutex = new Mutex(true, "Local\\DeskCat.PhotoCompanion", out acquired))
            {
                if (!acquired)
                {
                    MessageBox.Show("桌宠已经在运行。双击通知区域里的爪印图标即可打开宠物库。",
                        "猫咪陪班", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try
                {
                    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskCat");
                    using (var app = new DeskCatApp(folder))
                        Application.Run(app);
                }
                catch (Exception error)
                {
                    MessageBox.Show("猫咪陪班启动失败。\r\n\r\n" + error.Message, "猫咪陪班", MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }

        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    }

    internal sealed class DeskCatApp : ApplicationContext
    {
        public readonly CatLibrary Library;
        public readonly PetScene Scene;
        private readonly PetWindow pet;
        private readonly ManagerForm manager;
        private readonly DesktopInput input;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private readonly ContextMenuStrip desktopMenu;
        private readonly Icon icon;
        private readonly System.Windows.Forms.Timer frames;
        private readonly System.Windows.Forms.Timer saveLater;
        private readonly Stopwatch time = Stopwatch.StartNew();
        private readonly ToolStripMenuItem pauseMenu;
        private readonly ToolStripMenuItem hideMenu;
        private readonly IDictionary<string, string> generationKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool savePending;
        private long lastFrame;
        public bool Exiting { get; private set; }

        public DeskCatApp(string folder)
        {
            Library = new CatLibrary(folder);
            icon = Art.AppIcon();
            Scene = new PetScene();
            pet = new PetWindow(Scene);
            pet.Icon = icon;
            pet.ResizePet(Library.Size);
            pet.Location = Library.X.HasValue && Library.Y.HasValue
                ? new Point(Library.X.Value, Library.Y.Value) : pet.DefaultPosition();
            pet.KeepOnScreen();
            pet.SetClickThrough(Library.ClickThrough);
            pet.PositionChanged += delegate(Point point)
            {
                Library.X = point.X;
                Library.Y = point.Y;
                QueueSave();
            };

            input = new DesktopInput();
            input.KeyPressed += Scene.Motion.Type;
            input.MouseMoved += Scene.Motion.MoveMouse;
            input.MousePressed += Scene.Motion.ClickMouse;

            manager = new ManagerForm(this, icon);
            menu = new ContextMenuStrip();
            menu.Items.Add("打开宠物库", null, delegate { ShowManager(); });
            pauseMenu = (ToolStripMenuItem)menu.Items.Add("暂停键鼠同步", null, delegate { SetPaused(!Library.Suspended); });
            hideMenu = (ToolStripMenuItem)menu.Items.Add("隐藏桌宠", null, delegate { ToggleVisible(); });
            menu.Items.Add("移到屏幕右下角", null, delegate { ResetPosition(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出猫咪陪班", null, delegate { Exit(); });
            desktopMenu = new ContextMenuStrip();
            desktopMenu.Items.Add("打开宠物库", null, delegate { ShowManager(); });
            desktopMenu.Items.Add("开启鼠标穿透", null, delegate { SetClickThrough(true); });
            pet.ContextMenuStrip = desktopMenu;

            tray = new NotifyIcon { Text = "猫咪陪班", Icon = icon, Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { ShowManager(); };
            frames = new System.Windows.Forms.Timer { Interval = 25 };
            frames.Tick += Frame;
            saveLater = new System.Windows.Forms.Timer { Interval = 350 };
            saveLater.Tick += delegate { FlushSave(); };

            UpdateCat(false);
            ShowManager();
            ShowPet();
            pet.Render();
        }

        public void Import(IWin32Window owner)
        {
            using (var dialog = new OpenFileDialog {
                Title = "选择宠物照片", Filter = PhotoImport.ImageFilter, Multiselect = true,
                CheckFileExists = true, RestoreDirectory = true
            })
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                var imported = new List<Cat>();
                foreach (string path in dialog.FileNames)
                {
                    using (Bitmap picture = PhotoImport.Edit(owner, path))
                    {
                        if (picture == null) continue;
                        manager.Status("正在保存宠物照片…");
                        manager.Update();
                        try
                        {
                            string name = Path.GetFileNameWithoutExtension(path);
                            imported.Add(Library.Import(name, picture));
                        }
                        catch (Exception error)
                        {
                            MessageBox.Show(owner, "这张照片未能保存。\r\n\r\n" + error.Message,
                                "导入宠物", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }

                if (imported.Count > 0)
                {
                    GenerateAnimations(owner, imported);
                    UpdateCat(true);
                    ShowPet();
                }
                else
                    manager.Status("没有新增宠物。");
            }
        }

        public void GenerateSelected(IWin32Window owner)
        {
            Cat cat = Library.Active;
            if (cat == null) return;
            GenerateAnimations(owner, new List<Cat> { cat });
            UpdateCat(false);
        }

        private void GenerateAnimations(IWin32Window owner, IList<Cat> cats)
        {
            using (var dialog = new GenerationForm(Library, cats, generationKeys, QueueSave))
            {
                dialog.ShowDialog(owner);
                manager.Status(dialog.Completed > 0
                    ? "已生成 " + dialog.Completed + " 套 AI 动作。切换宠物卡片即可观看换班。"
                    : "照片已保存在宠物库，可随时选择「生成 AI 动作」。");
            }
        }

        public void Choose(Cat cat)
        {
            if (cat.Id == Library.ActiveId) return;
            Library.ActiveId = cat.Id;
            QueueSave();
            UpdateCat(true);
            ShowPet();
            manager.Status("「" + cat.Name + "」正在值班。");
        }

        public void Rename(Cat cat, string name)
        {
            cat.Name = name;
            manager.RefreshCats();
            QueueSave();
        }

        public void Remove(Cat cat)
        {
            try
            {
                Library.Remove(cat);
                UpdateCat(true);
            }
            catch (Exception error)
            {
                MessageBox.Show(manager, error.Message, "无法移除宠物", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void SetCartoon(bool enable)
        {
            Cat cat = Library.Active;
            if (cat == null || (enable && !Library.HasAnimation(cat))) return;
            cat.Cartoon = enable;
            QueueSave();
            UpdateCat(false);
            manager.Status(enable ? "已启用 AI 动画形象。" : "已切换至照片外观。");
        }

        public void SetPaused(bool paused)
        {
            Library.Suspended = paused;
            ApplyInput();
            QueueSave();
        }

        public void SetClickThrough(bool enable)
        {
            Library.ClickThrough = enable;
            pet.SetClickThrough(enable);
            manager.RefreshOptions();
            QueueSave();
            if (enable)
                manager.Status("鼠标已可穿过桌宠。可以在设置里关闭穿透，再移动桌宠。");
        }

        public void ResizeCat(int width)
        {
            Library.Size = width;
            pet.ResizePet(width);
            pet.KeepOnScreen();
            Library.X = pet.Left;
            Library.Y = pet.Top;
            QueueSave();
        }

        public void Demo()
        {
            if (!Scene.HasCharacter) return;
            Scene.Motion.PresetDemo();
            manager.Status("正在预览敲键盘、移动鼠标和点击动作。");
        }

        public Bitmap Thumbnail(Cat cat)
        {
            using (Bitmap source = TryLoad(cat, true))
            {
                if (source == null) return null;
                var thumb = new Bitmap(84, 84);
                using (Graphics g = Graphics.FromImage(thumb))
                {
                    Art.Smooth(g);
                    g.DrawImage(source, new Rectangle(0, 0, 84, 84));
                }
                return thumb;
            }
        }

        private void UpdateCat(bool animate)
        {
            Cat cat = Library.Active;
            Bitmap[] poses = cat != null && cat.Cartoon ? Library.LoadPoses(cat) : null;
            Scene.SetCharacter(cat == null ? null : TryLoad(cat, false), poses, animate);
            hideMenu.Enabled = Scene.HasCharacter;
            if (!Scene.HasCharacter) pet.Hide();
            frames.Enabled = Scene.HasCharacter;
            ApplyInput();
            manager.RefreshCats();
            manager.Preview.Invalidate();
        }

        private Bitmap TryLoad(Cat cat, bool portrait)
        {
            try { return portrait ? Library.LoadPortrait(cat) : Library.LoadOriginal(cat); }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private void ApplyInput()
        {
            if (Library.Suspended || !Scene.HasCharacter)
                input.Stop();
            else
            {
                try { input.Start(); }
                catch (Win32Exception)
                {
                    Library.Suspended = true;
                    manager.Status("系统未能开启键鼠同步。可以关闭暂停开关重试。");
                }
            }

            pauseMenu.Text = Library.Suspended ? "恢复键鼠同步" : "暂停键鼠同步";
            manager.RefreshOptions();
        }

        private void Frame(object sender, EventArgs e)
        {
            long now = time.ElapsedTicks;
            double seconds = lastFrame == 0 ? 0.025 : (now - lastFrame) / (double)Stopwatch.Frequency;
            lastFrame = now;
            Scene.Update(Math.Min(0.09, seconds));
            if (pet.Visible) pet.Render();
            if (manager.Visible && manager.WindowState != FormWindowState.Minimized)
                manager.Preview.Invalidate();
        }

        private void ShowManager()
        {
            if (!manager.Visible) manager.Show();
            if (manager.WindowState == FormWindowState.Minimized) manager.WindowState = FormWindowState.Normal;
            manager.Activate();
        }

        private void ShowPet()
        {
            if (!Scene.HasCharacter) return;
            if (!pet.Visible) pet.Show();
            hideMenu.Text = "隐藏桌宠";
        }

        private void ToggleVisible()
        {
            if (pet.Visible)
            {
                pet.Hide();
                hideMenu.Text = "显示桌宠";
            }
            else
                ShowPet();
        }

        private void ResetPosition()
        {
            pet.Location = pet.DefaultPosition();
            Library.X = pet.Left;
            Library.Y = pet.Top;
            ShowPet();
            QueueSave();
        }

        private void QueueSave()
        {
            savePending = true;
            saveLater.Stop();
            saveLater.Start();
        }

        private void FlushSave()
        {
            saveLater.Stop();
            if (!savePending) return;
            try
            {
                Library.Save();
                savePending = false;
            }
            catch (IOException) { manager.Status("设置暂未写入磁盘。"); }
            catch (UnauthorizedAccessException) { manager.Status("没有权限保存设置。"); }
        }

        private void Exit()
        {
            Exiting = true;
            FlushSave();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                frames.Dispose();
                saveLater.Dispose();
                input.Dispose();
                tray.Visible = false;
                tray.Dispose();
                manager.Dispose();
                pet.Dispose();
                desktopMenu.Dispose();
                menu.Dispose();
                Scene.Dispose();
                icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
