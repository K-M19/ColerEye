using System.Diagnostics;
using System.Reflection;
using static ColerEye.Gtk;

namespace ColerEye;

sealed class MainWindow
{
    const string Link = "https://github.com/K-M19/ColerEye";

    readonly nint _window = gtk_window_new(0), _status = gtk_label_new(""), _list = gtk_list_box_new(),
        _combo = gtk_combo_box_text_new_with_entry(), _level = gtk_scale_new_with_range(0, 0, 200, 1);
    List<string> _names = new();
    bool _updating;

    public MainWindow(bool minimized)
    {
        gtk_window_set_title(_window, "ColerEye " + typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        gtk_window_set_default_size(_window, 460, 420);
        gtk_container_set_border_width(_window, 10);
        string icon = Path.Combine(AppContext.BaseDirectory, "coloreye.png");
        if (File.Exists(icon)) gtk_window_set_icon_from_file(_window, icon, 0);

        nint root = gtk_box_new(1, 8), add = gtk_box_new(0, 6), bottom = gtk_box_new(0, 6);
        gtk_box_pack_start(add, _combo, true, true, 0);
        Button(add, "Add", () => Add(ComboText(_combo)));
        Button(add, "Refresh", FillRunning);
        Button(add, "Browse…", () => Add(ChooseFile(_window)));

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
        gtk_box_pack_start(root, gtk_label_new("Ingame ColerEye level (%) — 100 = normal"), false, false, 0);
        gtk_box_pack_start(root, _level, false, false, 0);
        gtk_box_pack_start(root, bottom, false, false, 0);
        gtk_box_pack_start(root, _status, false, false, 0);
        gtk_container_add(_window, root);

        On(_window, "destroy", gtk_main_quit);
        On(_list, "selected-rows-changed", ShowSelected);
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
        if (minimized) gtk_window_iconify(_window);
        Every(300, Watch);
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
            nint label = gtk_label_new($"{n}    {Config.Apps[n]}%");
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
        gtk_widget_set_sensitive(_level, name != null);
        _updating = true;
        gtk_range_set_value(_level, name == null ? 100 : Config.Apps[name]);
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
            : "Status: the video driver of your monitors does not support color control (no CTM).";
    }

    void Watch()
    {
        if (Program.Stop) { gtk_main_quit(); return; }
        if (!X11.Ready) return;
        nint window = X11.ActiveWindow;
        var app = X11.Names(window).FirstOrDefault(Config.Apps.ContainsKey);
        var outputs = X11.Outputs();
        X11.Apply(outputs, app == null ? null : X11.MonitorOf(window, outputs), app == null ? 100 : Config.Apps[app]);
    }
}
