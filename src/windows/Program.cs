using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace ColerEye
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (var mutex = new Mutex(true, "ColerEye~Mutex", out first))
            {
                if (!first)
                {
                    MessageBox.Show("You can run ColerEye only once at a time!", "ColerEye", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Store.Migrate();
                ApplicationConfiguration.Initialize();
                // The layout uses fixed coordinates designed for this font.
                Application.SetDefaultFont(new Font("Microsoft Sans Serif", 8.25f));
                Application.ThreadException += (s, e) => Log.Write(e.Exception.ToString());
                using (var color = new ColorManager())
                    Application.Run(new MainForm(color, Array.IndexOf(args, "-minimized") >= 0));
            }
        }
    }
}
