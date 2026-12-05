using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WaifuOnSight
{
    /// <summary>
    /// Una mira de tanque de War Thunder: un .blk de texto con líneas (<c>line:p4=x0,y0,x1,y1</c>) y cuadriláteros
    /// rellenos (<c>quad{tl:p2=…; tr:p2=…; br:p2=…; bl:p2=…}</c>) en las coordenadas del visor: (0, 0) es el punto de
    /// mira, x crece hacia la derecha e y hacia abajo.
    ///
    /// Se separa la figura (el dibujo que alguien agregó) de la retícula: las líneas sobre los ejes o muy largas (la
    /// cruz, los telémetros) y el cuadradito del punto de mira. El encuadre y la posición salen solo de la figura.
    /// </summary>
    public sealed class Mira
    {
        const double CercaEje = 0.003;
        const double Centro = 0.02;
        const double Larga = 0.3;
        const double Lado = 0.04;
        /// <summary>Proporción del visor que se muestra (pantalla 16:10).</summary>
        public const double Proporcion = 16.0 / 10.0;

        const string Numeros = @"([-+0-9.eE,\s]+?)\s*(?:;|\}|\r?\n|$)";
        static readonly Regex Linea = new Regex(@"line:p4\s*=\s*" + Numeros, RegexOptions.Compiled);
        static readonly Regex Quad = new Regex(@"quad\s*\{([^}]*)\}", RegexOptions.Compiled);
        static readonly Regex Punto = new Regex(@"\b(tl|tr|br|bl):p2\s*=\s*" + Numeros, RegexOptions.Compiled);
        static readonly string[] Esquinas = { "tl", "tr", "br", "bl" };

        /// <summary>Líneas de la figura: x0, y0, x1, y1.</summary>
        public readonly List<double[]> Lineas;
        /// <summary>Cruz, telémetros y punto de mira dibujado.</summary>
        public readonly List<double[]> Reticula;
        /// <summary>Cuadriláteros rellenos de la figura: x, y de tl, tr, br, bl.</summary>
        public readonly List<double[]> Quads;
        /// <summary>Lo que ocupa la figura: x0, x1, y0, y1.</summary>
        public readonly double[] Caja;

        Mira(List<double[]> lineas, List<double[]> reticula, List<double[]> quads, double[] caja)
        {
            Lineas = lineas;
            Reticula = reticula;
            Quads = quads;
            Caja = caja;
        }

        /// <summary>Lee el texto de una mira. Si no dibuja nada lanza FormatException.</summary>
        public static Mira Leer(string texto)
        {
            var lineas = new List<double[]>();
            var reticula = new List<double[]>();
            foreach (Match m in Linea.Matches(texto))
            {
                double[] l = Numerar(m.Groups[1].Value, 4);
                if (l != null)
                    (DeReticula(l) ? reticula : lineas).Add(l);
            }
            var quads = new List<double[]>();
            foreach (Match m in Quad.Matches(texto))
            {
                double[] c = LeerQuad(m.Groups[1].Value);
                if (c == null)
                    continue;
                if (EnElCentro(c))   // el punto de mira dibujado es retícula, no figura
                {
                    for (int i = 0; i < 4; i++)
                    {
                        int j = (i + 1) % 4;
                        reticula.Add(new[] { c[2 * i], c[2 * i + 1], c[2 * j], c[2 * j + 1] });
                    }
                }
                else
                {
                    quads.Add(c);
                }
            }
            // una mira sin figura (solo la cruz y los telémetros): se encuadra la retícula
            double[] caja = Encuadrar(lineas, quads) ?? Encuadrar(reticula, new List<double[]>());
            if (caja == null)
                throw new FormatException("La mira no tiene dibujo.");
            return new Mira(lineas, reticula, quads, caja);
        }

        /// <summary>¿Es una mira (líneas de visor) y no un camuflaje u otro .blk? Basta con el comienzo del archivo.</summary>
        public static bool EsMira(string texto)
        {
            return (texto.Contains("crosshair_distances") || texto.Contains("drawLines"))
                && !texto.Contains("replace_tex") && !texto.Contains("set_tex");
        }

        /// <summary>¿Es un preset (qué mira y qué colores usa un tanque) en vez de una mira?</summary>
        public static bool EsPreset(string texto)
        {
            return texto.Contains("crosshair:t=") && texto.Contains("rangefinder") && !texto.Contains("crosshair_distances");
        }

        /// <summary>Dónde cae la figura respecto al punto de mira: «Arriba a la derecha», «Izquierda», «Al centro»…</summary>
        public string Posicion()
        {
            double cx = (Caja[0] + Caja[1]) / 2, cy = (Caja[2] + Caja[3]) / 2;
            string vertical = cy < -Lado ? "arriba" : cy > Lado ? "abajo" : "";
            string lado = cx < -Lado ? "a la izquierda" : cx > Lado ? "a la derecha" : "";
            string texto = vertical.Length == 0 ? Regex.Replace(lado, "^a la ", "") : (vertical + " " + lado).Trim();
            if (texto.Length == 0)
                texto = "al centro";
            return char.ToUpperInvariant(texto[0]) + texto.Substring(1);
        }

        /// <summary>La parte del visor que se muestra: la figura y el punto de mira, con margen y en proporción de pantalla.</summary>
        public static double[] Marco(double[] caja)
        {
            double x0 = Math.Min(0, caja[0]), x1 = Math.Max(0, caja[1]);
            double y0 = Math.Min(0, caja[2]), y1 = Math.Max(0, caja[3]);
            double ancho = (x1 - x0) * 1.2 + 0.02, alto = (y1 - y0) * 1.2 + 0.02;
            double a = Math.Max(ancho, alto * Proporcion), h = Math.Max(alto, ancho / Proporcion);
            double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            return new[] { cx - a / 2, cx + a / 2, cy - h / 2, cy + h / 2 };
        }

        static bool DeReticula(double[] l)
        {
            bool enEje = Math.Abs(l[1]) < CercaEje && Math.Abs(l[3]) < CercaEje
                      || Math.Abs(l[0]) < CercaEje && Math.Abs(l[2]) < CercaEje;
            double largo = Math.Sqrt((l[2] - l[0]) * (l[2] - l[0]) + (l[3] - l[1]) * (l[3] - l[1]));
            return enEje || largo > Larga;
        }

        static bool EnElCentro(double[] c)
        {
            foreach (double v in c)
                if (Math.Abs(v) >= Centro)
                    return false;
            return true;
        }

        static double[] LeerQuad(string cuerpo)
        {
            var puntos = new Dictionary<string, double[]>();
            foreach (Match p in Punto.Matches(cuerpo))
            {
                double[] xy = Numerar(p.Groups[2].Value, 2);
                if (xy != null && !puntos.ContainsKey(p.Groups[1].Value))
                    puntos[p.Groups[1].Value] = xy;
            }
            if (puntos.Count != 4)
                return null;
            var c = new double[8];
            for (int i = 0; i < 4; i++)
            {
                c[2 * i] = puntos[Esquinas[i]][0];
                c[2 * i + 1] = puntos[Esquinas[i]][1];
            }
            return c;
        }

        static double[] Encuadrar(List<double[]> lineas, List<double[]> quads)
        {
            int n = lineas.Count * 2 + quads.Count * 4;
            if (n == 0)
                return null;
            var xs = new double[n];
            var ys = new double[n];
            int k = 0;
            foreach (double[] l in lineas)
            {
                xs[k] = l[0]; ys[k++] = l[1];
                xs[k] = l[2]; ys[k++] = l[3];
            }
            foreach (double[] c in quads)
                for (int i = 0; i < 4; i++)
                {
                    xs[k] = c[2 * i]; ys[k++] = c[2 * i + 1];
                }
            Array.Sort(xs);
            Array.Sort(ys);
            int corte = n / 200;   // un punto suelto lejos de la figura no estira el encuadre
            return new[] { xs[corte], xs[n - 1 - corte], ys[corte], ys[n - 1 - corte] };
        }

        static double[] Numerar(string texto, int cuantos)
        {
            string[] partes = texto.Split(',');
            if (partes.Length != cuantos)
                return null;
            var salida = new double[cuantos];
            for (int i = 0; i < cuantos; i++)
                if (!double.TryParse(partes[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out salida[i]))
                    return null;
            return salida;
        }
    }
}
