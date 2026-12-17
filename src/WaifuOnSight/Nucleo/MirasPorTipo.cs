using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WaifuOnSight
{
    /// <summary>
    /// Poner una mira a todos los tanques de un tipo (ligeros, antiaéreos…). El juego guarda la mira de cada tanque
    /// en la configuración de la cuenta, <c>production\global.blk</c> (texto con CRLF):
    /// <code>
    /// tankSightSettings{
    ///   us_m36{                    ← un vehículo
    ///     crosshair:t="Nier_2B_4_U"
    ///     crosshairColor:c=…  bulletType{…}
    ///   }
    ///   country_usa_3{…}           ← «todos los de esta nación y rango» (lo que hace el botón del juego)
    /// }
    /// </code>
    /// El juego no tiene «por tipo»: se escribe una entrada por vehículo. Solo para los que la persona usó (los de
    /// <c>unitsSettings</c> o de sus presets), no los ~1300 del juego.
    /// </summary>
    public static class MirasPorTipo
    {
        const int GuardarRespaldos = 15;
        static readonly Encoding Utf8 = new UTF8Encoding(false);

        /// <summary>Los tanques de un tipo que usó la persona y la mira de cada uno (null = la del juego).</summary>
        public sealed class Tipo
        {
            public string Clave;
            public string Nombre;
            public SortedDictionary<string, string> Vehiculos = new SortedDictionary<string, string>();

            /// <summary>¿Todos sus tanques tienen esta mira?</summary>
            public bool TodosCon(string mira) => Vehiculos.Count > 0 && Vehiculos.Values.All(m => m == mira);

            /// <summary>«Nier_2B_4_U (8), la del juego (2)»: qué miras tienen ahora, la más usada primero.</summary>
            public string Resumen() => string.Join(", ", Vehiculos.Values.GroupBy(m => m)
                .OrderByDescending(g => g.Count()).Select(g => (g.Key ?? "la del juego") + " (" + g.Count() + ")"));
        }

        /// <summary>Por tipo, en el orden de <see cref="Tanques.Tipos"/>: los tanques de la persona y su mira.</summary>
        public static List<Tipo> Estado(string texto, Dictionary<string, Tanque> tanques)
        {
            var rango = Bloque(texto, "tankSightSettings");
            var entradas = rango == null ? new Dictionary<string, (int, int)>() : Entradas(texto, rango.Value);
            var tipos = Tanques.Tipos.ToDictionary(t => t, t => new Tipo { Clave = t, Nombre = Tanques.Nombre(t) });
            foreach (string u in TusVehiculos(texto))
            {
                if (!tanques.TryGetValue(u, out Tanque t))
                    continue;
                string propia = entradas.TryGetValue(u, out var r) ? MiraDe(texto, r) : null;
                string deRango = entradas.TryGetValue(t.DeSuRango, out var rr) ? MiraDe(texto, rr) : null;
                tipos[t.Tipo].Vehiculos[u] = propia ?? deRango;
            }
            return Tanques.Tipos.Select(t => tipos[t]).ToList();
        }

        /// <summary>
        /// Dónde está puesta una mira: «En ligeros y antiaéreos (1 de 10)», o null si en ningún tanque.
        /// </summary>
        public static string Uso(string mira, IEnumerable<Tipo> estado)
        {
            var partes = new List<string>();
            foreach (Tipo t in estado)
            {
                int n = t.Vehiculos.Values.Count(m => m == mira);
                if (n > 0)
                    partes.Add(t.Nombre.ToLowerInvariant() + (n == t.Vehiculos.Count ? "" : " (" + n + " de " + t.Vehiculos.Count + ")"));
            }
            if (partes.Count == 0)
                return null;
            return "En " + (partes.Count == 1 ? partes[0]
                : string.Join(", ", partes.Take(partes.Count - 1)) + " y " + partes[partes.Count - 1]);
        }

        /// <summary>Lo mismo, leyendo el archivo global.blk.</summary>
        public static List<Tipo> Leer(string globalBlk, Dictionary<string, Tanque> tanques) =>
            Estado(Utf8.GetString(File.ReadAllBytes(globalBlk)), tanques);

        /// <summary>
        /// Pone <paramref name="mira"/> a esos vehículos: cambia su entrada o la crea. Una entrada nueva copia la de
        /// su nación y rango (la que el juego le aplica hoy: mismos colores y ajustes) y solo cambia la mira.
        /// Devuelve el texto nuevo y cuántos cambió.
        /// </summary>
        public static string Poner(string texto, string mira, ICollection<string> ids, Dictionary<string, Tanque> tanques,
                                   out int cambios)
        {
            if (!Regex.IsMatch(mira, "^[^\"\r\n{}]+$"))
                throw new ArgumentException("Nombre de mira inválido.");
            string nl = texto.Contains("\r\n") ? "\r\n" : "\n";
            var rango = Bloque(texto, "tankSightSettings");
            if (rango == null)
                throw new InvalidOperationException("Tu configuración todavía no tiene miras de tanque: elige una mira " +
                                                    "en el juego una vez y vuelve a probar.");
            var entradas = Entradas(texto, rango.Value);
            string general = Plantilla(texto, entradas, nl);
            // se copian antes de cambiar nada: después las posiciones de `entradas` ya no valen
            var plantillas = new Dictionary<string, string>();
            foreach (string u in ids.Where(u => !entradas.ContainsKey(u)))
                plantillas[u] = tanques.TryGetValue(u, out Tanque t) && entradas.TryGetValue(t.DeSuRango, out var r)
                    ? texto.Substring(r.Item1, r.Item2 + 1 - r.Item1) : general;

            cambios = 0;
            var poner = new Regex("crosshair:t=\"[^\"]*\"");
            string nueva = "crosshair:t=\"" + mira + "\"";
            // de atrás hacia adelante para no mover las posiciones que faltan
            foreach (var e in entradas.Where(e => ids.Contains(e.Key)).OrderByDescending(e => e.Value.Item1))
            {
                int ini = e.Value.Item1, fin = e.Value.Item2;
                string bloque = texto.Substring(ini, fin - ini);
                string nuevo = bloque.Contains("crosshair:t=\"")
                    ? poner.Replace(bloque, nueva, 1)
                    : ReemplazarPrimero(bloque, "{", "{" + nl + new string(' ', 10) + nueva);
                if (nuevo != bloque)
                {
                    texto = texto.Substring(0, ini) + nuevo + texto.Substring(fin);
                    cambios++;
                }
            }
            if (plantillas.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (var p in plantillas)
                {
                    string nombre = Regex.Match(p.Value, "^[ ]*([^{\\s]+)\\{").Groups[1].Value;
                    string e = ReemplazarPrimero(p.Value, nombre + "{", p.Key + "{");
                    sb.Append(nl).Append(poner.Replace(e, nueva, 1)).Append(nl);
                }
                int cierre = Bloque(texto, "tankSightSettings").Value.Item2;
                int inicioLinea = texto.LastIndexOf(nl, cierre, StringComparison.Ordinal) + nl.Length;
                texto = texto.Insert(inicioLinea, sb.ToString());
                cambios += plantillas.Count;
            }
            return texto;
        }

        /// <summary>Lo mismo sobre el archivo: guarda un respaldo en <paramref name="respaldos"/> antes de cambiarlo.</summary>
        public static int Poner(string globalBlk, string mira, ICollection<string> ids, Dictionary<string, Tanque> tanques,
                                string respaldos)
        {
            string texto = Poner(Utf8.GetString(File.ReadAllBytes(globalBlk)), mira, ids, tanques, out int cambios);
            if (cambios == 0)
                return 0;
            Respaldar(globalBlk, respaldos);
            string temporal = globalBlk + ".waifuonsight";
            File.WriteAllBytes(temporal, Utf8.GetBytes(texto));
            File.Replace(temporal, globalBlk, null);
            return cambios;
        }

        /// <summary>Los vehículos que usó la persona: los de <c>unitsSettings</c> y los de sus presets.</summary>
        public static HashSet<string> TusVehiculos(string texto)
        {
            var ids = new HashSet<string>();
            var rango = Bloque(texto, "unitsSettings");
            if (rango != null)
                ids.UnionWith(Entradas(texto, rango.Value).Keys);
            foreach (Match m in Regex.Matches(texto, "preset:t=\"[^|\"]*\\|[^|\"]*\\|([^|\"]*)\\|"))
                ids.UnionWith(m.Groups[1].Value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            return ids;
        }

        static string MiraDe(string texto, (int, int) r)
        {
            Match m = Regex.Match(texto.Substring(r.Item1, r.Item2 - r.Item1), "crosshair:t=\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>Una entrada existente para copiar sus colores y su recuadro de munición (o una mínima).</summary>
        static string Plantilla(string texto, Dictionary<string, (int, int)> entradas, string nl)
        {
            foreach (bool deVehiculo in new[] { true, false })
                foreach (var e in entradas)
                {
                    string bloque = texto.Substring(e.Value.Item1, e.Value.Item2 + 1 - e.Value.Item1);
                    if ((!deVehiculo || !e.Key.StartsWith("country_", StringComparison.Ordinal)) && bloque.Contains("crosshair:t="))
                        return bloque;
                }
            string s = new string(' ', 8);
            return s + "PLANTILLA{" + nl + s + "  crosshair:t=\"\"" + nl + s + "}";
        }

        /// <summary>
        /// (inicio de la línea «nombre{», posición de su «}») del primer bloque así llamado entre
        /// <paramref name="desde"/> y <paramref name="hasta"/>, o null. <paramref name="sangria"/>: la exacta.
        /// </summary>
        static (int, int)? Bloque(string texto, string nombre, int desde = 0, int hasta = -1, string sangria = null)
        {
            var patron = new Regex("^(" + (sangria != null ? Regex.Escape(sangria) : "[ ]*") + ")" + Regex.Escape(nombre) + "\\{",
                                   RegexOptions.Multiline);
            Match m = patron.Match(texto, desde);
            if (!m.Success || (hasta >= 0 && m.Index + m.Length > hasta))
                return null;
            int nivel = 0;
            bool comillas = false;
            for (int i = m.Index + m.Length - 1; i < texto.Length; i++)
            {
                char c = texto[i];
                if (c == '"')
                    comillas = !comillas;
                else if (!comillas && c == '{')
                    nivel++;
                else if (!comillas && c == '}' && --nivel == 0)
                    return (m.Index, i);
            }
            throw new FormatException("global.blk: el bloque " + nombre + " no cierra");
        }

        /// <summary>{nombre: (inicio, cierre)} de los bloques hijos directos de un bloque.</summary>
        static Dictionary<string, (int, int)> Entradas(string texto, (int, int) bloque)
        {
            var salida = new Dictionary<string, (int, int)>();
            var patron = new Regex("^([ ]*)([A-Za-z0-9_\\-.]+)\\{", RegexOptions.Multiline);
            int p = texto.IndexOf('{', bloque.Item1) + 1, fin = bloque.Item2;
            Match m;
            while ((m = patron.Match(texto, p)).Success && m.Index + m.Length <= fin)
            {
                var r = Bloque(texto, m.Groups[2].Value, m.Index, fin, m.Groups[1].Value).Value;
                if (!salida.ContainsKey(m.Groups[2].Value))
                    salida[m.Groups[2].Value] = r;
                p = r.Item2 + 1;
            }
            return salida;
        }

        static string ReemplazarPrimero(string texto, string viejo, string nuevo)
        {
            int i = texto.IndexOf(viejo, StringComparison.Ordinal);
            return i < 0 ? texto : texto.Substring(0, i) + nuevo + texto.Substring(i + viejo.Length);
        }

        static void Respaldar(string globalBlk, string respaldos)
        {
            Directory.CreateDirectory(respaldos);
            File.Copy(globalBlk, Path.Combine(respaldos, "global-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".blk"), true);
            foreach (string viejo in Directory.GetFiles(respaldos, "global-*.blk").OrderBy(f => f, StringComparer.Ordinal)
                                              .Reverse().Skip(GuardarRespaldos))
                File.Delete(viejo);
        }
    }
}
