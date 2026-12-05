using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace WaifuOnSight
{
    /// <summary>Una mira en grande, con dónde cae respecto al punto de mira y qué hacer con ella.</summary>
    sealed class Detalle : Form
    {
        const int AnchoImagen = 880;
        readonly Image imagen;

        public Detalle(Ventana ventana, Tarjeta t, float escala)
        {
            Func<float, int> E = v => (int)Math.Round(v * escala);
            Text = t.Nombre;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Tema.Fondo;
            ForeColor = Tema.Texto;
            Font = Tema.Normal;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            // grande, pero que entre en la pantalla con el texto y los botones
            Rectangle pantalla = Screen.FromControl(ventana).WorkingArea;
            int ancho = Math.Min(E(AnchoImagen), Math.Min((int)(pantalla.Width * 0.85),
                                                           (int)((pantalla.Height - E(260)) * Mira.Proporcion)));
            string error = null;
            string posicion = null;
            try
            {
                Mira m = Mira.Leer(File.ReadAllText(t.Ruta));
                imagen = Dibujo.Dibujar(m, ancho * 2);
                posicion = m.Posicion();
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
            {
                error = "No se pudo dibujar: " + e.Message;
            }

            int margen = E(20);
            int altoImagen = imagen == null ? E(120) : (int)Math.Round(ancho * (double)imagen.Height / imagen.Width);
            var lienzo = new Lienzo(imagen, error, E(10))
            {
                Location = new Point(margen, margen),
                Size = new Size(ancho, altoImagen),
            };
            var nombre = new Label
            {
                Text = t.Nombre, Font = Tema.Letra(14f, FontStyle.Bold), AutoSize = true,
                Location = new Point(margen, lienzo.Bottom + E(14)),
            };
            string donde = posicion == null ? "" : "Respecto al punto de mira: " + posicion + "   ·   ";
            var info = new Label
            {
                Text = donde + t.Para, ForeColor = t.EnSuLugar ? Tema.Tenue : Tema.Acento, AutoSize = true,
                Location = new Point(margen + E(2), nombre.Bottom + E(4)),
            };
            var leyenda = new Label
            {
                Text = "El aro ámbar es el punto de mira; las líneas grises, el centro del visor.",
                ForeColor = Tema.Tenue, Font = Tema.Chica, AutoSize = true,
                Location = new Point(margen + E(2), info.Bottom + E(4)),
            };

            var botones = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
                Location = new Point(margen, leyenda.Bottom + E(16)),
                Size = new Size(ancho, E(44)),
            };
            Button cerrar = Tema.Boton("Cerrar", true);
            cerrar.Click += (s, e) => Close();
            Button quitar = Tema.Boton("Quitar…", false);
            quitar.ForeColor = Tema.Mal;
            quitar.Click += (s, e) => { if (ventana.Quitar(t.Ruta)) Close(); };
            Button mostrar = Tema.Boton("Mostrar en la carpeta", false);
            mostrar.Click += (s, e) => ventana.MostrarEnCarpeta(t.Ruta);
            botones.Controls.Add(cerrar);
            if (!t.EnSuLugar)
            {
                Button acomodar = Tema.Boton("Acomodar en all_tanks", false);
                acomodar.Click += (s, e) => { if (ventana.Acomodar(t.Ruta)) Close(); };
                botones.Controls.Add(acomodar);
            }
            botones.Controls.Add(mostrar);
            botones.Controls.Add(quitar);
            foreach (Control b in botones.Controls)
                b.Margin = new Padding(E(8), 0, 0, 0);

            Controls.AddRange(new Control[] { lienzo, nombre, info, leyenda, botones });
            ClientSize = new Size(ancho + 2 * margen, botones.Bottom + margen);
            AcceptButton = cerrar;
            CancelButton = cerrar;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Tema.TituloOscuro(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                imagen?.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>La imagen con las esquinas redondeadas, reducida con buena calidad.</summary>
        sealed class Lienzo : Control
        {
            readonly Image imagen;
            readonly string error;
            readonly int radio;

            public Lienzo(Image imagen, string error, int radio)
            {
                this.imagen = imagen;
                this.error = error;
                this.radio = radio;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Tema.Fondo);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath forma = Tema.Redondeado(new RectangleF(0, 0, Width, Height), radio))
                {
                    g.SetClip(forma);
                    if (imagen != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(imagen, new Rectangle(0, 0, Width, Height));
                    }
                    else
                    {
                        using (var fondo = new SolidBrush(Tema.Tarjeta2))
                            g.FillRectangle(fondo, ClientRectangle);
                        TextRenderer.DrawText(g, error, Tema.Normal, ClientRectangle, Tema.Mal,
                                              TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                    }
                }
            }
        }
    }
}
