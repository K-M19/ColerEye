using System.Diagnostics;
using System.Reflection;
using static ColerEye.Gtk;

namespace ColerEye;

sealed class MainWindow
{
    const string Link = "https://github.com/K-M19/ColerEye";

    readonly nint _window = gtk_window_new(0), _status = gtk_label_new(""), _list = gtk_list_box_new(),
        _combo = gtk_combo_box_text_new_with_entry(), _level = gtk_scale_new_with_range(0, 0, 200, 1);
    readonly nint _saturationOnly = gtk_radio_button_new_with_label(0, "Saturation only"), _panel = gtk_grid_new(),
        _presets = gtk_combo_box_text_new(), _effects = gtk_combo_box_text_new(),
        _preview = gtk_check_button_new_with_label("Preview on this screen"),
        _profiles = gtk_combo_box_text_new_with_entry();
    readonly nint[] _sliders = ColorFilter.Sliders.Select(s => gtk_scale_new_with_range(0, s.Min, s.Max, 1)).ToArray();
    nint _useFilter, _profileRow, _message;
    List<string> _names = new();
    bool _updating;

    public MainWindow(bool minimized)
    {
        gtk_window_set_title(_window, "ColerEye " + typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        gtk_window_set_default_size(_window, 480, 460);
        gtk_container_set_border_width(_window, 10);
        string icon = Path.Combine(AppContext.BaseDirectory, "coloreye.png");
        if (File.Exists(icon)) gtk_window_set_icon_from_file(_window, icon, 0);

        nint root = gtk_box_new(1, 8), add = gtk_box_new(0, 6), bottom = gtk_box_new(0, 6);
        gtk_box_pack_start(add, _combo, true, true, 0);
        Button(add, "Add", () => Add(ComboText(_combo)));
        Button(add, "Refresh", FillRunning);
        Button(add, "Browse…", () => Add(ChooseFile(_window, "Choose a game")));

        nint scroll = gtk_scrolled_window_new(0, 0);
        gtk_container_add(scroll, _list);

        var autostart = gtk_check_button_new_with_label("Autostart ColerEye");
        gtk_toggle_button_set_active(autostart, Config.Autostart);
        On(autostart, "toggled", () => Config.Autostart = gtk_toggle_button_get_active(autostart));
        gtk_box_pack_start(bottom, autostart, true, true, 0);
        Button(bottom, "Remove", Remove);
        Button(bottom, "Save Folder", OpenFolder);
        Button(bottom, "GitHub", () => Open(Link));

        gtk_label_set_line_wrap(_status, true);
        gtk_label_set_xalign(_status, 0);
        gtk_box_pack_start(root, add, false, false, 0);
        gtk_box_pack_start(root, scroll, true, true, 0);
        nint mode = gtk_box_new(0, 12);
        _useFilter = gtk_radio_button_new_with_label_from_widget(_saturationOnly, "Color filter");
        gtk_box_pack_start(mode, _saturationOnly, false, false, 0);
        gtk_box_pack_start(mode, _useFilter, false, false, 0);
        gtk_box_pack_start(mode, _preview, false, false, 0);
        BuildPanel();
        gtk_box_pack_start(root, mode, false, false, 0);
        gtk_box_pack_start(root, _level, false, false, 0);
        gtk_box_pack_start(root, _panel, false, false, 0);
        BuildProfileRow();
        gtk_box_pack_start(root, _profileRow, false, false, 0);
        gtk_box_pack_start(root, _message, false, false, 0);
        gtk_box_pack_start(root, bottom, false, false, 0);
        gtk_box_pack_start(root, _status, false, false, 0);
        gtk_container_add(_window, root);

        On(_window, "destroy", gtk_main_quit);
        On(_list, "selected-rows-changed", ShowSelected);
        On(_useFilter, "toggled", () =>
        {
            if (_updating || Selected is not { } name) return;
            var filter = Config.Filters.TryGetValue(name, out var f) ? f.Filter : new ColorFilter { Saturation = Config.Apps[name] };
            Config.Filters[name] = (gtk_toggle_button_get_active(_useFilter), filter);
            Config.Save();
            Fill(name);
        });
        On(_level, "value-changed", () =>
        {
            if (_updating || Selected is not { } name) return;
            Config.Apps[name] = (int)gtk_range_get_value(_level);
            Config.Save();
            Fill(name);
        });

        Fill(null);
        if (X11.Ready) FillRunning();
        gtk_label_set_text(_status, Status());
        gtk_widget_show_all(_window);
        ShowSelected();
        if (minimized) gtk_window_iconify(_window);
        Every(300, Watch);
    }

    void BuildPanel()
    {
        gtk_grid_set_column_spacing(_panel, 8);
        void Row(int row, string text, nint widget)
        {
            nint label = gtk_label_new(text);
            gtk_label_set_xalign(label, 0);
            gtk_widget_set_hexpand(widget, true);
            gtk_grid_attach(_panel, label, 0, row, 1, 1);
            gtk_grid_attach(_panel, widget, 1, row, 1, 1);
        }
        foreach (var n in ColorFilter.PresetNames) gtk_combo_box_text_append_text(_presets, n);
        foreach (var n in ColorFilter.EffectNames) gtk_combo_box_text_append_text(_effects, n);
        Row(0, "Preset", _presets);
        Row(1, "Effect", _effects);
        for (int i = 0; i < _sliders.Length; i++)
        {
            var slider = ColorFilter.Sliders[i];
            nint widget = _sliders[i];
            gtk_scale_set_value_pos(widget, 1);   // value on the right keeps the rows low
            Row(i + 2, slider.Name, widget);
            On(widget, "value-changed", () => Change(f => slider.Set(f, (int)gtk_range_get_value(widget))));
        }
        On(_effects, "changed", () => Change(f => f.Effect = (ColorEffect)Math.Max(0, gtk_combo_box_get_active(_effects))));
        On(_presets, "changed", () =>
        {
            int i = gtk_combo_box_get_active(_presets);
            if (_updating || i < 0 || Selected is not { } name) return;
            Config.Filters[name] = (true, ColorFilter.Preset(i));
            Config.Save();
            ShowSelected();
        });
    }

    void BuildProfileRow()
    {
        _profileRow = gtk_box_new(0, 6);
        _message = gtk_label_new("");
        gtk_label_set_xalign(_message, 0);
        gtk_label_set_line_wrap(_message, true);
        gtk_box_pack_start(_profileRow, gtk_label_new("Profile"), false, false, 0);
        gtk_box_pack_start(_profileRow, _profiles, true, true, 0);
        Button(_profileRow, "Save", SaveProfile);
        Button(_profileRow, "Import…", ImportProfile);
        Button(_profileRow, "Export…", ExportProfile);
        FillProfiles("");
        // Picking a saved profile uses it for the selected app; typing a new name does nothing yet.
        On(_profiles, "changed", () =>
        {
            if (_updating || gtk_combo_box_get_active(_profiles) < 0) return;
            string profile = ComboText(_profiles);
            Try(() => Use(Profile.Load(Profile.PathOf(profile)), $"Using profile \"{profile}\"."));
        });
    }

    void FillProfiles(string typed)
    {
        bool updating = _updating;
        _updating = true;
        gtk_combo_box_text_remove_all(_profiles);
        foreach (var n in Profile.Names()) gtk_combo_box_text_append_text(_profiles, n);
        gtk_entry_set_text(gtk_bin_get_child(_profiles), typed);
        _updating = updating;
    }

    void Say(string text) => gtk_label_set_text(_message, text);

    void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { Say(ex.Message); }
    }

