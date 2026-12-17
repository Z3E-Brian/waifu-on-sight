using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ZstdSharp;

namespace WaifuOnSight
{
    /// <summary>Un tanque del juego: su tipo (ligeros, medianos…), su nación y su rango.</summary>
    public sealed class Tanque
    {
        public readonly string Tipo;
        public readonly string Pais;
        public readonly int Rango;

        public Tanque(string tipo, string pais, int rango)
        {
            Tipo = tipo;
            Pais = pais;
            Rango = rango;
        }

        /// <summary>La entrada de tankSightSettings que el juego le aplica si no tiene una propia («country_usa_3»).</summary>
        public string DeSuRango => Pais + "_" + Rango.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// El tipo de cada tanque, leído de los archivos del juego: <c>config/wpcost.blk</c> (clase, nación y rango) y
    /// <c>config/unittags.blk</c> (ligeros y medianos comparten clase; los separa la etiqueta type_light_tank), los dos
    /// dentro de <c>char.vromfs.bin</c>.
    /// <code>
    /// vromfs:  «VRFs»/«VRFx», plataforma, tamaño, tamaño empaquetado (26 bits) y los datos en zstd, con 16 bytes del
    ///          principio y 16 del final mezclados por XOR. Adentro: tabla de nombres y tabla de (posición, tamaño).
    /// blk:     1 byte de tipo (3 = «slim», 4 = slim + zstd). Slim: uleb(0) uleb(bloques) uleb(parámetros)
    ///          uleb(tamaño datos) datos, parámetros × (u32: nombre 24 bits + tipo 8 bits, u32: valor o posición),
    ///          bloques × uleb(nombre+1) uleb(nº parámetros) uleb(nº hijos) [uleb(primer hijo)].
    /// nombres: archivo «nm» del vromfs: 40 bytes de hash y zstd con uleb(cuántos) uleb(tamaño) nombres\0…
    /// </code>
    /// </summary>
    public static class Tanques
    {
        public const string Ligeros = "ligeros", Medianos = "medianos", Pesados = "pesados",
                            Cazatanques = "cazatanques", Antiaereos = "antiaereos";

        /// <summary>Los tipos en el orden en que se muestran.</summary>
        public static readonly string[] Tipos = { Ligeros, Medianos, Pesados, Cazatanques, Antiaereos };

        public static string Nombre(string tipo)
        {
            switch (tipo)
            {
                case Ligeros: return "Ligeros";
                case Medianos: return "Medianos";
                case Pesados: return "Pesados";
                case Cazatanques: return "Cazatanques";
                case Antiaereos: return "Antiaéreos";
                default: return tipo;
            }
        }

        const int VersionCache = 1;
        static readonly uint[] Xor = { 0xAA55AA55, 0xF00FF00F, 0xAA55AA55, 0x12481248 };
        static readonly uint[] XorAlReves = { 0x12481248, 0xAA55AA55, 0xF00FF00F, 0xAA55AA55 };
        static readonly Dictionary<string, string> Clases = new Dictionary<string, string>
        {
            ["exp_SPAA"] = Antiaereos,
            ["exp_tank_destroyer"] = Cazatanques,
            ["exp_heavy_tank"] = Pesados,
            ["exp_tank"] = Medianos,
        };
        const string EtiquetaLigero = "type_light_tank";

        /// <summary>
        /// {id del vehículo: tanque} de todos los tanques del juego. Se guarda en <paramref name="cache"/> mientras
        /// el juego no se actualice (leerlo tarda un par de segundos).
        /// </summary>
        public static Dictionary<string, Tanque> DelJuego(string juego, string cache)
        {
            var char_ = new FileInfo(Path.Combine(juego, "char.vromfs.bin"));
            string firma = char_.Length + "|" + char_.LastWriteTimeUtc.Ticks + "|" + VersionCache;
            Dictionary<string, Tanque> guardados = LeerCache(cache, firma);
            if (guardados != null)
                return guardados;

            Dictionary<string, byte[]> archivos = ArchivosVromfs(LeerVromfs(File.ReadAllBytes(char_.FullName)));
            List<string> nombres = NombresCompartidos(archivos["nm"]);
            Dictionary<string, object> wpcost = LeerBlk(archivos["config/wpcost.blk"], nombres);
            Dictionary<string, object> etiquetas = LeerBlk(archivos["config/unittags.blk"], nombres);
            var tanques = new Dictionary<string, Tanque>();
            foreach (KeyValuePair<string, object> u in wpcost)
            {
                if (!(u.Value is Dictionary<string, object> d) || !(d.TryGetValue("unitClass", out object c) && c is string clase)
                    || !Clases.TryGetValue(clase, out string tipo))
                    continue;
                if (tipo == Medianos && EsLigero(etiquetas, u.Key))
                    tipo = Ligeros;
                string pais = d.TryGetValue("country", out object p) ? p as string ?? "" : "";
                int rango = d.TryGetValue("rank", out object r) && r is int n ? n : 0;
                tanques[u.Key] = new Tanque(tipo, pais, rango);
            }
            GuardarCache(cache, firma, tanques);
            return tanques;
        }

