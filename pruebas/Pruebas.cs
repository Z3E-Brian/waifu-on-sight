using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;

namespace WaifuOnSight.Pruebas
{
    /// <summary>Pruebas del núcleo y del dibujo. Uso: Pruebas.exe [carpeta para las imágenes]</summary>
    static class Pruebas
    {
        static int fallas;
        static string muestras;
        static string salida;

        static int Main(string[] args)
        {
            muestras = Path.Combine(Raiz(), "pruebas", "muestras");
            salida = Path.GetFullPath(args.Length > 0 ? args[0] : "salida");
            Directory.CreateDirectory(salida);
            // con coma decimal, como en una Windows en español: los números del .blk igual llevan punto
            Thread.CurrentThread.CurrentCulture = new CultureInfo("es-ES");

            Correr(LeeFiguraYRetícula);
            Correr(PosicionRespectoAlPuntoDeMira);
            Correr(ReconoceMirasYPresets);
            Correr(AgregaDesdeZipSinPisarNada);
            Correr(AcomodaLasSueltas);
            Correr(EncuentraLaCuentaMasUsada);
            Correr(InstalaVocesYPrendeLosMods);
            Correr(PrendeLosModsEnCualquierConfig);
            Correr(EncuentraElJuego);
            Correr(DibujaEnSuLugar);
            Console.WriteLine(fallas == 0 ? "Todo bien." : fallas + " fallas.");
            return fallas == 0 ? 0 : 1;
        }

        static void LeeFiguraYRetícula()
        {
            Mira estrella = Muestra("Estrella.blk");
            Igual(5, estrella.Lineas.Count, "las 5 puntas son figura");
            Igual(1, estrella.Reticula.Count, "la cruz es retícula");
            Mira rombo = Muestra("Rombo abajo.blk");
            Igual(4, rombo.Lineas.Count, "los 4 lados del rombo");
            Igual(1, rombo.Quads.Count, "el relleno del rombo es figura; el cuadradito del centro no");
            Igual(1 + 4, rombo.Reticula.Count, "cruz + los 4 lados del cuadradito del punto de mira");
            try
            {
                Mira.Leer("crosshair_distances{}\n");
                Falla("una mira sin líneas debería fallar");
            }
            catch (FormatException) { }
        }

        static void PosicionRespectoAlPuntoDeMira()
        {
            Igual("Arriba a la derecha", Muestra("Estrella.blk").Posicion(), "estrella");
            Igual("Izquierda", Muestra("Corazon.blk").Posicion(), "corazón");
            Igual("Abajo", Muestra("Rombo abajo.blk").Posicion(), "rombo");
            Igual("Arriba a la izquierda", Muestra(Path.Combine("suelta", "Circulo suelto.blk")).Posicion(), "círculo");
        }

        static void ReconoceMirasYPresets()
        {
            Cierto(Mira.EsMira(File.ReadAllText(Path.Combine(muestras, "Estrella.blk"))), "una mira es mira");
            Cierto(!Mira.EsMira("replace_tex{from:t=\"a\"; to:t=\"b\"} drawLines{}"), "un camuflaje no es mira");
            Cierto(Mira.EsPreset("crosshair:t=\"Estrella\"\nrangefinderProgressBarColor1:c=0,255,0,64\n"), "preset");
            Cierto(!Mira.EsPreset(File.ReadAllText(Path.Combine(muestras, "Estrella.blk"))), "una mira no es preset");
            Igual("all_tanks", Instalador.Subcarpeta("Pack/UserSights/all_tanks/a.blk"), "all_tanks");
            Igual("us_m1_abrams", Instalador.Subcarpeta("x/UserSights/us_m1_abrams/a.blk"), "carpeta de un tanque");
            Igual("all_tanks", Instalador.Subcarpeta("Mi mira/a.blk"), "sin UserSights");
            Igual("all_tanks", Instalador.Subcarpeta("UserSights/a.blk"), "suelta en UserSights");
            Igual("a_b_.blk", Instalador.Limpio("a:b?.blk"), "nombre que Windows acepta");
        }

