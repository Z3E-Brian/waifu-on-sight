using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WaifuOnSight
{
    /// <summary>
    /// Dónde guarda War Thunder las miras: <c>Saves\&lt;cuenta&gt;\production\UserSights</c> dentro de
    /// <c>Documentos\My Games\WarThunder</c> (a veces movido a OneDrive).
    /// </summary>
    public static class Carpetas
    {
        public const string UserSights = "UserSights";

        /// <summary>Las carpetas de Documentos posibles de esta persona.</summary>
        public static List<string> Documentos()
        {
            string casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string oneDrive = Environment.GetEnvironmentVariable("OneDrive");
            var salida = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            foreach (string nombre in new[] { "Documents", "Documentos" })
            {
                salida.Add(Path.Combine(casa, nombre));
                salida.Add(Path.Combine(casa, "OneDrive", nombre));
                if (!string.IsNullOrWhiteSpace(oneDrive))
                    salida.Add(Path.Combine(oneDrive, nombre));
            }
            return salida.Where(d => !string.IsNullOrEmpty(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Las carpetas «production» de las cuentas, la usada más recientemente primero.</summary>
        public static List<string> Cuentas(IEnumerable<string> documentos)
        {
            var encontradas = new List<string>();
            foreach (string doc in documentos)
            {
                string saves = Path.Combine(doc, "My Games", "WarThunder", "Saves");
                if (!Directory.Exists(saves))
                    continue;
                try
                {
                    foreach (string cuenta in Directory.GetDirectories(saves))
                    {
                        string produccion = Path.GetFullPath(Path.Combine(cuenta, "production"));
                        if (Directory.Exists(produccion) && !encontradas.Contains(produccion, StringComparer.OrdinalIgnoreCase))
                            encontradas.Add(produccion);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return encontradas.OrderByDescending(UltimoUso).ToList();
        }

        /// <summary>UserSights a partir de la carpeta que eligió la persona: la misma, «production» o la de la cuenta.</summary>
        public static string DeUserSights(string elegida)
        {
            elegida = elegida.TrimEnd('\\', '/');
            if (string.Equals(Path.GetFileName(elegida), UserSights, StringComparison.OrdinalIgnoreCase))
                return elegida;
            if (Directory.Exists(Path.Combine(elegida, "production")))
                return Path.Combine(elegida, "production", UserSights);
            return Path.Combine(elegida, UserSights);
        }

        static DateTime UltimoUso(string produccion)
        {
            string global = Path.Combine(produccion, "global.blk");
            return File.Exists(global) ? File.GetLastWriteTimeUtc(global) : Directory.GetLastWriteTimeUtc(produccion);
        }
    }
}