    Profile Current(string app)
    {
        Config.Filters.TryGetValue(app, out var f);
        int level = Config.Apps[app];
        return new Profile { UseFilter = f.On, Level = level, Filter = f.Filter?.Clone() ?? new ColorFilter { Saturation = level } };
    }

    void Use(Profile profile, string message)
    {
        if (Selected is not { } app) return;
        Config.Apps[app] = profile.Level;
        Config.Filters[app] = (profile.UseFilter, profile.Filter.Clone());
        Config.Save();
        Fill(app);
        Say(message);
    }

    void SaveProfile()
    {
        if (Selected is not { } app) return;
        string name = Profile.SafeName(ComboText(_profiles));
        if (name.Length == 0) { Say("Type a name for the profile first."); return; }
        Try(() =>
        {
            bool replaced = File.Exists(Profile.PathOf(name));
            Current(app).Save(Profile.PathOf(name));
            FillProfiles(name);
            Say($"{(replaced ? "Replaced" : "Saved")} profile \"{name}\".");
        });
    }

    void ImportProfile()
    {
        if (ChooseFile(_window, "Import a profile") is not { } file) return;
        Try(() =>
        {
            var profile = Profile.Load(file);
            string name = Profile.SafeName(Path.GetFileNameWithoutExtension(file));
            if (name.Length == 0) name = "Imported";
            // Never replace a saved profile silently.
            string free = name;
            if (Path.GetFullPath(file) != Path.GetFullPath(Profile.PathOf(name)))
            {
                for (int i = 2; File.Exists(Profile.PathOf(free)); i++) free = $"{name} ({i})";
                profile.Save(Profile.PathOf(free));
            }
            FillProfiles(free);
            Use(profile, $"Imported profile \"{free}\".");
        });
    }

    void ExportProfile()
    {
        if (Selected is not { } app) return;
        string name = Profile.SafeName(ComboText(_profiles));
        if (ChooseSave(_window, (name.Length > 0 ? name : Profile.SafeName(app)) + Profile.Extension) is not { } file) return;
        Try(() =>
        {
            Current(app).Save(file);
            Say("Exported to " + file);
        });
    }

