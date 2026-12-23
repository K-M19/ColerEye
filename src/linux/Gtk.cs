using System.Runtime.InteropServices;

namespace ColerEye;

/// <summary>The few GTK 3 functions the window needs (no NuGet packages).</summary>
static class Gtk
{
    const string Lib = "libgtk-3.so.0", GObject = "libgobject-2.0.so.0", GLib = "libglib-2.0.so.0";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate void Handler(nint widget, nint data);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int Tick(nint data);

    static readonly List<Delegate> Alive = new();   // callbacks must not be collected

    [DllImport(Lib)] public static extern bool gtk_init_check(nint argc, nint argv);
    [DllImport(Lib)] public static extern void gtk_main();
    [DllImport(Lib)] public static extern void gtk_main_quit();
    [DllImport(Lib)] public static extern nint gtk_window_new(int type);
    [DllImport(Lib)] public static extern void gtk_window_set_title(nint w, string title);
    [DllImport(Lib)] public static extern void gtk_window_set_default_size(nint w, int width, int height);
    [DllImport(Lib)] public static extern void gtk_window_set_icon_from_file(nint w, string file, nint error);
    [DllImport(Lib)] public static extern void gtk_window_iconify(nint w);
    [DllImport(Lib)] public static extern void gtk_container_add(nint container, nint child);
    [DllImport(Lib)] public static extern void gtk_container_set_border_width(nint container, uint width);
    [DllImport(Lib)] public static extern nint gtk_box_new(int orientation, int spacing);
    [DllImport(Lib)] public static extern void gtk_box_pack_start(nint box, nint child, bool expand, bool fill, uint padding);
    [DllImport(Lib)] public static extern nint gtk_label_new(string text);
    [DllImport(Lib)] public static extern void gtk_label_set_text(nint label, string text);
    [DllImport(Lib)] public static extern void gtk_label_set_line_wrap(nint label, bool wrap);
    [DllImport(Lib)] public static extern void gtk_label_set_xalign(nint label, float align);
    [DllImport(Lib)] public static extern nint gtk_button_new_with_label(string label);
    [DllImport(Lib)] public static extern nint gtk_check_button_new_with_label(string label);
    [DllImport(Lib)] public static extern bool gtk_toggle_button_get_active(nint button);
    [DllImport(Lib)] public static extern void gtk_toggle_button_set_active(nint button, bool active);
    [DllImport(Lib)] public static extern nint gtk_combo_box_text_new_with_entry();
    [DllImport(Lib)] public static extern void gtk_combo_box_text_append_text(nint combo, string text);
    [DllImport(Lib)] public static extern void gtk_combo_box_text_remove_all(nint combo);
    [DllImport(Lib)] public static extern nint gtk_combo_box_text_get_active_text(nint combo);
    [DllImport(Lib)] public static extern nint gtk_radio_button_new_with_label(nint group, string label);
    [DllImport(Lib)] public static extern nint gtk_radio_button_new_with_label_from_widget(nint member, string label);
    [DllImport(Lib)] public static extern nint gtk_combo_box_text_new();
    [DllImport(Lib)] public static extern int gtk_combo_box_get_active(nint combo);
    [DllImport(Lib)] public static extern void gtk_combo_box_set_active(nint combo, int index);
    [DllImport(Lib)] public static extern nint gtk_grid_new();
    [DllImport(Lib)] public static extern void gtk_grid_attach(nint grid, nint child, int left, int top, int width, int height);
    [DllImport(Lib)] public static extern void gtk_grid_set_column_spacing(nint grid, uint spacing);
    [DllImport(Lib)] public static extern void gtk_widget_set_hexpand(nint widget, bool expand);
    [DllImport(Lib)] public static extern void gtk_widget_set_visible(nint widget, bool visible);
    [DllImport(Lib)] public static extern nint gtk_scale_new_with_range(int orientation, double min, double max, double step);
    [DllImport(Lib)] public static extern void gtk_scale_set_value_pos(nint scale, int position);
    [DllImport(Lib)] public static extern double gtk_range_get_value(nint range);
    [DllImport(Lib)] public static extern void gtk_range_set_value(nint range, double value);
    [DllImport(Lib)] public static extern nint gtk_scrolled_window_new(nint h, nint v);
    [DllImport(Lib)] public static extern nint gtk_list_box_new();
    [DllImport(Lib)] public static extern void gtk_list_box_insert(nint list, nint child, int position);
    [DllImport(Lib)] public static extern nint gtk_list_box_get_selected_row(nint list);
    [DllImport(Lib)] public static extern nint gtk_list_box_get_row_at_index(nint list, int index);
    [DllImport(Lib)] public static extern void gtk_list_box_select_row(nint list, nint row);
    [DllImport(Lib)] public static extern int gtk_list_box_row_get_index(nint row);
    [DllImport(Lib)] public static extern void gtk_widget_destroy(nint widget);
    [DllImport(Lib)] public static extern void gtk_widget_show_all(nint widget);
    [DllImport(Lib)] public static extern void gtk_widget_set_sensitive(nint widget, bool sensitive);
    [DllImport(Lib)] static extern nint gtk_file_chooser_native_new(string title, nint parent, int action, nint accept, nint cancel);
    [DllImport(Lib)] static extern int gtk_native_dialog_run(nint dialog);
    [DllImport(Lib)] static extern nint gtk_file_chooser_get_filename(nint chooser);
    [DllImport(Lib)] static extern void gtk_file_chooser_set_current_name(nint chooser, string name);
    [DllImport(Lib)] static extern void gtk_file_chooser_set_do_overwrite_confirmation(nint chooser, bool confirm);
    [DllImport(Lib)] public static extern nint gtk_bin_get_child(nint bin);
    [DllImport(Lib)] public static extern void gtk_entry_set_text(nint entry, string text);

    [DllImport(GObject)] static extern ulong g_signal_connect_data(nint instance, string signal, Handler handler, nint data, nint destroy, int flags);
    [DllImport(GObject)] static extern void g_object_unref(nint obj);
    [DllImport(GLib)] public static extern void g_set_prgname(string name);
    [DllImport(GLib)] static extern void g_free(nint p);
    [DllImport(GLib)] static extern uint g_timeout_add(uint interval, Tick function, nint data);

    public static void On(nint widget, string signal, Action action)
    {
        Handler h = (_, _) => action();
        Alive.Add(h);
        g_signal_connect_data(widget, signal, h, 0, 0, 0);
    }

    public static void Every(uint milliseconds, Action action)
    {
        Tick t = _ => { action(); return 1; };
        Alive.Add(t);
        g_timeout_add(milliseconds, t, 0);
    }

    static string Take(nint utf8)
    {
        if (utf8 == 0) return null;
        string s = Marshal.PtrToStringUTF8(utf8);
        g_free(utf8);
        return s;
    }

    public static string ComboText(nint combo) => Take(gtk_combo_box_text_get_active_text(combo));

    public static string ChooseFile(nint parent, string title) =>
        Run(gtk_file_chooser_native_new(title, parent, 0 /* open */, 0, 0));

    public static string ChooseSave(nint parent, string name)
    {
        nint dialog = gtk_file_chooser_native_new("Export profile", parent, 1 /* save */, 0, 0);
        gtk_file_chooser_set_current_name(dialog, name);
        gtk_file_chooser_set_do_overwrite_confirmation(dialog, true);
        return Run(dialog);
    }

    static string Run(nint dialog)
    {
        string file = gtk_native_dialog_run(dialog) == -3 /* accept */ ? Take(gtk_file_chooser_get_filename(dialog)) : null;
        g_object_unref(dialog);
        return file;
    }
}
