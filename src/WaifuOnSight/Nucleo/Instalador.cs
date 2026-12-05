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
    /// Agrega miras desde .zip, .blk o carpetas. Cada mira va a <c>UserSights\all_tanks</c> (o a la carpeta de un
    /// tanque si el paquete la trae así) y cada preset a <c>UserSights\tank_sight_presets</c>. El juego no lee las que
    /// quedan sueltas en UserSights ni más adentro de una subcarpeta. Nunca pisa una mira distinta con el mismo
    /// nombre: la nueva queda como «nombre (2)».
    /// </summary>
    public static class Instalador
    {
        public const string Todos = "all_tanks";
        public const string Presets = "tank_sight_presets";
        const long Maximo = 64L << 20;
        const int Inicio = 1 << 16;

        /// <summary>Lo que pasó al agregar: los archivos nuevos, los que ya estaban iguales y lo que no era mira.</summary>
        public sealed class Resultado
        {
            public readonly List<string> Nuevas = new List<string>();
            public readonly List<string> Repetidas = new List<string>();
            public readonly List<string> Ignorados = new List<string>();

            public string Resumen()
            {
                int presets = Nuevas.Count(p => string.Equals(Path.GetFileName(Path.GetDirectoryName(p)), Presets,
                                                              StringComparison.OrdinalIgnoreCase));
                int miras = Nuevas.Count - presets;
                var partes = new List<string>();
                if (miras > 0)
                    partes.Add(miras == 1 ? "Agregada 1 mira" : "Agregadas " + miras + " miras");
                if (presets > 0)
                    partes.Add(presets == 1 ? "1 preset" : presets + " presets");
                string texto = partes.Count == 0 ? "No había miras nuevas" : string.Join(" y ", partes);
                if (Repetidas.Count > 0)
                    texto += Repetidas.Count == 1 ? " · 1 ya estaba" : " · " + Repetidas.Count + " ya estaban";
                if (Ignorados.Count > 0)
                    texto += " · " + Ignorados.Count + (Ignorados.Count == 1 ? " archivo no era mira" : " archivos no eran miras");
                return texto + ".";
            }
        }

        sealed class Entrada
        {
            public readonly string Ruta;
            public readonly byte[] Datos;
            public Entrada(string ruta, byte[] datos) { Ruta = ruta; Datos = datos; }
        }

        public static Resultado Agregar(IEnumerable<string> rutas, string userSights)
        {
            var entradas = new List<Entrada>();
            var r = new Resultado();
            foreach (string ruta in rutas)
            {
                if (Directory.Exists(ruta))
                {
                    string padre = Path.GetDirectoryName(Path.GetFullPath(ruta).TrimEnd('\\', '/')) ?? "";
                    foreach (string archivo in Directory.GetFiles(ruta, "*", SearchOption.AllDirectories).OrderBy(a => a))
                        Juntar(archivo, Path.GetFullPath(archivo).Substring(padre.Length).TrimStart('\\', '/'), entradas, r.Ignorados);
                }
                else
                {
                    Juntar(ruta, Path.GetFileName(ruta), entradas, r.Ignorados);
                }
            }
            foreach (Entrada e in entradas)
            {
                string nombre = NombreArchivo(e.Ruta);
                string texto = Encoding.UTF8.GetString(e.Datos, 0, Math.Min(e.Datos.Length, Inicio));
                string sub = Mira.EsMira(texto) ? Subcarpeta(e.Ruta) : Mira.EsPreset(texto) ? Presets : null;
                if (sub == null)
                {
                    r.Ignorados.Add(nombre);
                    continue;
                }
                string guardada = Guardar(Path.Combine(userSights, sub), nombre, e.Datos);
                if (guardada == null)
                    r.Repetidas.Add(nombre);
                else
                    r.Nuevas.Add(guardada);
            }
            return r;
        }

        /// <summary>Lleva a all_tanks una mira que quedó donde el juego no la lee. Devuelve dónde quedó.</summary>
        public static string Acomodar(string mira, string userSights)
        {
            string carpeta = Path.Combine(userSights, Todos);
            string nombre = Path.GetFileName(mira);
            string guardada = Guardar(carpeta, nombre, File.ReadAllBytes(mira));
            File.Delete(mira);
            return guardada ?? Path.Combine(carpeta, Limpio(nombre));
        }

        /// <summary>¿Está donde el juego la lee? (UserSights\&lt;carpeta&gt;\mira.blk)</summary>
        public static bool EnSuLugar(string mira, string userSights)
        {
            string padre = Path.GetDirectoryName(Path.GetFullPath(mira));
            string abuelo = padre == null ? null : Path.GetDirectoryName(padre);
            return abuelo != null && string.Equals(abuelo.TrimEnd('\\', '/'), Path.GetFullPath(userSights).TrimEnd('\\', '/'),
                                                   StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>La subcarpeta de UserSights que trae el paquete (all_tanks o la de un tanque); all_tanks si no trae.</summary>
        public static string Subcarpeta(string ruta)
        {
            string[] partes = ruta.Replace('\\', '/').Split('/');
            for (int i = partes.Length - 3; i >= 0; i--)
            {
                if (string.Equals(partes[i], Carpetas.UserSights, StringComparison.OrdinalIgnoreCase))
                {
                    string sub = Limpio(partes[i + 1]);
                    return sub.Length == 0 || string.Equals(sub, Presets, StringComparison.OrdinalIgnoreCase) ? Todos : sub;
                }
            }
            return Todos;
        }

        /// <summary>La guarda en la carpeta sin pisar nada; null si ya había una idéntica.</summary>
        static string Guardar(string carpeta, string nombre, byte[] datos)
        {
            Directory.CreateDirectory(carpeta);
            string limpio = Limpio(nombre);
            string sinExtension = Path.GetFileNameWithoutExtension(limpio), extension = Path.GetExtension(limpio);
            string destino = Path.Combine(carpeta, limpio);
            for (int n = 2; File.Exists(destino); n++)
            {
                if (File.ReadAllBytes(destino).SequenceEqual(datos))
                    return null;
                destino = Path.Combine(carpeta, sinExtension + " (" + n + ")" + extension);
            }
            using (var f = new FileStream(destino, FileMode.CreateNew, FileAccess.Write))
                f.Write(datos, 0, datos.Length);
            return destino;
        }

        static void Juntar(string archivo, string ruta, List<Entrada> entradas, List<string> ignorados)
        {
            string bajo = ruta.ToLowerInvariant();
            if (bajo.EndsWith(".blk") || bajo.EndsWith(".zip"))
            {
                if (new FileInfo(archivo).Length > Maximo)
                    throw new IOException(Path.GetFileName(archivo) + ": demasiado grande para ser una mira.");
                byte[] datos = File.ReadAllBytes(archivo);
                if (bajo.EndsWith(".blk"))
                    entradas.Add(new Entrada(ruta, datos));
                else
                    LeerZip(datos, Path.GetFileName(archivo), entradas, ignorados, 0);
            }
            else if (bajo.EndsWith(".rar") || bajo.EndsWith(".7z"))
            {
                ignorados.Add(NombreArchivo(ruta) + " (descomprímelo primero)");
            }
            else
            {
                ignorados.Add(NombreArchivo(ruta));
            }
        }

        static void LeerZip(byte[] datos, string origen, List<Entrada> entradas, List<string> ignorados, int nivel)
        {
            try
            {
                using (var zip = new ZipArchive(new MemoryStream(datos), ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry e in zip.Entries)
                    {
                        string ruta = e.FullName.Replace('\\', '/');
                        string bajo = ruta.ToLowerInvariant();
                        if (ruta.EndsWith("/") || bajo.Contains("__macosx/") || NombreArchivo(ruta).StartsWith("._"))
                            continue;
                        if (!bajo.EndsWith(".blk") && !(bajo.EndsWith(".zip") && nivel < 2))
                        {
                            ignorados.Add(NombreArchivo(ruta));
                            continue;
                        }
                        if (e.Length > Maximo)
                            throw new IOException(NombreArchivo(ruta) + ": demasiado grande para ser una mira.");
                        byte[] contenido;
                        using (Stream s = e.Open())
                        using (var m = new MemoryStream())
                        {
                            s.CopyTo(m);
                            contenido = m.ToArray();
                        }
                        if (bajo.EndsWith(".blk"))
                            entradas.Add(new Entrada(ruta, contenido));
                        else
                            LeerZip(contenido, ruta, entradas, ignorados, nivel + 1);
                    }
                }
            }
            catch (InvalidDataException e)
            {
                throw new IOException(origen + ": no es un zip que se pueda leer (" + e.Message + ")", e);
            }
        }

        public static string NombreArchivo(string ruta)
        {
            string r = ruta.Replace('\\', '/');
            return r.Substring(r.LastIndexOf('/') + 1);
        }

        /// <summary>Un nombre que Windows acepta.</summary>
        public static string Limpio(string nombre)
        {
            string limpio = Regex.Replace(nombre, "[<>:\"/\\\\|?*\\x00-\\x1f]", "_").Trim();
            return Regex.Replace(limpio, "[. ]+$", "");
        }
    }
}
