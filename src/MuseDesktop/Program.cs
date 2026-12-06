using System;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle(MuseDesktop.Program.AppName)]
[assembly: AssemblyDescription("Windows desktop app for muse.ai")]
[assembly: AssemblyProduct(MuseDesktop.Program.AppName)]
[assembly: AssemblyVersion("0.3.3.0")]
[assembly: AssemblyFileVersion("0.3.3.0")]

namespace MuseDesktop
{
    internal static class Program
    {
        internal const string AppName = "muse-desktop";

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var window = new MainForm())
            {
                Application.Run(window);
            }
        }
    }
}
