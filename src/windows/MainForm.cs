using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ColerEye
{
    sealed class MainForm : Form
    {
        const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        const string Link = "https://github.com/K-M19/ColerEye";

        readonly ColorManager _color;
        readonly Dictionary<string, ApplicationSetting> _apps = new Dictionary<string, ApplicationSetting>(StringComparer.OrdinalIgnoreCase);
        readonly ListView _list = new ListView { Bounds = new Rectangle(7, 49, 384, 172), HideSelection = false, LargeImageList = new ImageList { ImageSize = new Size(48, 48), ColorDepth = ColorDepth.Depth32Bit } };
        readonly Label _status = new Label { Location = new Point(12, 265), AutoSize = true };
        readonly NotifyIcon _tray;
        readonly Win32.WinEventProc _onForeground;   // field keeps the delegate alive
        IntPtr _hook;
        string _switchedScreen;
        bool _startHidden;
        bool _editing;          // the settings dialog previews: focus events must not override it

        public MainForm(ColorManager color, bool minimized)
        {
            _color = color;
            _startHidden = minimized;
            Text = "ColerEye " + Application.ProductVersion;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleDimensions = new SizeF(6F, 13F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(419, 288);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;

            var group = new GroupBox { Text = "Settings", Bounds = new Rectangle(10, 12, 397, 227) };
            group.Controls.Add(MakeButton("Add", 7, 75, (s, e) => PickProcess()));
            group.Controls.Add(MakeButton("Add manually", 88, 92, (s, e) => PickFile()));
            group.Controls.Add(MakeButton("Remove", 186, 75, (s, e) => RemoveSelected()));
            group.Controls.Add(MakeButton("Save Folder", 305, 86, (s, e) => { Directory.CreateDirectory(Store.Folder); Open(Store.Folder); }));
            group.Controls.Add(_list);
            _list.DoubleClick += (s, e) => { if (_list.SelectedItems.Count > 0) Edit((string)_list.SelectedItems[0].Tag); };

            var auto = new CheckBox { Text = "Autostart ColerEye", Location = new Point(15, 245), AutoSize = true, Checked = IsAutostart() };
            auto.CheckedChanged += (s, e) => SetAutostart(auto.Checked);
            var github = new Button { Text = "GitHub", Bounds = new Rectangle(332, 242, 75, 23) };
            github.Click += (s, e) => Open(Link);
            Controls.AddRange(new Control[] { group, auto, github, _status });

            var menu = new ContextMenuStrip();
            menu.Items.Add("GitHub", null, (s, e) => Open(Link));
            menu.Items.Add("Exit", null, (s, e) => Close());
            _tray = new NotifyIcon { Icon = Icon, Text = "ColerEye", ContextMenuStrip = menu, Visible = true };
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Reveal(); };

            foreach (var a in Store.Load(color.Has("NVIDIA") && !color.Has("AMD")))
                if (a.FileName != null) _apps[a.FileName] = a;
            Reload();

            _status.Text = "Status: Good! (" + color.Describe() + ")";
            _status.ForeColor = Color.Green;

            _onForeground = (h, ev, hwnd, obj, child, thread, time) => OnForeground(hwnd);
            _hook = Win32.SetWinEventHook(3, 3, IntPtr.Zero, _onForeground, 0, 0, 0);
            if (_hook == IntPtr.Zero) { _status.Text = "Status: window hook failed"; _status.ForeColor = Color.Red; }
            SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
            _color.Reset();
        }

        // .NET no longer uses the shell by default, which URLs and folders need.
        static void Open(string target) { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }

        static Button MakeButton(string text, int x, int width, EventHandler click)
        {
            var b = new Button { Text = text, Bounds = new Rectangle(x, 20, width, 23) };
            b.Click += click;
            return b;
        }

        void OnDisplaysChanged(object sender, EventArgs e)
        {
            _color.Refresh();                              // a mode switch also resets the gamma ramp
            OnForeground(Win32.GetForegroundWindow());
        }

        void OnForeground(IntPtr hwnd)
        {
            // Events arrive asynchronously: ignore windows that already lost focus.
            if (_editing || hwnd == IntPtr.Zero || Win32.GetForegroundWindow() != hwnd) return;
            try
            {
                uint pid;
                Win32.GetWindowThreadProcessId(hwnd, out pid);
                string path = Win32.ProcessPath(pid);
                ApplicationSetting app = path == null ? null : Find(path);
                Screen screen = Screen.FromHandle(hwnd);

                if (app != null)
                {
                    if (!app.IsDefault && app.IsResolutionChangeNeeded && app.ResolutionSettings != null
                        && Win32.SetMode(screen.DeviceName, app.ResolutionSettings))
                        _switchedScreen = screen.DeviceName;
                    _color.Apply(screen, app.Look());
                }
                else
                {
                    if (_switchedScreen == screen.DeviceName) Restore();
                    _color.Apply(screen, new ColorFilter());
                }
            }
            catch (Exception ex) { Log.Write(ex.ToString()); }
        }

        ApplicationSetting Find(string path)
        {
            ApplicationSetting app;
            if (_apps.TryGetValue(path, out app)) return app;
            // Same executable name in another folder (game updated or moved).
            string name = Path.GetFileNameWithoutExtension(path);
            foreach (var a in _apps.Values)
                if (string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }

        void Restore()
        {
            if (_switchedScreen == null) return;
            Win32.RestoreMode(_switchedScreen);
            _switchedScreen = null;
        }

        void Reload()
        {
            _list.Items.Clear();
            _list.LargeImageList.Images.Clear();
            foreach (var a in _apps.Values)
            {
                // Keep entries whose file is missing (unplugged drive) instead of deleting them.
                using (var icon = File.Exists(a.FileName) ? Icon.ExtractAssociatedIcon(a.FileName) : (Icon)SystemIcons.Application.Clone())
                    _list.LargeImageList.Images.Add(icon.ToBitmap());
                _list.Items.Add(new ListViewItem(a.Name, _list.LargeImageList.Images.Count - 1) { Tag = a.FileName });
            }
        }

        void PickProcess()
        {
            using (var dialog = new ProcessPicker())
                if (dialog.ShowDialog(this) == DialogResult.OK) Edit(dialog.SelectedPath);
        }

        void PickFile()
        {
            using (var dialog = new OpenFileDialog { Filter = "Programs (*.exe)|*.exe|All files|*.*" })
                if (dialog.ShowDialog(this) == DialogResult.OK) Edit(dialog.FileName);
        }

        void Edit(string path)
        {
            ApplicationSetting setting;
            _apps.TryGetValue(path, out setting);
            _editing = true;
            try
            {
                using (var dialog = new SettingsForm(path, setting, _color.CanDesaturate ? 0 : 100, Preview))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    _apps[path] = dialog.Result;
                }
            }
            finally { _editing = false; _color.Reset(); }
            Store.Save(new List<ApplicationSetting>(_apps.Values));
            Reload();
        }

        void Preview(Control window, ColorFilter look)
        {
            if (look == null) _color.Reset();
            else _color.Apply(Screen.FromControl(window), look);
        }

        void RemoveSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            foreach (ListViewItem item in _list.SelectedItems) _apps.Remove((string)item.Tag);
            Store.Save(new List<ApplicationSetting>(_apps.Values));
            Reload();
        }

        static bool IsAutostart()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                var value = key == null ? null : key.GetValue("ColerEye") as string;
                if (value == null) return false;
                // Refresh the path if the exe was moved.
                if (value != StartCommand) SetAutostart(true);
                return true;
            }
        }

        static string StartCommand { get { return "\"" + Application.ExecutablePath + "\" -minimized"; } }

        static void SetAutostart(bool on)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) key.SetValue("ColerEye", StartCommand);
                    else key.DeleteValue("ColerEye", false);
                }
            }
            catch (Exception ex) { Log.Write("Autostart: " + ex.Message); }
        }

        void Reveal()
        {
            _startHidden = false;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden)
            {
                if (!IsHandleCreated) CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized) Hide();
        }

        // Dispose also runs when the window was never shown (-minimized).
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
                if (_hook != IntPtr.Zero) Win32.UnhookWinEvent(_hook);
                _hook = IntPtr.Zero;
                Restore();
                _tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