        static void AgregaDesdeZipSinPisarNada()
        {
            string tmp = Temporal();
            string userSights = Path.Combine(tmp, "UserSights");
            string zip = Path.Combine(tmp, "Paquete de miras.zip");
            byte[] anidado = Zip(new Dictionary<string, byte[]> { { "Rombo abajo.blk", Bytes("Rombo abajo.blk") } });
            File.WriteAllBytes(zip, Zip(new Dictionary<string, byte[]>
            {
                { "Pack/UserSights/all_tanks/Estrella.blk", Bytes("Estrella.blk") },
                { "Pack/UserSights/us_m1_abrams/Corazon.blk", Bytes("Corazon.blk") },
                { "Pack/UserSights/tank_sight_presets/Mi preset.blk", Encoding.UTF8.GetBytes("crosshair:t=\"Estrella\"\nrangefinderTextScale:r=0.7\n") },
                { "Pack/leeme.txt", Encoding.UTF8.GetBytes("hola") },
                { "__MACOSX/Pack/._Estrella.blk", new byte[] { 0, 5, 22 } },
                { "Pack/extra.zip", anidado },
            }));

            Instalador.Resultado r = Instalador.Agregar(new[] { zip }, userSights);
            Cierto(File.Exists(Path.Combine(userSights, "all_tanks", "Estrella.blk")), "estrella en all_tanks");
            Cierto(File.Exists(Path.Combine(userSights, "us_m1_abrams", "Corazon.blk")), "corazón en la carpeta de su tanque");
            Cierto(File.Exists(Path.Combine(userSights, "all_tanks", "Rombo abajo.blk")), "el zip de adentro también");
            Cierto(File.Exists(Path.Combine(userSights, "tank_sight_presets", "Mi preset.blk")), "preset en su carpeta");
            Igual(4, r.Nuevas.Count, "cuatro archivos nuevos");
            Igual(1, r.Ignorados.Count, "solo el .txt se ignora (lo de __MACOSX ni cuenta)");
            Igual("Agregadas 3 miras y 1 preset · 1 archivo no era mira.", r.Resumen(), "resumen");

            Instalador.Resultado otraVez = Instalador.Agregar(new[] { zip }, userSights);
            Igual(0, otraVez.Nuevas.Count, "dos veces no duplica");
            Igual(4, otraVez.Repetidas.Count, "las cuatro ya estaban");

            string distinta = Path.Combine(tmp, "Estrella.blk");
            File.WriteAllText(distinta, File.ReadAllText(Path.Combine(muestras, "Estrella.blk")) + "// otra versión\n");
            Instalador.Agregar(new[] { distinta }, userSights);
            Cierto(File.Exists(Path.Combine(userSights, "all_tanks", "Estrella (2).blk")), "una distinta con el mismo nombre no pisa");
            Igual(Bytes("Estrella.blk").Length, new FileInfo(Path.Combine(userSights, "all_tanks", "Estrella.blk")).Length, "la original quedó igual");

            Instalador.Resultado carpeta = Instalador.Agregar(new[] { muestras }, Path.Combine(tmp, "Otra"));
            Igual(4, carpeta.Nuevas.Count, "una carpeta entera");
            Directory.Delete(tmp, true);
        }

        static void AcomodaLasSueltas()
        {
            string tmp = Temporal();
            string userSights = Path.Combine(tmp, "UserSights");
            Directory.CreateDirectory(Path.Combine(userSights, "all_tanks", "paquete"));
            string suelta = Path.Combine(userSights, "Circulo suelto.blk");
            string adentro = Path.Combine(userSights, "all_tanks", "paquete", "Estrella.blk");
            File.Copy(Path.Combine(muestras, "suelta", "Circulo suelto.blk"), suelta);
            File.Copy(Path.Combine(muestras, "Estrella.blk"), adentro);
            Cierto(!Instalador.EnSuLugar(suelta, userSights), "suelta en UserSights: el juego no la lee");
            Cierto(!Instalador.EnSuLugar(adentro, userSights), "muy adentro: tampoco");
            string acomodada = Instalador.Acomodar(suelta, userSights);
            Instalador.Acomodar(adentro, userSights);
            Cierto(Instalador.EnSuLugar(acomodada, userSights), "acomodada en all_tanks");
            Cierto(!File.Exists(suelta) && !File.Exists(adentro), "ya no quedan donde estaban");
            Cierto(File.Exists(Path.Combine(userSights, "all_tanks", "Estrella.blk")), "la de adentro también");
            Directory.Delete(tmp, true);
        }

