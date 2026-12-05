using System;
using System.Windows.Forms;

namespace MirasWT
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Fallo(e.Exception);
            Application.Run(new Ventana());
        }

        static void Fallo(Exception e)
        {
            MessageBox.Show("Algo salió mal:\n\n" + e.Message, "Miras WT", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
