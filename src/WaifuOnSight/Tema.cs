using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WaifuOnSight
{
    /// <summary>Colores, letra y detalles de Windows para una ventana oscura y sobria con acento ámbar.</summary>
    static class Tema
    {
        public static readonly Color Fondo = Color.FromArgb(0x0b, 0x0d, 0x10);
        public static readonly Color Tarjeta = Color.FromArgb(0x12, 0x15, 0x1a);
        public static readonly Color Tarjeta2 = Color.FromArgb(0x17, 0x1b, 0x21);
        public static readonly Color Borde = Color.FromArgb(0x1d, 0x21, 0x28);
        public static readonly Color BordeEncima = Color.FromArgb(0x2c, 0x32, 0x3b);
        public static readonly Color Texto = Color.FromArgb(0xe6, 0xe8, 0xeb);
        public static readonly Color Tenue = Color.FromArgb(0x7c, 0x84, 0x90);
        public static readonly Color Acento = Color.FromArgb(0xe8, 0xa3, 0x3d);
        public static readonly Color Bien = Color.FromArgb(0x3f, 0xb9, 0x50);
        public static readonly Color Mal = Color.FromArgb(0xe5, 0x48, 0x4d);

        public static readonly Font Chica = Letra(9f);
        public static readonly Font Normal = Letra(10f);
        public static readonly Font Negrita = Letra(10.5f, FontStyle.Bold);
        public static readonly Font Titulo = Letra(16f, FontStyle.Bold);

        public static Font Letra(float puntos, FontStyle estilo = FontStyle.Regular)
        {
            return new Font("Segoe UI", puntos, estilo);
        }

        public static GraphicsPath Redondeado(RectangleF r, float radio)
        {
            float d = radio * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Button Boton(string texto, bool principal)
        {
            var b = new Button
            {
                Text = texto,
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                Font = Letra(9.5f, FontStyle.Bold),
                BackColor = principal ? Acento : Tarjeta2,
                ForeColor = principal ? Fondo : Texto,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
            };
            b.FlatAppearance.BorderColor = principal ? Acento : Borde;
            b.FlatAppearance.MouseOverBackColor = principal ? ControlPaint.Light(Acento, 0.3f) : BordeEncima;
            b.FlatAppearance.MouseDownBackColor = principal ? ControlPaint.Dark(Acento, 0.05f) : Borde;
            return b;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr ventana, int atributo, ref int valor, int tamano);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr ventana, string app, string lista);

        /// <summary>Barra de título oscura (Windows 10 20H1 en adelante; antes no hace nada).</summary>
        public static void TituloOscuro(Form f)
        {
            try
            {
                int si = 1;
                if (DwmSetWindowAttribute(f.Handle, 20, ref si, sizeof(int)) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref si, sizeof(int));
            }
            catch (Exception) { }   // Windows viejo o Wine sin dwmapi
        }

        /// <summary>Barras de desplazamiento oscuras en un control con scroll.</summary>
        public static void ScrollOscuro(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }
            catch (Exception) { }
        }
    }
}