        static void EncuentraLaCuentaMasUsada()
        {
            string tmp = Temporal();
            string documentos = Path.Combine(tmp, "Documents");
            string vieja = Path.Combine(documentos, "My Games", "WarThunder", "Saves", "111", "production");
            string nueva = Path.Combine(documentos, "My Games", "WarThunder", "Saves", "222", "production");
            Directory.CreateDirectory(vieja);
            Directory.CreateDirectory(nueva);
            File.WriteAllText(Path.Combine(vieja, "global.blk"), "");
            File.WriteAllText(Path.Combine(nueva, "global.blk"), "");
            File.SetLastWriteTimeUtc(Path.Combine(vieja, "global.blk"), DateTime.UtcNow.AddDays(-30));
            List<string> cuentas = Carpetas.Cuentas(new[] { documentos, Path.Combine(tmp, "No existe"), documentos });
            Igual(2, cuentas.Count, "dos cuentas, sin repetir");
            Igual(Path.GetFullPath(nueva), cuentas[0], "la usada hace poco primero");
            Igual(Path.Combine(nueva, "UserSights"), Carpetas.DeUserSights(nueva), "eligió production");
            Igual(Path.Combine(nueva, "UserSights"), Carpetas.DeUserSights(Path.GetDirectoryName(nueva) + "\\"), "eligió la de la cuenta");
            Igual(Path.Combine(nueva, "UserSights"), Carpetas.DeUserSights(Path.Combine(nueva, "UserSights")), "eligió UserSights");
            Directory.Delete(tmp, true);
        }

