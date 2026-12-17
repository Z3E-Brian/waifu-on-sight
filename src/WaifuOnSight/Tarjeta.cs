using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace WaifuOnSight
{
    /// <summary>
    /// Una mira en la lista: su dibujo en el visor, el nombre, para qué tanques es (o en cuáles está puesta) y dónde cae.
    /// </summary>
    sealed class Tarjeta : Control
    {
        public const int AnchoImagen = 300;
        public const int AltoImagen = 188;
        const int Relleno = 8;

        public readonly string Ruta;
        public readonly bool EnSuLugar;
        readonly float escala;
        Image imagen;
        string posicion;
        string error;
        bool encima;

        public Tarjeta(string ruta, bool enSuLugar, float escala)
        {
            Ruta = ruta;
            EnSuLugar = enSuLugar;
            this.escala = escala;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw, true);
            Size = new Size(E(AnchoImagen + 2 * Relleno), E(AltoImagen + 2 * Relleno + 64));
            Margin = new Padding(E(8));
            BackColor = Tema.Fondo;
            Cursor = Cursors.Hand;
        }

        public void Poner(Image imagen, string posicion, string error)
        {
            this.imagen = imagen;
            this.posicion = posicion;
            this.error = error;
            Invalidate();
        }

        public string Nombre => Path.GetFileNameWithoutExtension(Ruta);

        /// <summary>En qué tipos de tanque está puesta («En ligeros y medianos»), o null.</summary>
        public string Puesta { get; set; }

        /// <summary>¿Está en all_tanks? (la puede usar cualquier tanque, así que se puede poner por tipo)</summary>
        public bool ParaTodos => EnSuLugar && string.Equals(Path.GetFileName(Path.GetDirectoryName(Ruta)), Instalador.Todos,
                                                            StringComparison.OrdinalIgnoreCase);

        /// <summary>«Todos los tanques», «Solo us_m1_abrams» o el aviso de que el juego no la lee.</summary>
        public string Para
        {
            get
            {
                if (!EnSuLugar)
                    return "Fuera de lugar: el juego no la lee";
                return ParaTodos ? "Todos los tanques" : "Solo " + Path.GetFileName(Path.GetDirectoryName(Ruta));
            }
        }

        public string Posicion => posicion;

        int E(float v) => (int)Math.Round(v * escala);

        protected override void OnMouseEnter(EventArgs e)
        {
            encima = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            encima = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Tema.Fondo);
            var caja = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (GraphicsPath forma = Tema.Redondeado(caja, E(12)))
            using (var fondo = new SolidBrush(Tema.Tarjeta))
            using (var borde = new Pen(encima ? Tema.Acento : Tema.Borde, encima ? 1.5f : 1f))
            {
                g.FillPath(fondo, forma);
                g.DrawPath(borde, forma);
            }

            var zona = new Rectangle(E(Relleno), E(Relleno), E(AnchoImagen), E(AltoImagen));
            using (GraphicsPath recorte = Tema.Redondeado(zona, E(8)))
            {
                g.SetClip(recorte);
                if (imagen != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(imagen, zona);
                }
                else
                {
                    using (var vacio = new SolidBrush(Tema.Tarjeta2))
                        g.FillRectangle(vacio, zona);
                    TextRenderer.DrawText(g, error ?? "Dibujando…", Tema.Chica, zona, error != null ? Tema.Mal : Tema.Tenue,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                g.ResetClip();
            }

            int x = E(Relleno + 4), ancho = Width - 2 * x;
            var nombre = new Rectangle(x, zona.Bottom + E(10), ancho, E(22));
            var detalle = new Rectangle(x, nombre.Bottom + E(2), ancho, E(20));
            const TextFormatFlags linea = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                                          | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Nombre, Tema.Negrita, nombre, Tema.Texto, linea);
            string texto = Puesta ?? Para;
            if (EnSuLugar && posicion != null)
                texto += " · " + posicion;
            Color color = !EnSuLugar ? Tema.Acento : Puesta != null ? Tema.Bien : Tema.Tenue;
            TextRenderer.DrawText(g, texto, Tema.Chica, detalle, color, linea);
        }
    }
}
