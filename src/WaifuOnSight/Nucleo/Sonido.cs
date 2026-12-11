using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WaifuOnSight
{
    /// <summary>
    /// Mods de sonido (voces de tripulación, radio, música). War Thunder guarda sus sonidos en bancos de FMOD
    /// (<c>sound\&lt;nombre&gt;.bank</c> y <c>.assets.bank</c>); un mod trae bancos con el mismo nombre que van en
    /// <c>sound\mod</c> (los originales no se tocan) y el juego solo los lee con <c>enable_mod:b=yes</c> dentro del
    /// bloque <c>sound{}</c> de <c>config.blk</c>. Al instalar se hacen las dos cosas.
    /// </summary>
    public static class Sonido
    {
        public static readonly string Carpeta = Path.Combine("sound", "mod");

        static readonly Regex Bloque = new Regex(@"^sound\s*\{", RegexOptions.Multiline);
        static readonly Regex Opcion = new Regex(@"^([ \t]*)enable_mod:b\s*=\s*(yes|no)[ \t]*$", RegexOptions.Multiline);

        // el nombre del banco dice qué cambia; el primero que coincide
        static readonly KeyValuePair<Regex, string>[] Tipos =
        {
            new KeyValuePair<Regex, string>(new Regex("crew_dialogs_ground|tanks_effects_radio"), "voces de tanque"),
            new KeyValuePair<Regex, string>(new Regex("crew_dialogs_naval"), "voces de barco"),
            new KeyValuePair<Regex, string>(new Regex("dialogs_chat|vws"), "voces de avión"),
            new KeyValuePair<Regex, string>(new Regex("crew_dialogs_common"), "radio"),
            new KeyValuePair<Regex, string>(new Regex("music"), "música"),
        };

        /// <summary>Lo que pasó al instalar.</summary>
        public sealed class Resultado
        {
            public readonly List<string> Bancos = new List<string>();
            public int Reemplazados;
            public bool ConfigCambiada;

            public string Resumen()
            {
                string texto = "Voces instaladas: " + Bancos.Count + (Bancos.Count == 1 ? " banco" : " bancos") +
                               " (" + string.Join(", ", TiposDe(Bancos)) + ")";
                if (Reemplazados > 0)
                    texto += " · reemplazó " + Reemplazados + " de otro mod (a la papelera)";
                if (ConfigCambiada)
                    texto += " · mods de sonido prendidos";
                return texto + ". Abre el juego para escucharlas.";
            }
        }

        public static bool EsBanco(string nombre) => nombre.EndsWith(".bank", StringComparison.OrdinalIgnoreCase);

        public static string TipoDe(string banco)
        {
            string n = banco.ToLowerInvariant();
            foreach (var t in Tipos)
                if (t.Key.IsMatch(n))
                    return t.Value;
            return "efectos";
        }

        public static List<string> TiposDe(IEnumerable<string> bancos) =>
            bancos.Select(b => TipoDe(Instalador.NombreArchivo(b))).Distinct().OrderBy(t => t).ToList();

        /// <summary>¿Alguna de estas rutas (.zip, carpeta o .bank) trae sonidos? Solo lee el índice de los zip.</summary>
        public static bool TraeSonido(string ruta)
        {
            try
            {
                if (Directory.Exists(ruta))
                    return Directory.EnumerateFiles(ruta, "*.bank", SearchOption.AllDirectories).Any();
                if (EsBanco(ruta))
                    return true;
                if (!ruta.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !File.Exists(ruta))
                    return false;
                using (var zip = new ZipArchive(File.OpenRead(ruta), ZipArchiveMode.Read))
                    return zip.Entries.Any(e => EsBanco(e.Name));
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }

        /// <summary>
        /// Copia los bancos a <c>&lt;juego&gt;\sound\mod</c> (sin subcarpetas: el juego solo mira ahí) y prende los mods
        /// de sonido en config.blk. Un banco de otro mod con el mismo nombre se manda a <paramref name="papelera"/>.
        /// </summary>
        public static Resultado Instalar(IEnumerable<string> rutas, string juego, Action<string> papelera, string respaldo)
        {
            var fuentes = new Dictionary<string, Fuente>(StringComparer.OrdinalIgnoreCase);
            var zips = new List<ZipArchive>();
            try
            {
                foreach (string ruta in rutas)
                    Juntar(ruta, fuentes, zips);
                if (fuentes.Count == 0)
                    throw new IOException("No trae sonidos (archivos .bank).");
                string destino = Path.Combine(juego, Carpeta);
                Directory.CreateDirectory(destino);
                var r = new Resultado();
                foreach (var f in fuentes.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase))
                {
                    string archivo = Path.Combine(destino, f.Key);
                    if (File.Exists(archivo))
                    {
                        string ya = archivo;
                        if (new FileInfo(archivo).Length == f.Value.Largo && Iguales(() => File.OpenRead(ya), f.Value.Abrir))
                        {
                            r.Bancos.Add(f.Key);
                            continue;
                        }
                        papelera(archivo);
                        r.Reemplazados++;
                    }
                    using (Stream s = f.Value.Abrir())
                    using (var salida = new FileStream(archivo, FileMode.Create, FileAccess.Write))
                        s.CopyTo(salida);
                    r.Bancos.Add(f.Key);
                }
                string config = Path.Combine(juego, "config.blk");
                if (File.Exists(config))
                    r.ConfigCambiada = PrenderMods(config, respaldo);
                return r;
            }
            catch (InvalidDataException e)
            {
                throw new IOException("No es un zip que se pueda leer (" + e.Message + ")", e);
            }
            finally
            {
                foreach (ZipArchive z in zips)
                    z.Dispose();
            }
        }

        /// <summary>Los bancos puestos en sound\mod.</summary>
        public static List<string> Instalados(string juego)
        {
            string carpeta = Path.Combine(juego ?? "", Carpeta);
            if (juego == null || !Directory.Exists(carpeta))
                return new List<string>();
            return Directory.GetFiles(carpeta, "*.bank").Select(Path.GetFileName).OrderBy(n => n).ToList();
        }

        /// <summary>Manda a la papelera los bancos de sound\mod: vuelven las voces normales. Devuelve cuántos.</summary>
        public static int Quitar(string juego, Action<string> papelera)
        {
            var bancos = Instalados(juego);
            foreach (string b in bancos)
                papelera(Path.Combine(juego, Carpeta, b));
            return bancos.Count;
        }

        public static bool ModsPrendidos(string config)
        {
            if (!File.Exists(config))
                return false;
            string bloque = BloqueSound(File.ReadAllText(config).Replace("\r\n", "\n"), out _, out _);
            return bloque != null && Opcion.Matches(bloque).Cast<Match>().Any(m => m.Groups[2].Value == "yes");
        }

        /// <summary>enable_mod:b=yes en el bloque sound{} (copia en <paramref name="respaldo"/> la primera vez). True si cambió.</summary>
        public static bool PrenderMods(string config, string respaldo)
        {
            byte[] crudo = File.ReadAllBytes(config);
            string original = Encoding.UTF8.GetString(crudo);
            string finLinea = original.Contains("\r\n") ? "\r\n" : "\n";
            string texto = original.Replace("\r\n", "\n");
            string bloque = BloqueSound(texto, out int inicio, out int fin);
            string nuevo;
            if (bloque == null)
                nuevo = texto.TrimEnd('\n') + "\n\nsound{\n  enable_mod:b=yes\n}\n";
            else if (Opcion.Matches(bloque).Cast<Match>().Any(m => m.Groups[2].Value == "yes"))
                return false;
            else if (Opcion.IsMatch(bloque))
                nuevo = texto.Substring(0, inicio) + Opcion.Replace(bloque, "$1enable_mod:b=yes", 1) + texto.Substring(fin);
            else
                nuevo = texto.Substring(0, inicio) + "\n  enable_mod:b=yes" + texto.Substring(inicio);
            if (respaldo != null && !File.Exists(respaldo))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(respaldo));
                File.Copy(config, respaldo);
            }
            File.WriteAllBytes(config, new UTF8Encoding(false).GetBytes(nuevo.Replace("\n", finLinea)));
            return true;
        }

        /// <summary>Lo de adentro del bloque sound{…} de primer nivel (null si no hay), y dónde empieza y termina.</summary>
        static string BloqueSound(string texto, out int inicio, out int fin)
        {
            inicio = fin = -1;
            Match m = Bloque.Match(texto);
            if (!m.Success)
                return null;
            int nivel = 1, i = m.Index + m.Length;
            inicio = i;
            for (; i < texto.Length && nivel > 0; i++)
                nivel += texto[i] == '{' ? 1 : texto[i] == '}' ? -1 : 0;
            fin = i - 1;
            return texto.Substring(inicio, fin - inicio);
        }

        // ---------- de dónde sale cada banco ----------
        sealed class Fuente
        {
            public string Origen;
            public long Largo;
            public Func<Stream> Abrir;
        }

        static void Juntar(string ruta, Dictionary<string, Fuente> fuentes, List<ZipArchive> zips)
        {
            if (Directory.Exists(ruta))
            {
                foreach (string a in Directory.EnumerateFiles(ruta, "*", SearchOption.AllDirectories).OrderBy(a => a))
                    Juntar(a, fuentes, zips);
                return;
            }
            if (EsBanco(ruta))
            {
                string archivo = ruta;
                Sumar(fuentes, Path.GetFileName(ruta), new Fuente
                {
                    Origen = Path.GetFileName(Path.GetDirectoryName(ruta)), Largo = new FileInfo(ruta).Length,
                    Abrir = () => File.OpenRead(archivo),
                });
            }
            else if (ruta.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var zip = new ZipArchive(File.OpenRead(ruta), ZipArchiveMode.Read);
                zips.Add(zip);
                foreach (ZipArchiveEntry e in zip.Entries.Where(e => EsBanco(e.Name) && !e.FullName.Contains("__MACOSX")))
                {
                    ZipArchiveEntry entrada = e;
                    string carpeta = Path.GetDirectoryName(e.FullName.Replace('/', '\\'));
                    Sumar(fuentes, Instalador.Limpio(e.Name), new Fuente
                    {
                        Origen = string.IsNullOrEmpty(carpeta) ? Path.GetFileName(ruta) : carpeta, Largo = e.Length,
                        Abrir = () => entrada.Open(),
                    });
                }
            }
        }

        static void Sumar(Dictionary<string, Fuente> fuentes, string nombre, Fuente f)
        {
            Fuente ya;
            if (fuentes.TryGetValue(nombre, out ya))
            {
                if (ya.Largo != f.Largo || !Iguales(ya.Abrir, f.Abrir))
                    throw new IOException("Trae dos «" + nombre + "» distintos (" + ya.Origen + " y " + f.Origen +
                                          "): agrega cada carpeta por separado.");
                return;
            }
            fuentes[nombre] = f;
        }

        static bool Iguales(Func<Stream> uno, Func<Stream> otro)
        {
            using (Stream a = uno())
            using (Stream b = otro())
            {
                var x = new byte[1 << 16];
                var y = new byte[1 << 16];
                while (true)
                {
                    int n = Leer(a, x), m = Leer(b, y);
                    if (n != m)
                        return false;
                    if (n == 0)
                        return true;
                    for (int i = 0; i < n; i++)
                        if (x[i] != y[i])
                            return false;
                }
            }
        }

        static int Leer(Stream s, byte[] b)
        {
            int total = 0, n;
            while (total < b.Length && (n = s.Read(b, total, b.Length - total)) > 0)
                total += n;
            return total;
        }
    }
}