        static void InstalaVocesYPrendeLosMods()
        {
            string tmp = Temporal();
            string juego = Path.Combine(tmp, "War Thunder");
            Directory.CreateDirectory(Path.Combine(juego, "sound"));
            File.WriteAllText(Path.Combine(juego, "sound", "_crew_dialogs_ground_jp.bank"), "original");
            File.WriteAllText(Path.Combine(juego, "config.blk"), "graphics{\r\n  vsync:b=no\r\n}\r\nsound{\r\n  fmod_sound_enable:b=yes\r\n}\r\n");
            Cierto(Carpetas.EsJuego(juego), "reconoce la carpeta del juego");
            Cierto(!Carpetas.EsJuego(tmp), "y la que no es");
            string zip = Path.Combine(tmp, "GuP Crew.zip");
            File.WriteAllBytes(zip, Zip(new Dictionary<string, byte[]>
            {
                { "_crew_dialogs_ground_jp.bank", Encoding.UTF8.GetBytes("jp") },
                { "_crew_dialogs_ground_jp.assets.bank", Encoding.UTF8.GetBytes("jp assets") },
                { "Radio/crew_dialogs_common.bank", Encoding.UTF8.GetBytes("radio") },
                { "leeme.txt", Encoding.UTF8.GetBytes("hola") },
            }));
            Cierto(Sonido.TraeSonido(zip), "el zip trae sonidos");
            Cierto(!Sonido.TraeSonido(Path.Combine(muestras, "Estrella.blk")), "una mira no");

            var papelera = new List<string>();
            string respaldo = Path.Combine(tmp, "respaldo", "config.blk");
            Sonido.Resultado r = Sonido.Instalar(new[] { zip }, juego, papelera.Add, respaldo);
            string mod = Path.Combine(juego, "sound", "mod");
            Igual("jp", File.ReadAllText(Path.Combine(mod, "_crew_dialogs_ground_jp.bank")), "el banco va a sound\\mod");
            Cierto(File.Exists(Path.Combine(mod, "crew_dialogs_common.bank")), "sin la subcarpeta del zip");
            Cierto(!File.Exists(Path.Combine(mod, "leeme.txt")), "lo que no es banco no va");
            Igual("original", File.ReadAllText(Path.Combine(juego, "sound", "_crew_dialogs_ground_jp.bank")), "el original no se toca");
            Igual("graphics{\r\n  vsync:b=no\r\n}\r\nsound{\r\n  enable_mod:b=yes\r\n  fmod_sound_enable:b=yes\r\n}\r\n",
                  File.ReadAllText(Path.Combine(juego, "config.blk")), "enable_mod en sound{}, con fin de línea de Windows");
            Cierto(File.Exists(respaldo), "respaldo de config.blk");
            Cierto(r.ConfigCambiada, "avisa que prendió los mods");
            Igual("Voces instaladas: 3 bancos (radio, voces de tanque) · mods de sonido prendidos. Abre el juego para escucharlas.",
                  r.Resumen(), "resumen");

            Sonido.Resultado otraVez = Sonido.Instalar(new[] { zip }, juego, papelera.Add, respaldo);
            Igual(0, otraVez.Reemplazados, "lo mismo dos veces no reemplaza nada");
            Cierto(!otraVez.ConfigCambiada, "ya estaba prendido");
            File.WriteAllText(Path.Combine(tmp, "_crew_dialogs_ground_jp.bank"), "otro mod");
            Sonido.Resultado otro = Sonido.Instalar(new[] { Path.Combine(tmp, "_crew_dialogs_ground_jp.bank") }, juego, papelera.Add, respaldo);
            Igual(1, otro.Reemplazados, "el de otro mod se reemplaza");
            Igual(Path.Combine(mod, "_crew_dialogs_ground_jp.bank"), papelera.Single(), "y el viejo va a la papelera");

            string dos = Path.Combine(tmp, "Dos.zip");
            File.WriteAllBytes(dos, Zip(new Dictionary<string, byte[]>
            {
                { "A/_crew_dialogs_ground_de.bank", Encoding.UTF8.GetBytes("a") },
                { "B/_crew_dialogs_ground_de.bank", Encoding.UTF8.GetBytes("b") },
            }));
            try
            {
                Sonido.Instalar(new[] { dos }, juego, papelera.Add, respaldo);
                Falla("dos bancos distintos con el mismo nombre deberían fallar");
            }
            catch (IOException) { }
            Cierto(!File.Exists(Path.Combine(mod, "_crew_dialogs_ground_de.bank")), "y no instala nada a medias");

            Igual(3, Sonido.Instalados(juego).Count, "tres bancos puestos");
            Igual(3, Sonido.Quitar(juego, f => File.Delete(f)), "quitar las voces");
            Igual(0, Sonido.Instalados(juego).Count, "vuelven las normales");
            Directory.Delete(tmp, true);
        }

        static void PrendeLosModsEnCualquierConfig()
        {
            string tmp = Temporal();
            string c = Path.Combine(tmp, "config.blk");
            File.WriteAllText(c, "sound{\n  enable_mod:b=no\n  speakerMode:t=\"auto\"\n}\nvideo{\n}\n");
            Cierto(!Sonido.ModsPrendidos(c), "apagado");
            Cierto(Sonido.PrenderMods(c, null), "lo prende");
            Igual("sound{\n  enable_mod:b=yes\n  speakerMode:t=\"auto\"\n}\nvideo{\n}\n", File.ReadAllText(c), "cambia el no por yes");
            File.WriteAllText(c, "video{\n  sound{\n  }\n}\n");
            Sonido.PrenderMods(c, null);
            Cierto(Sonido.ModsPrendidos(c), "sin bloque sound de primer nivel: lo agrega");
            Cierto(File.ReadAllText(c).StartsWith("video{\n  sound{\n  }\n}"), "el sound de adentro de otro bloque no se toca");
            Directory.Delete(tmp, true);
        }

