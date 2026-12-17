using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WaifuOnSight
{
    /// <summary>
    /// Una mira en grande, con dónde cae respecto al punto de mira y qué hacer con ella: ponerla a un tipo de tanque,
    /// acomodarla, quitarla.
    /// </summary>
    sealed class Detalle : Form
    {
        const int AnchoImagen = 880;
        readonly Image imagen;
        readonly Ventana ventana;
        readonly string mira;
        readonly FlowLayoutPanel tipos;
        readonly Label resultado;
        readonly ToolTip ayuda = new ToolTip();
        readonly Func<float, int> E;

        public Detalle(Ventana ventana, Tarjeta t, float escala)
        {
            E = v => (int)Math.Round(v * escala);
            this.ventana = ventana;
            mira = t.Nombre;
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
            int resto = E(t.ParaTodos ? 370 : 260);
            int ancho = Math.Min(E(AnchoImagen), Math.Min((int)(pantalla.Width * 0.85),
                                                           (int)((pantalla.Height - resto) * Mira.Proporcion)));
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

            Controls.AddRange(new Control[] { lienzo, nombre, info, leyenda });

            // ponerla a todos los tanques de un tipo (solo las de all_tanks: las demás son de un tanque)
            int abajo = leyenda.Bottom;
            if (t.ParaTodos)
            {
                var titulo = new Label
                {
                    Text = "Ponerla en tus tanques", Font = Tema.Negrita, AutoSize = true,
                    Location = new Point(margen, abajo + E(18)),
                };
                tipos = new FlowLayoutPanel
                {
                    Location = new Point(margen - E(4), titulo.Bottom + E(6)), AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink, MaximumSize = new Size(ancho + E(8), 0), WrapContents = true,
                };
                resultado = new Label
                {
                    AutoSize = true, ForeColor = Tema.Tenue, Font = Tema.Chica, MaximumSize = new Size(ancho, 0),
                };
                Controls.AddRange(new Control[] { titulo, tipos, resultado });
                ArmarTipos();
                resultado.Location = new Point(margen + E(2), tipos.Bottom + E(4));
                abajo = resultado.Bottom + E(4);
            }

            var botones = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
                Location = new Point(margen, abajo + E(16)),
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

            Controls.Add(botones);
            ClientSize = new Size(ancho + 2 * margen, botones.Bottom + margen);
            AcceptButton = cerrar;
            CancelButton = cerrar;
        }

        /// <summary>
        /// Un botón por tipo con cuántos tanques tiene la persona; marcado (✓) si todos ya tienen esta mira. Y uno
        /// para todos.
        /// </summary>
        void ArmarTipos()
        {
            List<MirasPorTipo.Tipo> estado = ventana.EstadoPorTipo(out string porque);
            ayuda.RemoveAll();
            foreach (Control c in tipos.Controls)
                c.Dispose();
            tipos.Controls.Clear();
            if (estado == null)
            {
                foreach (string tipo in Tanques.Tipos)
                    tipos.Controls.Add(BotonTipo(Tanques.Nombre(tipo), tipo, null));
                tipos.Controls.Add(BotonTipo("Todos", null, null));
                resultado.Text = porque;
                return;
            }
            foreach (MirasPorTipo.Tipo t in estado)
            {
                bool puesta = t.TodosCon(mira);
                Button b = BotonTipo((puesta ? "✓ " : "") + t.Nombre + " · " + t.Vehiculos.Count, t.Clave,
                                     t.Vehiculos.Count == 0 ? "No tienes de este tipo todavía (el juego los anota cuando los usas)."
                                                            : "Ahora: " + t.Resumen());
                if (puesta)
                    b.ForeColor = Tema.Bien;
                b.Enabled = t.Vehiculos.Count > 0;
                tipos.Controls.Add(b);
            }
            int total = estado.Sum(t => t.Vehiculos.Count);
            bool todas = total > 0 && estado.All(t => t.Vehiculos.Count == 0 || t.TodosCon(mira));
            Button todos = BotonTipo((todas ? "✓ " : "") + "Todos · " + total, null, "Todos tus tanques, de cualquier tipo.");
            if (todas)
                todos.ForeColor = Tema.Bien;
            todos.Enabled = total > 0;
            tipos.Controls.Add(todos);
            if (string.IsNullOrEmpty(resultado.Text))
                resultado.Text = "Solo cuentan los tanques que ya usaste. Cierra el juego antes; se guarda un respaldo.";
        }

        Button BotonTipo(string texto, string tipo, string explicacion)
        {
            Button b = Tema.Boton(texto, false);
            b.Margin = new Padding(E(4));
            b.Click += (s, e) =>
            {
                string que = ventana.PonerPorTipo(mira, tipo, out bool bien);
                resultado.Text = que;
                resultado.ForeColor = bien ? Tema.Bien : Tema.Mal;
                ArmarTipos();
            };
            if (explicacion != null)
                ayuda.SetToolTip(b, explicacion);
            return b;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Tema.TituloOscuro(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                imagen?.Dispose();
                ayuda.Dispose();
            }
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