        static bool EsLigero(Dictionary<string, object> etiquetas, string id) =>
            etiquetas.TryGetValue(id, out object e) && e is Dictionary<string, object> d &&
            d.TryGetValue("tags", out object t) && t is Dictionary<string, object> tags &&
            tags.TryGetValue(EtiquetaLigero, out object si) && si is bool b && b;

        static Dictionary<string, Tanque> LeerCache(string cache, string firma)
        {
            try
            {
                if (cache == null || !File.Exists(cache))
                    return null;
                string[] lineas = File.ReadAllLines(cache, Encoding.UTF8);
                if (lineas.Length == 0 || lineas[0] != firma)
                    return null;
                var salida = new Dictionary<string, Tanque>();
                foreach (string linea in lineas.Skip(1))
                {
                    string[] c = linea.Split('\t');
                    if (c.Length == 4)
                        salida[c[0]] = new Tanque(c[1], c[2], int.Parse(c[3], CultureInfo.InvariantCulture));
                }
                return salida;
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        static void GuardarCache(string cache, string firma, Dictionary<string, Tanque> tanques)
        {
            if (cache == null)
                return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cache));
                File.WriteAllLines(cache, new[] { firma }.Concat(tanques.Select(t =>
                    t.Key + "\t" + t.Value.Tipo + "\t" + t.Value.Pais + "\t" + t.Value.Rango.ToString(CultureInfo.InvariantCulture))),
                    new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        // ---------- vromfs ----------
        /// <summary>El contenido de un .vromfs.bin, descomprimido.</summary>
        public static byte[] LeerVromfs(byte[] d)
        {
            string magia = Encoding.ASCII.GetString(d, 0, 4);
            if (magia != "VRFs" && magia != "VRFx")
                throw new FormatException("No es un .vromfs.bin");
            int tamano = BitConverter.ToInt32(d, 8);
            int largo = (int)(BitConverter.ToUInt32(d, 12) & 0x3FFFFFF);
            int desde = 16 + (magia == "VRFx" ? BitConverter.ToUInt16(d, 16) : 0);
            if (largo == 0)   // sin comprimir
                return Sub(d, desde, tamano);
            byte[] datos = Sub(d, desde, largo);
            if (datos.Length >= 16)
                Desmezclar(datos, 0, Xor);
            if (datos.Length >= 32)
                Desmezclar(datos, (datos.Length & 0x03FFFFFC) - 16, XorAlReves);
            return Zstd(datos, 0, datos.Length);
        }

        static void Desmezclar(byte[] datos, int pos, uint[] claves)
        {
            for (int i = 0; i < claves.Length; i++)
            {
                uint v = BitConverter.ToUInt32(datos, pos + 4 * i) ^ claves[i];
                BitConverter.GetBytes(v).CopyTo(datos, pos + 4 * i);
            }
        }

        /// <summary>{ruta: contenido} de un vromfs ya descomprimido.</summary>
        public static Dictionary<string, byte[]> ArchivosVromfs(byte[] datos)
        {
            int posNombres = BitConverter.ToInt32(datos, 0);
            int cuantos = BitConverter.ToInt32(datos, 4);
            int posDatos = BitConverter.ToInt32(datos, 16);
            var salida = new Dictionary<string, byte[]>();
            for (int i = 0; i < cuantos; i++)
            {
                int p = (int)BitConverter.ToInt64(datos, posNombres + 8 * i);
                int fin = Array.IndexOf(datos, (byte)0, p);
                string nombre = Encoding.GetEncoding(28591).GetString(datos, p, fin - p).TrimStart('\xff', '?');
                int inicio = BitConverter.ToInt32(datos, posDatos + 16 * i);
                int tamano = BitConverter.ToInt32(datos, posDatos + 16 * i + 4);
                salida[nombre] = Sub(datos, inicio, tamano);
            }
            return salida;
        }

        /// <summary>La tabla de nombres que comparten los .blk del vromfs (su archivo «nm»).</summary>
        public static List<string> NombresCompartidos(byte[] nm)
        {
            byte[] b = Zstd(nm, 40, nm.Length - 40);
            int p = 0;
            int cuantos = Uleb(b, ref p);
            int tamano = Uleb(b, ref p);
            var salida = new List<string>(cuantos);
            int inicio = p;
            for (int i = p; i < p + tamano && salida.Count < cuantos; i++)
                if (b[i] == 0)
                {
                    salida.Add(Encoding.UTF8.GetString(b, inicio, i - inicio));
                    inicio = i + 1;
                }
            return salida;
        }

        // ---------- blk binario «slim» ----------
        /// <summary>Un .blk slim como diccionario anidado (si un nombre se repite, vale el primero).</summary>
        public static Dictionary<string, object> LeerBlk(byte[] archivo, List<string> nombres)
        {
            if (archivo[0] != 3 && archivo[0] != 4)
                throw new FormatException("Formato de blk " + archivo[0] + " no soportado");
            byte[] b = archivo[0] == 4 ? Zstd(archivo, 1, archivo.Length - 1) : Sub(archivo, 1, archivo.Length - 1);
            int p = 0;
            if (Uleb(b, ref p) != 0)
                throw new FormatException("blk con nombres propios: no es slim");
            int nBloques = Uleb(b, ref p);
            int nParam = Uleb(b, ref p);
            int tamDatos = Uleb(b, ref p);
            int datos = p;
            p += tamDatos;
            int info = p;
            p += nParam * 8;

            var bloques = new (int nombre, int nPar, int nHijos, int primero)[nBloques];
            for (int i = 0; i < nBloques; i++)
            {
                int nombre = Uleb(b, ref p), nPar = Uleb(b, ref p), nHijos = Uleb(b, ref p);
                bloques[i] = (nombre, nPar, nHijos, nHijos > 0 ? Uleb(b, ref p) : 0);
            }
            var parametros = new Dictionary<string, object>[nBloques];
            int k = 0;
            for (int i = 0; i < nBloques; i++)
            {
                var d = new Dictionary<string, object>();
                for (int j = 0; j < bloques[i].nPar; j++, k++)
                {
                    uint crudo = BitConverter.ToUInt32(b, info + 8 * k);
                    uint v = BitConverter.ToUInt32(b, info + 8 * k + 4);
                    string nombre = nombres[(int)(crudo & 0xFFFFFF)];
                    if (!d.ContainsKey(nombre))
                        d[nombre] = Valor(b, datos, (int)(crudo >> 24), v, nombres);
                }
                parametros[i] = d;
            }

            Dictionary<string, object> Armar(int i)
            {
                var d = parametros[i];
                for (int j = bloques[i].primero; j < bloques[i].primero + bloques[i].nHijos; j++)
                {
                    string nombre = nombres[bloques[j].nombre - 1];
                    if (!d.ContainsKey(nombre))
                        d[nombre] = Armar(j);
                }
                return d;
            }
            return Armar(0);
        }

        static object Valor(byte[] b, int datos, int tipo, uint v, List<string> nombres)
        {
            switch (tipo)
            {
                case 1:   // texto: en la tabla compartida (bit alto) o en los datos del archivo
                    if ((v & 0x80000000) != 0)
                        return nombres[(int)(v & 0x7FFFFFFF)];
                    int ini = datos + (int)v;
                    return Encoding.UTF8.GetString(b, ini, Array.IndexOf(b, (byte)0, ini) - ini);
                case 2: return unchecked((int)v);
                case 3: return BitConverter.ToSingle(BitConverter.GetBytes(v), 0);
                case 9: return v != 0;
                default: return v;   // vectores, colores: no hacen falta aquí
            }
        }

        // ---------- utilidades ----------
        static int Uleb(byte[] b, ref int p)
        {
            int valor = 0, desplazar = 0;
            while (true)
            {
                byte x = b[p++];
                valor |= (x & 0x7F) << desplazar;
                desplazar += 7;
                if (x < 0x80)
                    return valor;
            }
        }

        static byte[] Sub(byte[] b, int inicio, int largo)
        {
            var salida = new byte[largo];
            Buffer.BlockCopy(b, inicio, salida, 0, largo);
            return salida;
        }

        static byte[] Zstd(byte[] b, int inicio, int largo)
        {
            using (var entrada = new MemoryStream(b, inicio, largo))
            using (var zstd = new DecompressionStream(entrada))
            using (var salida = new MemoryStream())
            {
                zstd.CopyTo(salida);
                return salida.ToArray();
            }
        }
    }
}