        static void EncuentraElJuego()
        {
            string vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n" +
                         "\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}\n";
            Igual(@"C:\Program Files (x86)\Steam|D:\SteamLibrary", string.Join("|", Carpetas.RutasDeVdf(vdf)), "bibliotecas de Steam");
            string primera = Carpetas.Juegos(new[] { @"D:\SteamLibrary" }, new[] { @"E:\Juegos\War Thunder" }).First();
            Igual(@"D:\SteamLibrary\steamapps\common\War Thunder", primera, "primero en Steam");
        }

        static void DibujaEnSuLugar()
        {
            foreach (string nombre in new[] { "Estrella.blk", "Corazon.blk", "Rombo abajo.blk" })
            {
                Mira m = Muestra(nombre);
                using (Bitmap img = Dibujo.Dibujar(m, 640))
                {
                    Igual(400, img.Height, nombre + ": 16:10");
                    double[] marco = Mira.Marco(m.Caja);
                    int cx = (int)Math.Round(-marco[0] / (marco[1] - marco[0]) * img.Width);
                    int cy = (int)Math.Round(-marco[2] / (marco[3] - marco[2]) * img.Height);
                    int r = (int)Math.Round(Math.Max(4, 640 / 90.0));
                    Cierto(Ambar(img.GetPixel(cx + r, cy)), nombre + ": el aro del punto de mira en (0, 0)");
                    int Px(double v, int a, int b) => (int)Math.Round((v - marco[a]) / (marco[b] - marco[a]) * (b == 1 ? img.Width : img.Height));
                    var figura = Rectangle.FromLTRB(Px(m.Caja[0], 0, 1), Px(m.Caja[2], 2, 3), Px(m.Caja[1], 0, 1), Px(m.Caja[3], 2, 3));
                    Cierto(Oscuros(img, figura) > 100, nombre + ": la figura se dibuja en su recuadro");
                    img.Save(Path.Combine(salida, Path.GetFileNameWithoutExtension(nombre) + ".png"), ImageFormat.Png);
                }
            }
        }

        // ---------- ayudas ----------
        static Mira Muestra(string nombre) => Mira.Leer(File.ReadAllText(Path.Combine(muestras, nombre)));

        static byte[] Bytes(string nombre) => File.ReadAllBytes(Path.Combine(muestras, nombre));

        static byte[] Zip(Dictionary<string, byte[]> archivos)
        {
            using (var m = new MemoryStream())
            {
                using (var zip = new ZipArchive(m, ZipArchiveMode.Create, true))
                    foreach (var a in archivos)
                        using (Stream s = zip.CreateEntry(a.Key).Open())
                            s.Write(a.Value, 0, a.Value.Length);
                return m.ToArray();
            }
        }

        static string Temporal()
        {
            string t = Path.Combine(Path.GetTempPath(), "miras-prueba-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(t);
            return t;
        }

        static string Raiz([CallerFilePath] string aqui = "") => Path.GetDirectoryName(Path.GetDirectoryName(aqui));

        static bool Ambar(Color c) => c.R > 180 && c.G > 110 && c.G < 200 && c.B < 120;

        static int Oscuros(Bitmap img, Rectangle zona)
        {
            int n = 0;
            for (int y = Math.Max(0, zona.Top); y < Math.Min(img.Height, zona.Bottom); y++)
                for (int x = Math.Max(0, zona.Left); x < Math.Min(img.Width, zona.Right); x++)
                    if (img.GetPixel(x, y).GetBrightness() < 0.5f)
                        n++;
            return n;
        }

        static void Correr(Action prueba)
        {
            try
            {
                prueba();
            }
            catch (Exception e)
            {
                Falla(prueba.Method.Name + " lanzó " + e);
            }
        }

        static void Cierto(bool condicion, string que)
        {
            if (!condicion)
                Falla(que);
        }

        static void Igual<T>(T esperado, T real, string que)
        {
            if (!EqualityComparer<T>.Default.Equals(esperado, real))
                Falla(que + ": esperaba «" + esperado + "», salió «" + real + "»");
        }

        static void Falla(string que)
        {
            fallas++;
            Console.WriteLine("FALLA: " + que);
        }
    }
}
