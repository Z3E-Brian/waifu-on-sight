using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WaifuOnSight
{
    /// <summary>Dibuja una mira en su lugar del visor: negro sobre gris claro como en el juego, punto de mira en ámbar.</summary>
    public static class Dibujo
    {
        static readonly Color Visor = Color.FromArgb(214, 216, 210);
        static readonly Color Ejes = Color.FromArgb(190, 192, 186);
        static readonly Color Tinta = Color.FromArgb(20, 20, 20);
        public static readonly Color PuntoDeMira = Color.FromArgb(232, 163, 61);

        public static Bitmap Dibujar(Mira mira, int ancho)
        {
            double[] m = Mira.Marco(mira.Caja);
            int alto = (int)Math.Max(1, Math.Round(ancho * (m[3] - m[2]) / (m[1] - m[0])));
            double escala = ancho / (m[1] - m[0]);
            Func<double, float> x = v => (float)((v - m[0]) * escala);
            Func<double, float> y = v => (float)((v - m[2]) * escala);

            var img = new Bitmap(ancho, alto);
            using (Graphics g = Graphics.FromImage(img))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Visor);
                float cx = x(0), cy = y(0);
                using (var ejes = new Pen(Ejes, Math.Max(1f, ancho / 900f)))
                {
                    g.DrawLine(ejes, 0, cy, ancho, cy);
                    g.DrawLine(ejes, cx, 0, cx, alto);
                }
                using (var relleno = new GraphicsPath(FillMode.Winding))
                using (var tinta = new SolidBrush(Tinta))
                {
                    foreach (double[] c in mira.Quads)
                    {
                        relleno.StartFigure();
                        relleno.AddPolygon(new[]
                        {
                            new PointF(x(c[0]), y(c[1])), new PointF(x(c[2]), y(c[3])),
                            new PointF(x(c[4]), y(c[5])), new PointF(x(c[6]), y(c[7])),
                        });
                    }
                    g.FillPath(tinta, relleno);
                }
                using (var trazos = new GraphicsPath())
                using (var pluma = new Pen(Tinta, Math.Max(1.2f, ancho / 700f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    foreach (var grupo in new[] { mira.Lineas, mira.Reticula })
                        foreach (double[] l in grupo)
                        {
                            trazos.StartFigure();
                            trazos.AddLine(x(l[0]), y(l[1]), x(l[2]), y(l[3]));
                        }
                    g.DrawPath(pluma, trazos);
                }
                float r = (float)Math.Max(4, ancho / 90.0);
                using (var aro = new Pen(PuntoDeMira, Math.Max(2f, r / 3)))
                    g.DrawEllipse(aro, cx - r, cy - r, 2 * r, 2 * r);
            }
            return img;
        }
    }
}
