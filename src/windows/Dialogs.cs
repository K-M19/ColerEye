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

        public SettingsForm(string path, ApplicationSetting current, int minimum, Action<Control, ColorFilter> preview)
            : base("ColerEye App Setting", 270, 415)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var picture = new PictureBox { Bounds = new Rectangle(12, 9, 48, 48), SizeMode = PictureBoxSizeMode.Zoom };
            if (File.Exists(path)) using (var icon = Icon.ExtractAssociatedIcon(path)) picture.Image = icon.ToBitmap();
            var title = new Label { Text = "Settings for \"" + name + "\"", Location = new Point(66, 9), AutoSize = true, MaximumSize = new Size(190, 0) };

            int start = Math.Max(minimum, Math.Min(Levels.Max, current == null ? 100 : current.IngameLevel));
            var level = new TrackBar { Minimum = minimum, Maximum = Levels.Max, TickFrequency = 10, Value = start, Bounds = new Rectangle(8, 20, 180, 45) };
            var percent = new Label { Text = start + "%", Location = new Point(195, 26), AutoSize = true };
            level.ValueChanged += (s, e) => percent.Text = level.Value + "%";
            var filter = current != null && current.Filter != null ? current.Filter.Clone().Clamp() : new ColorFilter { Saturation = start };
            var levelBox = new GroupBox { Text = "Ingame ColerEye", Bounds = new Rectangle(12, 63, 246, 130) };
            var defaultMode = new RadioButton { Text = "Default (disable all)", Location = new Point(8, 18), AutoSize = true };
            var saturationOnly = new RadioButton { Text = "Saturation only", Location = new Point(8, 43), AutoSize = true };
            var useFilter = new RadioButton { Text = "Color filter", Location = new Point(8, 93), AutoSize = true };
            var configure = new Button { Text = "Filter settings…", Bounds = new Rectangle(120, 93, 112, 23) };
            level.Bounds = new Rectangle(8, 61, 180, 28);
            percent.Location = new Point(195, 66);
            // Radio buttons only uncheck each other once they share a parent.
            levelBox.Controls.AddRange(new Control[] { defaultMode, saturationOnly, level, percent, useFilter, configure });
            bool isDefault = current != null && current.IsDefault;
            bool filterOn = current != null && current.UseFilter;
            defaultMode.Checked = isDefault;
            useFilter.Checked = !isDefault && filterOn;
            saturationOnly.Checked = !isDefault && !filterOn;
            configure.Click += (s, e) =>
            {
                using (var dialog = new FilterForm(filter, preview))
                    if (dialog.ShowDialog(this) == DialogResult.OK) filter = dialog.Result;
                preview(this, null);
            };

            var modes = new ComboBox { Bounds = new Rectangle(6, 57, 234, 21), DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            foreach (var m in Win32.Modes(Screen.PrimaryScreen.DeviceName)) modes.Items.Add(m);
            var change = new CheckBox { Text = "Change Resolution when Ingame", Location = new Point(6, 34), AutoSize = true };
            if (current != null)
            {
                if (current.ResolutionSettings != null) modes.SelectedItem = current.ResolutionSettings;
                change.Checked = current.IsResolutionChangeNeeded;
            }
            var note = new Label { Text = "For (Borderless) Windowed Mode players only!", Location = new Point(4, 18), AutoSize = true, Font = new Font(Font, FontStyle.Italic) };
            var modeBox = new GroupBox { Text = "Ingame Resolution", Bounds = new Rectangle(12, 199, 246, 84) };
            modeBox.Controls.AddRange(new Control[] { note, change, modes });

            Action updateMode = () =>
            {
                bool disabled = defaultMode.Checked;
                configure.Enabled = !disabled && useFilter.Checked;
                level.Enabled = !disabled && !useFilter.Checked;
                change.Enabled = !disabled;
                modes.Enabled = !disabled && change.Checked;
            };
            useFilter.CheckedChanged += (s, e) => updateMode();
            defaultMode.CheckedChanged += (s, e) => updateMode();
            change.CheckedChanged += (s, e) => updateMode();
            updateMode();

            var save = new Button { Text = "Save", Bounds = new Rectangle(100, 383, 75, 23), DialogResult = DialogResult.OK };
            save.Click += (s, e) => Result = new ApplicationSetting
            {
                Name = name,
                FileName = path,
                IngameLevel = level.Value,
                UseFilter = !defaultMode.Checked && useFilter.Checked,
                Filter = filter,
                IsDefault = defaultMode.Checked,
                IsResolutionChangeNeeded = !defaultMode.Checked && change.Checked && modes.SelectedItem != null,
                ResolutionSettings = (DisplayMode)modes.SelectedItem
            };
            AcceptButton = save;

            // Profiles: type a name and save, or pick a saved one to use it for this app.
            var names = new ComboBox { Bounds = new Rectangle(8, 20, 230, 21), MaxLength = 80 };
            Action refresh = () =>
            {
                string typed = names.Text;
                names.Items.Clear();
                names.Items.AddRange(Profile.Names().ToArray());
                names.Text = typed;
            };
            Func<Profile> gather = () => new Profile { UseFilter = useFilter.Checked, Level = level.Value, Filter = filter.Clone() };
            Action<Profile> use = p =>
            {
                filter = p.Filter.Clone();
                level.Value = Math.Max(level.Minimum, Math.Min(level.Maximum, p.Level));
                defaultMode.Checked = false;
                useFilter.Checked = p.UseFilter;
                saturationOnly.Checked = !p.UseFilter;
                updateMode();
            };
            names.SelectionChangeCommitted += (s, e) =>
            {
                var chosen = names.SelectedItem as string;
                if (chosen != null) Try(() => use(Profile.Load(Profile.PathOf(chosen))));
            };

            var saveProfile = new Button { Text = "Save profile", Bounds = new Rectangle(8, 49, 82, 23) };
            saveProfile.Click += (s, e) =>
            {
                string chosen = Profile.SafeName(names.Text);
                if (chosen.Length == 0) { Warn("Type a name for the profile first."); names.Focus(); return; }
                if (!Confirm(chosen)) return;
                if (!Try(() => gather().Save(Profile.PathOf(chosen)))) return;
                refresh();
                names.Text = chosen;
                MessageBox.Show(this, "Saved profile \"" + chosen + "\".", "ColerEye");
            };
            var import = new Button { Text = "Import…", Bounds = new Rectangle(94, 49, 70, 23) };
            import.Click += (s, e) =>
            {
                using (var open = new OpenFileDialog { Filter = FileFilter })
                {
                    if (open.ShowDialog(this) != DialogResult.OK) return;
                    Try(() =>
                    {
                        var p = Profile.Load(open.FileName);
                        string chosen = Profile.SafeName(Path.GetFileNameWithoutExtension(open.FileName));
                        if (chosen.Length == 0) chosen = "Imported";
                        string target = Profile.PathOf(chosen);
                        // Importing a file that already is the stored profile needs no copy.
                        if (!string.Equals(Path.GetFullPath(open.FileName), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                        {
                            if (!Confirm(chosen)) return;
                            p.Save(target);
                        }
                        use(p);
                        refresh();
                        names.Text = chosen;
                    });
                }
            };
            var export = new Button { Text = "Export…", Bounds = new Rectangle(168, 49, 70, 23) };
            export.Click += (s, e) =>
            {
                string chosen = Profile.SafeName(names.Text);
                using (var target = new SaveFileDialog { Filter = FileFilter, DefaultExt = "colereye", FileName = chosen.Length > 0 ? chosen : title.Text.Replace("Settings for ", "").Trim('"') })
                    if (target.ShowDialog(this) == DialogResult.OK) Try(() => gather().Save(target.FileName));
            };
            var profileBox = new GroupBox { Text = "Profile", Bounds = new Rectangle(12, 291, 246, 82) };
            profileBox.Controls.AddRange(new Control[] { names, saveProfile, import, export });
            refresh();

            Controls.AddRange(new Control[] { picture, title, levelBox, modeBox, profileBox, save });
        }

        const string FileFilter = "ColerEye profile (*.colereye)|*.colereye|All files|*.*";

        void Warn(string message) { MessageBox.Show(this, message, "ColerEye", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        bool Confirm(string name)
        {
            return !File.Exists(Profile.PathOf(name)) || MessageBox.Show(this, "Replace the profile \"" + name + "\"?", "ColerEye",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        // A broken file or a blocked folder is reported, never a crash.
        bool Try(Action action)
        {
            try { action(); return true; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                Log.Write("Profile: " + ex.Message);
                Warn(ex.Message);
                return false;
            }
        }
    }

    sealed class FilterForm : Dialog
    {
        internal ColorFilter Result { get; private set; }
        bool _loading;

        public FilterForm(ColorFilter current, Action<Control, ColorFilter> preview) : base("ColerEye Filter", 360, 500)
        {
            Result = current.Clone();
            var bars = new TrackBar[ColorFilter.Sliders.Length];
            var values = new Label[bars.Length];
            var presets = new ComboBox { Bounds = new Rectangle(100, 10, 248, 21), DropDownStyle = ComboBoxStyle.DropDownList };
            var effects = new ComboBox { Bounds = new Rectangle(100, 40, 248, 21), DropDownStyle = ComboBoxStyle.DropDownList };
            presets.Items.AddRange(ColorFilter.PresetNames);
            effects.Items.AddRange(ColorFilter.EffectNames);
            var live = new CheckBox { Text = "Live preview", Location = new Point(12, 438), AutoSize = true, Checked = true };

            Action show = () => preview(this, live.Checked ? Result : null);
            Action load = () =>
            {
                _loading = true;
                for (int i = 0; i < bars.Length; i++)
                {
                    bars[i].Value = ColorFilter.Sliders[i].Get(Result);
                    values[i].Text = bars[i].Value.ToString();
                }
                effects.SelectedIndex = (int)Result.Effect;
                _loading = false;
                show();
            };

            Controls.Add(new Label { Text = "Preset", Location = new Point(12, 13), AutoSize = true });
            Controls.Add(new Label { Text = "Effect", Location = new Point(12, 43), AutoSize = true });
            for (int i = 0; i < bars.Length; i++)
            {
                var slider = ColorFilter.Sliders[i];
                int y = 72 + i * 33, index = i;
                Controls.Add(new Label { Text = slider.Name, Location = new Point(12, y + 6), AutoSize = true });
                bars[i] = new TrackBar { AutoSize = false, Bounds = new Rectangle(96, y, 216, 30), Minimum = slider.Min, Maximum = slider.Max, TickStyle = TickStyle.None };
                values[i] = new Label { Location = new Point(316, y + 6), AutoSize = true };
                bars[i].ValueChanged += (s, e) =>
                {
                    values[index].Text = bars[index].Value.ToString();
                    if (_loading) return;
                    slider.Set(Result, bars[index].Value);
                    show();
                };
                Controls.Add(bars[i]);
                Controls.Add(values[i]);
            }
            presets.SelectedIndexChanged += (s, e) => { Result = ColorFilter.Preset(presets.SelectedIndex); load(); };
            effects.SelectedIndexChanged += (s, e) => { if (!_loading) { Result.Effect = (ColorEffect)effects.SelectedIndex; show(); } };
            live.CheckedChanged += (s, e) => show();

            var reset = new Button { Text = "Reset", Bounds = new Rectangle(12, 466, 75, 23) };
            reset.Click += (s, e) => { Result = new ColorFilter(); presets.SelectedIndex = -1; load(); };
            var ok = new Button { Text = "OK", Bounds = new Rectangle(192, 466, 75, 23), DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Cancel", Bounds = new Rectangle(273, 466, 75, 23), DialogResult = DialogResult.Cancel };
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.AddRange(new Control[] { presets, effects, live, reset, ok, cancel });
            Shown += (s, e) => load();
            load();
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
