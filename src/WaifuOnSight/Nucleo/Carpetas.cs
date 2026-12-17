using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace WaifuOnSight
{
    /// <summary>
    /// Dónde guarda War Thunder las miras: <c>Saves\&lt;cuenta&gt;\production\UserSights</c> dentro de
    /// <c>Documentos\My Games\WarThunder</c> (a veces movido a OneDrive). Y dónde está instalado el juego (para los
    /// sonidos): en una biblioteca de Steam o donde lo puso el launcher de Gaijin.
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
                        // «last» no es una cuenta: el juego copia ahí la configuración de la última que entró
                        if (string.Equals(Path.GetFileName(cuenta), "last", StringComparison.OrdinalIgnoreCase))
                            continue;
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

        /// <summary>¿Es la carpeta del juego? (tiene config.blk y la carpeta sound)</summary>
        public static bool EsJuego(string carpeta) =>
            !string.IsNullOrEmpty(carpeta) && File.Exists(Path.Combine(carpeta, "config.blk")) &&
            Directory.Exists(Path.Combine(carpeta, "sound"));

        /// <summary>La carpeta del juego: en las bibliotecas de Steam, la que anotó su instalador, o los lugares de siempre.</summary>
        public static string Juego() => Juegos(BibliotecasSteam(), Instalados()).FirstOrDefault(EsJuego);

        public static IEnumerable<string> Juegos(IEnumerable<string> bibliotecasSteam, IEnumerable<string> instalados)
        {
            foreach (string b in bibliotecasSteam)
                yield return Path.Combine(b, "steamapps", "common", "War Thunder");
            foreach (string i in instalados)
                yield return i;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Path.Combine(local, "WarThunder");   // donde lo pone el launcher de Gaijin
            foreach (string disco in new[] { "C:", "D:", "E:" })
            {
                yield return disco + @"\Program Files\WarThunder";
                yield return disco + @"\Games\WarThunder";
                yield return disco + @"\WarThunder";
            }
        }

        /// <summary>Las bibliotecas de Steam: la de la instalación y las de libraryfolders.vdf.</summary>
        public static List<string> BibliotecasSteam()
        {
            var salida = new List<string>();
            string steam = Registro(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath")
                           ?? Registro(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            if (steam == null)
                return salida;
            steam = steam.Replace('/', '\\');
            salida.Add(steam);
            string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            try
            {
                if (File.Exists(vdf))
                    salida.AddRange(RutasDeVdf(File.ReadAllText(vdf)));
            }
            catch (IOException) { }
            return salida.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Los "path" de libraryfolders.vdf (con las barras escapadas: «D:\\SteamLibrary»).</summary>
        public static IEnumerable<string> RutasDeVdf(string vdf) =>
            Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

        /// <summary>InstallLocation de los programas instalados que se llaman War Thunder (el launcher de Gaijin).</summary>
        static IEnumerable<string> Instalados()
        {
            var salida = new List<string>();
            foreach (RegistryKey raiz in new[] { Registry.CurrentUser, Registry.LocalMachine })
            foreach (string rama in new[] { @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                                            @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                try
                {
                    using (RegistryKey k = raiz.OpenSubKey(rama))
                    {
                        if (k == null)
                            continue;
                        foreach (string sub in k.GetSubKeyNames())
                        {
                            using (RegistryKey p = k.OpenSubKey(sub))
                            {
                                if ((p?.GetValue("DisplayName") as string)?.IndexOf("War Thunder", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                    p.GetValue("InstallLocation") is string lugar && lugar.Length > 0)
                                    salida.Add(lugar.TrimEnd('\\'));
                            }
                        }
                    }
                }
                catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is IOException) { }
            }
            return salida;
        }

        static string Registro(RegistryKey raiz, string rama, string valor)
        {
            try
            {
                using (RegistryKey k = raiz.OpenSubKey(rama))
                    return k?.GetValue(valor) as string;
            }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        static DateTime UltimoUso(string produccion)
        {
            string global = Path.Combine(produccion, "global.blk");
            return File.Exists(global) ? File.GetLastWriteTimeUtc(global) : Directory.GetLastWriteTimeUtc(produccion);
        }
    }
}
