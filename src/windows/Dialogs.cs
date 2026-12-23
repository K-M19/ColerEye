using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ColerEye
{
    abstract class Dialog : Form
    {
        protected Dialog(string title, int width, int height)
        {
            Text = title;
            AutoScaleDimensions = new SizeF(6F, 13F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(width, height);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
        }
    }

    sealed class SettingsForm : Dialog
    {
        internal ApplicationSetting Result { get; private set; }

        public SettingsForm(string path, ApplicationSetting current, int minimum) : base("ColerEye App Setting", 270, 266)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var picture = new PictureBox { Bounds = new Rectangle(12, 9, 48, 48), SizeMode = PictureBoxSizeMode.Zoom };
            if (File.Exists(path)) using (var icon = Icon.ExtractAssociatedIcon(path)) picture.Image = icon.ToBitmap();
            var title = new Label { Text = "Settings for \"" + name + "\"", Location = new Point(66, 9), AutoSize = true, MaximumSize = new Size(190, 0) };

            int start = Math.Max(minimum, Math.Min(Levels.Max, current == null ? 100 : current.IngameLevel));
            var level = new TrackBar { Minimum = minimum, Maximum = Levels.Max, TickFrequency = 10, Value = start, Bounds = new Rectangle(8, 20, 180, 45) };
            var percent = new Label { Text = start + "%", Location = new Point(195, 26), AutoSize = true };
            level.ValueChanged += (s, e) => percent.Text = level.Value + "%";
            var levelBox = new GroupBox { Text = "Ingame ColerEye Level", Bounds = new Rectangle(12, 63, 246, 72) };
            levelBox.Controls.AddRange(new Control[] { level, percent });

            var modes = new ComboBox { Bounds = new Rectangle(6, 57, 234, 21), DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            foreach (var m in Win32.Modes(Screen.PrimaryScreen.DeviceName)) modes.Items.Add(m);
            var change = new CheckBox { Text = "Change Resolution when Ingame", Location = new Point(6, 34), AutoSize = true };
            change.CheckedChanged += (s, e) => modes.Enabled = change.Checked;
            if (current != null)
            {
                if (current.ResolutionSettings != null) modes.SelectedItem = current.ResolutionSettings;
                change.Checked = current.IsResolutionChangeNeeded;
            }
            var note = new Label { Text = "For (Borderless) Windowed Mode players only!", Location = new Point(4, 18), AutoSize = true, Font = new Font(Font, FontStyle.Italic) };
            var modeBox = new GroupBox { Text = "Ingame Resolution", Bounds = new Rectangle(12, 141, 246, 84) };
            modeBox.Controls.AddRange(new Control[] { note, change, modes });

            var save = new Button { Text = "Save", Bounds = new Rectangle(100, 231, 75, 23), DialogResult = DialogResult.OK };
            save.Click += (s, e) => Result = new ApplicationSetting
            {
                Name = name,
                FileName = path,
                IngameLevel = level.Value,
                IsResolutionChangeNeeded = change.Checked && modes.SelectedItem != null,
                ResolutionSettings = (DisplayMode)modes.SelectedItem
            };
            AcceptButton = save;
            Controls.AddRange(new Control[] { picture, title, levelBox, modeBox, save });
        }
    }

    sealed class ProcessPicker : Dialog
    {
        internal string SelectedPath { get; private set; }

        readonly ListView _list = new ListView { Bounds = new Rectangle(12, 41, 615, 236), View = View.Details, FullRowSelect = true, MultiSelect = false, SmallImageList = new ImageList { ColorDepth = ColorDepth.Depth32Bit } };

        public ProcessPicker() : base("ColerEye Process Explorer", 639, 289)
        {
            _list.Columns.Add("Programs", 160);
            _list.Columns.Add("Full Path", 430);
            _list.DoubleClick += (s, e) =>
            {
                if (_list.SelectedItems.Count == 0) return;
                SelectedPath = (string)_list.SelectedItems[0].Tag;
                DialogResult = DialogResult.OK;
            };
            var reload = new Button { Text = "Reload Processes", Bounds = new Rectangle(12, 12, 119, 23) };
            reload.Click += (s, e) => Fill();
            Controls.AddRange(new Control[] { reload, _list });
            Fill();
        }

        void Fill()
        {
            _list.Items.Clear();
            _list.SmallImageList.Images.Clear();
            int self;
            using (var me = Process.GetCurrentProcess()) self = me.Id;
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    if (p.Id == self || p.MainWindowHandle == IntPtr.Zero) continue;
                    string path = Win32.ProcessPath((uint)p.Id);
                    if (path == null || !File.Exists(path)) continue;
                    using (var icon = Icon.ExtractAssociatedIcon(path)) _list.SmallImageList.Images.Add(icon.ToBitmap());
                    var item = new ListViewItem(Path.GetFileNameWithoutExtension(path), _list.SmallImageList.Images.Count - 1) { Tag = path };
                    item.SubItems.Add(path);
                    _list.Items.Add(item);
                }
        }
    }
}