    void Change(Action<ColorFilter> edit)
    {
        if (_updating || Selected is not { } name || !Config.Filters.TryGetValue(name, out var f)) return;
        edit(f.Filter);
        _updating = true;
        gtk_combo_box_set_active(_presets, f.Filter.PresetIndex());
        _updating = false;
        Config.Save();
    }

    static void Button(nint box, string label, Action click)
    {
        nint b = gtk_button_new_with_label(label);
        On(b, "clicked", click);
        gtk_box_pack_start(box, b, false, false, 0);
    }

    string Selected
    {
        get
        {
            nint row = gtk_list_box_get_selected_row(_list);
            int i = row == 0 ? -1 : gtk_list_box_row_get_index(row);
            return i >= 0 && i < _names.Count ? _names[i] : null;
        }
    }

    // Rebuilds the list, or only relabels it while the slider is being dragged.
    void Fill(string select)
    {
        _updating = true;
        var names = Config.Apps.Keys.ToList();
        for (nint row; (row = gtk_list_box_get_row_at_index(_list, 0)) != 0;) gtk_widget_destroy(row);
        _names = names;
        foreach (var n in names)
        {
            nint label = gtk_label_new(Config.Filters.TryGetValue(n, out var f) && f.On ? $"{n}    (filter)" : $"{n}    {Config.Apps[n]}%");
            gtk_label_set_xalign(label, 0);
            gtk_list_box_insert(_list, label, -1);
        }
        gtk_widget_show_all(_list);
        if (select != null) gtk_list_box_select_row(_list, gtk_list_box_get_row_at_index(_list, names.FindIndex(n => n.Equals(select, StringComparison.OrdinalIgnoreCase))));
        _updating = false;
        ShowSelected();
    }

    void ShowSelected()
    {
        if (_updating) return;
        string name = Selected;
        (bool On, ColorFilter Filter) f = (false, null);
        if (name != null) Config.Filters.TryGetValue(name, out f);
        gtk_widget_set_sensitive(_level, name != null);
        gtk_widget_set_sensitive(_profileRow, name != null);
        gtk_widget_set_sensitive(_saturationOnly, name != null);
        gtk_widget_set_sensitive(_useFilter, name != null);
        gtk_widget_set_visible(_level, !f.On);
        gtk_widget_set_visible(_panel, f.On);
        _updating = true;
        gtk_toggle_button_set_active(f.On ? _useFilter : _saturationOnly, true);
        gtk_range_set_value(_level, name == null ? 100 : Config.Apps[name]);
        if (f.On)
        {
            for (int i = 0; i < _sliders.Length; i++) gtk_range_set_value(_sliders[i], ColorFilter.Sliders[i].Get(f.Filter));
            gtk_combo_box_set_active(_effects, (int)f.Filter.Effect);
            gtk_combo_box_set_active(_presets, f.Filter.PresetIndex());
        }
        _updating = false;
    }

    void Add(string text)
    {
        string name = X11.BaseName(text?.Trim() ?? "");
        if (name.Length == 0) return;
        if (!Config.Apps.ContainsKey(name)) Config.Apps[name] = 150;
        Config.Save();
        Fill(name);
    }

    void Remove()
    {
        if (Selected is not { } name) return;
        Config.Apps.Remove(name);
        Config.Filters.Remove(name);
        Config.Save();
        Fill(null);
    }

    void FillRunning()
    {
        if (!X11.Ready) return;
        gtk_combo_box_text_remove_all(_combo);
        foreach (var app in X11.RunningApps()) gtk_combo_box_text_append_text(_combo, app);
    }

    static void OpenFolder()
    {
        Directory.CreateDirectory(Config.Folder);
        Open(Config.Folder);
    }

    static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { target } })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    static string Status()
    {
        if (X11.Wayland) return "Status: Wayland session — colors cannot be changed. Log out and choose an X11 (Xorg) session.";
        if (!X11.Ready) return "Status: cannot open the X display.";
        var outputs = X11.Outputs();
        var usable = outputs.Where(o => o.Ctm || X11.HasNvidia).Select(o => o.Name).ToList();
        return usable.Count > 0 ? "Status: Good! (" + string.Join(", ", usable) + ")"
            : "Status: this video driver has no CTM — filter tone settings work, saturation and effects do not.";
    }

    void Watch()
    {
        if (Program.Stop) { gtk_main_quit(); return; }
        if (!X11.Ready) return;
        nint window = X11.ActiveWindow;
        var names = X11.Names(window);
        var app = names.FirstOrDefault(Config.Apps.ContainsKey);
        // Preview: while ColerEye itself has focus, show the selected app's settings.
        if (app == null && gtk_toggle_button_get_active(_preview) && names.Contains("ColerEye")) app = Selected;
        var outputs = X11.Outputs();
        X11.Apply(outputs, app == null ? null : X11.MonitorOf(window, outputs), app == null ? new ColorFilter() : Config.Look(app));
    }
}
