using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace WaifuOnSight
{
    /// <summary>
    /// La ventana: las miras de la cuenta dibujadas en el visor. Se agregan arrastrando .zip, .blk o carpetas (o con
    /// el botón), y las que quedaron donde el juego no las lee se acomodan con un clic. Un .zip de voces (bancos de
    /// sonido) que se arrastre va a la carpeta del juego. Una mira se puede poner a todos los tanques de un tipo
    /// (ligeros, antiaéreos…): eso va a la configuración de la cuenta (global.blk).
    /// </summary>
    sealed class Ventana : Form
    {
        readonly float escala;
        readonly FlowLayoutPanel lista;
        readonly Label vacio;
        readonly Label subtitulo;
        readonly Label carpetaTexto;
        readonly Label mensaje;
        readonly Button acomodarTodas;
        readonly Button quitarVoces;
        readonly Timer borrarMensaje = new Timer { Interval = 9000 };
        readonly Dictionary<string, Dibujado> dibujos = new Dictionary<string, Dibujado>();
        string userSights;
        string juego;
        Task<Dictionary<string, Tanque>> tanques;   // el tipo de cada tanque del juego (se lee aparte: tarda un poco)
        List<MirasPorTipo.Tipo> porTipo;            // los tanques de la cuenta por tipo, con su mira
        string firma;
        bool instalando;

        sealed class Dibujado
        {
            public Image Imagen;
            public string Posicion;
            public string Error;
        }

        static string Datos => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WaifuOnSight");
        static string Configuracion => Path.Combine(Datos, "carpeta.txt");
        static string ConfiguracionJuego => Path.Combine(Datos, "juego.txt");
        static string RespaldoConfig => Path.Combine(Datos, "config.blk.antes-voces");
        static string CacheTanques => Path.Combine(Datos, "tanques.txt");
        static string Respaldos => Path.Combine(Datos, "respaldos");
        string GlobalBlk => userSights == null ? null : Path.Combine(Path.GetDirectoryName(userSights), "global.blk");

        public Ventana()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))   // la pantalla; CreateGraphics crearía la ventana antes de tiempo
                escala = g.DpiX / 96f;
            Text = "Waifu on Sight";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Tema.Fondo;
            ForeColor = Tema.Texto;
            Font = Tema.Normal;
            Rectangle pantalla = Screen.PrimaryScreen.WorkingArea;   // que entre entera, también en pantallas chicas
            Size = new Size(Math.Min(E(1060), pantalla.Width * 9 / 10), Math.Min(E(760), pantalla.Height * 9 / 10));
            MinimumSize = new Size(E(520), E(420));
            StartPosition = FormStartPosition.CenterScreen;
            AllowDrop = true;

            // arriba: título, cuántas hay y los botones
            var arriba = new Panel { Dock = DockStyle.Top, Height = E(84), Padding = new Padding(E(24), E(16), E(24), E(8)) };
            var botones = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, E(8), 0, 0),
            };
            acomodarTodas = Tema.Boton("Acomodar", false);
            acomodarTodas.Visible = false;
            acomodarTodas.Click += (s, e) => AcomodarSueltas();
            quitarVoces = Tema.Boton("Quitar voces", false);
            quitarVoces.Visible = false;
            quitarVoces.Click += (s, e) => QuitarVoces();
            Button agregar = Tema.Boton("Agregar…", true);
            agregar.Click += (s, e) => ElegirArchivos();
            Button abrir = Tema.Boton("Abrir carpeta", false);
            abrir.Click += (s, e) => AbrirCarpeta();
            foreach (Button b in new[] { acomodarTodas, quitarVoces, abrir, agregar })
            {
                b.Margin = new Padding(E(8), 0, 0, 0);
                botones.Controls.Add(b);
            }
            var titulo = new Label { Text = "Waifu on Sight", Font = Tema.Titulo, AutoSize = true, Location = new Point(E(22), E(12)) };
            subtitulo = new Label { ForeColor = Tema.Tenue, AutoSize = true, Location = new Point(E(25), E(50)) };
            arriba.Controls.Add(botones);
            arriba.Controls.Add(titulo);
            arriba.Controls.Add(subtitulo);

            // abajo: la carpeta de la cuenta y el resultado de lo último que se hizo
            var abajo = new Panel { Dock = DockStyle.Bottom, Height = E(38), BackColor = Tema.Tarjeta, Padding = new Padding(E(24), 0, E(24), 0) };
            carpetaTexto = new Label { Dock = DockStyle.Fill, ForeColor = Tema.Tenue, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            var cambiar = new LinkLabel
            {
                Text = "Cambiar carpeta", Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight,
                LinkColor = Tema.Acento, ActiveLinkColor = Tema.Acento, LinkBehavior = LinkBehavior.HoverUnderline,
                Padding = new Padding(E(12), E(10), 0, 0),
            };
            cambiar.LinkClicked += (s, e) => ElegirCarpeta();
            mensaje = new Label { Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(E(12), E(11), 0, 0) };
            abajo.Controls.Add(carpetaTexto);
            abajo.Controls.Add(mensaje);
            abajo.Controls.Add(cambiar);
            borrarMensaje.Tick += (s, e) => { mensaje.Text = ""; borrarMensaje.Stop(); };

            // en medio: las tarjetas, o qué hacer si todavía no hay
            lista = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(E(16), 0, E(16), E(16)), AllowDrop = true };
            vacio = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Tema.Tenue, Font = Tema.Letra(12f), AllowDrop = true };
            Controls.Add(lista);
            Controls.Add(vacio);
            Controls.Add(abajo);
            Controls.Add(arriba);
            lista.BringToFront();
            vacio.BringToFront();

            foreach (Control c in new Control[] { this, lista, vacio })
            {
                c.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                c.DragDrop += (s, e) => Agregar((string[])e.Data.GetData(DataFormats.FileDrop));
            }
            Activated += (s, e) => Recargar(false);   // por si cambió algo afuera (el juego, el explorador)

            userSights = CarpetaInicial();
            juego = JuegoInicial();
            CargarTanques();
            Recargar(true);
        }

        int E(float v) => (int)Math.Round(v * escala);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Tema.TituloOscuro(this);
            Tema.ScrollOscuro(lista);
        }

        // ---------- carpeta ----------
        static string CarpetaInicial()
        {
            try
            {
                if (File.Exists(Configuracion))
                {
                    string guardada = File.ReadAllText(Configuracion, Encoding.UTF8).Trim();
                    if (Directory.Exists(Path.GetDirectoryName(guardada)))
                        return guardada;
                }
            }
            catch (IOException) { }
            string cuenta = Carpetas.Cuentas(Carpetas.Documentos()).FirstOrDefault();
            return cuenta == null ? null : Path.Combine(cuenta, Carpetas.UserSights);
        }

        void ElegirCarpeta()
        {
            using (var dialogo = new FolderBrowserDialog
            {
                Description = "Elige la carpeta de tu cuenta de War Thunder:\nDocumentos › My Games › WarThunder › Saves › (un número)",
                ShowNewFolderButton = false,
            })
            {
                if (userSights != null && Directory.Exists(Path.GetDirectoryName(userSights)))
                    dialogo.SelectedPath = Path.GetDirectoryName(userSights);
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                    return;
                userSights = Carpetas.DeUserSights(dialogo.SelectedPath);
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Configuracion));
                File.WriteAllText(Configuracion, userSights, Encoding.UTF8);
            }
            catch (IOException) { }
            Recargar(true);
        }

        static string JuegoInicial()
        {
            try
            {
                if (File.Exists(ConfiguracionJuego))
                {
                    string guardada = File.ReadAllText(ConfiguracionJuego, Encoding.UTF8).Trim();
                    if (Carpetas.EsJuego(guardada))
                        return guardada;
                }
            }
            catch (IOException) { }
            return Carpetas.Juego();
        }

        /// <summary>La carpeta del juego (para las voces); si no la encontró, la pide.</summary>
        bool HayJuego()
        {
            if (Carpetas.EsJuego(juego))
                return true;
            using (var dialogo = new FolderBrowserDialog
            {
                Description = "No encontré dónde está instalado War Thunder. Elige su carpeta (la que tiene config.blk " +
                              "y la carpeta sound; con Steam: steamapps › common › War Thunder)",
                ShowNewFolderButton = false,
            })
            {
                while (dialogo.ShowDialog(this) == DialogResult.OK)
                {
                    if (Carpetas.EsJuego(dialogo.SelectedPath))
                    {
                        juego = dialogo.SelectedPath;
                        CargarTanques();
                        try
                        {
                            Directory.CreateDirectory(Datos);
                            File.WriteAllText(ConfiguracionJuego, juego, Encoding.UTF8);
                        }
                        catch (IOException) { }
                        return true;
                    }
                    MessageBox.Show(this, "Esa no es la carpeta del juego: no tiene config.blk ni la carpeta sound.",
                                    "Waifu on Sight", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            return false;
        }

        /// <summary>¿War Thunder está cerrado? Si no, avisa que <paramref name="que"/> no se puede cambiar así.</summary>
        bool JuegoCerrado(string que)
        {
            if (!Process.GetProcessesByName("aces").Any())
                return true;
            Avisar("Cierra War Thunder primero: con el juego abierto no se pueden cambiar " + que + ".", Tema.Mal);
            return false;
        }

        bool HayCarpeta()
        {
            if (userSights != null)
                return true;
            MessageBox.Show(this, "No encontré la carpeta de War Thunder. Abre el juego una vez o elígela a mano.",
                            "Waifu on Sight", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ElegirCarpeta();
            return userSights != null;
        }

        void AbrirCarpeta()
        {
            if (!HayCarpeta())
                return;
            Directory.CreateDirectory(Path.Combine(userSights, Instalador.Todos));
            Process.Start("explorer.exe", "\"" + userSights + "\"");
        }

        public void MostrarEnCarpeta(string ruta)
        {
            Process.Start("explorer.exe", "/select,\"" + ruta + "\"");
        }

        // ---------- agregar, acomodar, quitar ----------
        void ElegirArchivos()
        {
            using (var dialogo = new OpenFileDialog
            {
                Title = "Agregar miras o voces",
                Filter = "Miras y voces (*.zip; *.blk; *.bank)|*.zip;*.blk;*.bank|Todos los archivos|*.*",
                Multiselect = true,
            })
            {
                string descargas = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (Directory.Exists(descargas))
                    dialogo.InitialDirectory = descargas;
                if (dialogo.ShowDialog(this) == DialogResult.OK)
                    Agregar(dialogo.FileNames);
            }
        }

        void Agregar(string[] rutas)
        {
            if (rutas == null || rutas.Length == 0)
                return;
            string[] voces = rutas.Where(Sonido.TraeSonido).ToArray();
            if (voces.Length > 0)
                AgregarVoces(voces);
            rutas = rutas.Except(voces).ToArray();
            if (rutas.Length == 0 || !HayCarpeta())
                return;
            try
            {
                Instalador.Resultado r = Instalador.Agregar(rutas, userSights);
                Avisar(r.Resumen(), r.Nuevas.Count > 0 ? Tema.Bien : Tema.Tenue);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Avisar(e.Message, Tema.Mal);
            }
            Recargar(true);
        }

        void AgregarVoces(string[] rutas)
        {
            if (instalando || !HayJuego() || !JuegoCerrado("las voces"))
                return;
            instalando = true;
            UseWaitCursor = true;
            Avisar("Instalando voces…", Tema.Tenue);
            string destino = juego;
            Task.Run(() => Sonido.Instalar(rutas, destino, Papelera, RespaldoConfig)).ContinueWith(tarea =>
            {
                instalando = false;
                UseWaitCursor = false;
                Exception e = tarea.Exception?.GetBaseException();
                if (e == null)
                    Avisar(tarea.Result.Resumen(), Tema.Bien);
                else
                    Avisar(e is IOException || e is UnauthorizedAccessException ? e.Message : "No se pudo: " + e.Message, Tema.Mal);
                Recargar(true);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void QuitarVoces()
        {
            if (!HayJuego() || !JuegoCerrado("las voces"))
                return;
            if (MessageBox.Show(this, "¿Quitar las voces instaladas? Los archivos van a la papelera y vuelven las voces " +
                                "normales del juego.", "Waifu on Sight", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            try
            {
                int n = Sonido.Quitar(juego, Papelera);
                Avisar("Voces quitadas (" + n + " archivos en la papelera). Vuelven las normales.", Tema.Tenue);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is OperationCanceledException)
            {
                Avisar(e.Message, Tema.Mal);
            }
            Recargar(true);
        }

        /// <summary>A la papelera, siempre desde la ventana (el diálogo de errores de Windows lo pide).</summary>
        void Papelera(string ruta)
        {
            if (InvokeRequired)
                Invoke((Action)(() => Papelera(ruta)));
            else
                FileSystem.DeleteFile(ruta, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }

        void AcomodarSueltas()
        {
            int hechas = 0;
            foreach (Tarjeta t in lista.Controls.OfType<Tarjeta>().Where(t => !t.EnSuLugar).ToList())
                if (Acomodar(t.Ruta, false))
                    hechas++;
            Avisar(hechas == 1 ? "1 mira acomodada en all_tanks." : hechas + " miras acomodadas en all_tanks.", Tema.Bien);
            Recargar(true);
        }

        public bool Acomodar(string ruta, bool recargar = true)
        {
            try
            {
                Instalador.Acomodar(ruta, userSights);
                if (recargar)
                {
                    Avisar("«" + Path.GetFileNameWithoutExtension(ruta) + "» acomodada en all_tanks.", Tema.Bien);
                    Recargar(true);
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Avisar(e.Message, Tema.Mal);
                return false;
            }
        }

        public bool Quitar(string ruta)
        {
            string nombre = Path.GetFileNameWithoutExtension(ruta);
            if (MessageBox.Show(this, "¿Quitar la mira «" + nombre + "»? Se va a la papelera.", "Waifu on Sight",
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return false;
            try
            {
                FileSystem.DeleteFile(ruta, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                Avisar("«" + nombre + "» quitada (está en la papelera).", Tema.Tenue);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is OperationCanceledException)
            {
                Avisar(e.Message, Tema.Mal);
            }
            Recargar(true);
            return true;
        }

        void Avisar(string texto, Color color)
        {
            mensaje.Text = texto;
            mensaje.ForeColor = color;
            borrarMensaje.Stop();
            borrarMensaje.Start();
        }

        // ---------- miras por tipo de tanque ----------
        void CargarTanques()
        {
            tanques = null;
            if (!Carpetas.EsJuego(juego))
                return;
            string j = juego;
            tanques = Task.Run(() => Tanques.DelJuego(j, CacheTanques));
            tanques.ContinueWith(_ => Recargar(true), TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>
        /// Los tanques de la cuenta por tipo, con su mira; null si todavía no se puede saber (y en
        /// <paramref name="porque"/>, por qué).
        /// </summary>
        public List<MirasPorTipo.Tipo> EstadoPorTipo(out string porque)
        {
            porque = null;
            if (tanques == null)
                porque = "No encontré dónde está instalado War Thunder: al elegir un tipo te pido su carpeta.";
            else if (GlobalBlk == null || !File.Exists(GlobalBlk))
                porque = "No encontré la configuración de tu cuenta (global.blk): abre el juego una vez.";
            if (porque != null)
                return null;
            try
            {
                UseWaitCursor = !tanques.IsCompleted;
                return MirasPorTipo.Leer(GlobalBlk, tanques.Result);
            }
            catch (Exception e)
            {
                porque = "No pude leer los tanques del juego: " + e.GetBaseException().Message;
                return null;
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        /// <summary>
        /// Pone la mira a todos los tanques de la cuenta de ese tipo (<paramref name="tipo"/> null: de todos los
        /// tipos). Devuelve qué pasó, para mostrarlo; <paramref name="bien"/> dice si se pudo.
        /// </summary>
        public string PonerPorTipo(string mira, string tipo, out bool bien)
        {
            bien = false;
            if (!HayCarpeta() || !HayJuego())
                return "Sin la carpeta del juego no sé qué tipo es cada tanque.";
            if (!JuegoCerrado("las miras de tus tanques"))
                return "Cierra War Thunder primero: al cerrarse guarda su configuración y borraría el cambio.";
            List<MirasPorTipo.Tipo> estado = EstadoPorTipo(out string porque);
            if (estado == null)
                return porque;
            string texto;
            try
            {
                List<MirasPorTipo.Tipo> elegidos = estado.Where(e => tipo == null || e.Clave == tipo).ToList();
                List<string> ids = elegidos.SelectMany(e => e.Vehiculos.Keys).ToList();
                string cuales = tipo == null ? "tanques" : Tanques.Nombre(tipo).ToLowerInvariant();
                if (ids.Count == 0)
                    return "Todavía no tienes " + cuales + " (el juego los anota cuando los usas).";
                int cambios = MirasPorTipo.Poner(GlobalBlk, mira, ids, tanques.Result, Respaldos);
                texto = cambios == 0 ? "Tus " + cuales + " ya tenían «" + mira + "»."
                    : "«" + mira + "» puesta en " + ids.Count + (tipo == null ? " tanques (todos)." : " " + cuales + ".");
                bien = true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException
                                      || e is InvalidOperationException || e is ArgumentException)
            {
                texto = e.Message;
            }
            Avisar(texto, bien ? Tema.Bien : Tema.Mal);
            Recargar(true);
            return texto;
        }

        // ---------- la lista ----------
        /// <summary>Las miras de la cuenta: las de las subcarpetas de UserSights y las que quedaron donde el juego no las lee.</summary>
        List<string> Miras()
        {
            if (userSights == null || !Directory.Exists(userSights))
                return new List<string>();
            var salida = new List<string>();
            try
            {
                foreach (string ruta in Directory.EnumerateFiles(userSights, "*.blk", System.IO.SearchOption.AllDirectories))
                {
                    string carpeta = Path.GetFileName(Path.GetDirectoryName(ruta));
                    if (string.Equals(carpeta, Instalador.Presets, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (Mira.EsMira(Inicio(ruta)))
                        salida.Add(ruta);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Avisar(e.Message, Tema.Mal);
            }
            return salida.OrderBy(r => Path.GetFileNameWithoutExtension(r), StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static string Inicio(string ruta)
        {
            try
            {
                using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var b = new byte[1 << 16];
                    int n = f.Read(b, 0, b.Length);
                    return Encoding.UTF8.GetString(b, 0, n);
                }
            }
            catch (IOException)
            {
                return "";
            }
        }

        static string Clave(string ruta)
        {
            var info = new FileInfo(ruta);
            return ruta + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
        }

        void Recargar(bool siempre)
        {
            List<string> miras = Miras();
            List<string> claves = miras.Select(Clave).ToList();
            string global = GlobalBlk != null && File.Exists(GlobalBlk) ? Clave(GlobalBlk) : "";
            string nueva = (userSights ?? "") + "\n" + string.Join("\n", claves) + "\n" + string.Join("|", Sonido.Instalados(juego))
                           + "\n" + global + "|" + (tanques?.Status.ToString() ?? "");
            if (!siempre && nueva == firma)
                return;
            firma = nueva;
            porTipo = tanques != null && tanques.Status == TaskStatus.RanToCompletion ? EstadoPorTipo(out _) : null;

            foreach (string vieja in dibujos.Keys.Except(claves).ToList())
            {
                dibujos[vieja].Imagen?.Dispose();
                dibujos.Remove(vieja);
            }
            lista.SuspendLayout();
            var antes = lista.Controls.Cast<Control>().ToList();
            lista.Controls.Clear();
            foreach (Control c in antes)
                c.Dispose();
            for (int i = 0; i < miras.Count; i++)
            {
                var t = new Tarjeta(miras[i], Instalador.EnSuLugar(miras[i], userSights), escala);
                if (porTipo != null && t.EnSuLugar)
                    t.Puesta = MirasPorTipo.Uso(t.Nombre, porTipo);
                t.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) VerDetalle((Tarjeta)s); };
                t.ContextMenuStrip = MenuDe(t);
                lista.Controls.Add(t);
                Dibujado d;
                if (dibujos.TryGetValue(claves[i], out d))
                    t.Poner(d.Imagen, d.Posicion, d.Error);
                else
                    Dibujar(t, claves[i]);
            }
            lista.ResumeLayout();

            int sueltas = lista.Controls.OfType<Tarjeta>().Count(t => !t.EnSuLugar);
            acomodarTodas.Visible = sueltas > 0;
            acomodarTodas.Text = sueltas == 1 ? "Acomodar 1 suelta" : "Acomodar " + sueltas + " sueltas";
            List<string> bancos = Sonido.Instalados(juego);
            quitarVoces.Visible = bancos.Count > 0;
            string voces = bancos.Count > 0 ? " · voces puestas (" + string.Join(", ", Sonido.TiposDe(bancos)) + ")" : "";
            subtitulo.Text = (miras.Count == 1 ? "1 mira" : miras.Count + " miras") + voces +
                             " · arrastra aquí los .zip de miras o de voces";
            carpetaTexto.Text = userSights ?? "No encontré la carpeta de War Thunder";
            vacio.Text = userSights == null
                ? "No encontré la carpeta de War Thunder.\nAbre el juego una vez, o elígela con «Cambiar carpeta»."
                : "Todavía no tienes miras.\nArrastra aquí los .zip o .blk que bajaste (o un .zip de voces).";
            vacio.Visible = miras.Count == 0;
            lista.Visible = miras.Count > 0;
        }

        void Dibujar(Tarjeta t, string clave)
        {
            int ancho = E(Tarjeta.AnchoImagen) * 2;   // al doble: se ve nítido al reducirla
            string ruta = t.Ruta;
            Task.Run(() =>
            {
                try
                {
                    Mira m = Mira.Leer(File.ReadAllText(ruta));
                    return new Dibujado { Imagen = Dibujo.Dibujar(m, ancho), Posicion = m.Posicion() };
                }
                catch (Exception)
                {
                    return new Dibujado { Error = "No se pudo dibujar" };
                }
            }).ContinueWith(tarea =>
            {
                Dibujado d = tarea.Result;
                if (dibujos.ContainsKey(clave))
                    d.Imagen?.Dispose();
                else
                    dibujos[clave] = d;
                if (!t.IsDisposed)
                    t.Poner(dibujos[clave].Imagen, dibujos[clave].Posicion, dibujos[clave].Error);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        ContextMenuStrip MenuDe(Tarjeta t)
        {
            var menu = new ContextMenuStrip { ShowImageMargin = false };
            menu.Items.Add("Ver en grande", null, (s, e) => VerDetalle(t));
            menu.Items.Add("Mostrar en la carpeta", null, (s, e) => MostrarEnCarpeta(t.Ruta));
            if (!t.EnSuLugar)
                menu.Items.Add("Acomodar en all_tanks", null, (s, e) => Acomodar(t.Ruta));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quitar…", null, (s, e) => Quitar(t.Ruta));
            return menu;
        }

        void VerDetalle(Tarjeta t)
        {
            using (var d = new Detalle(this, t, escala))
                d.ShowDialog(this);
        }
    }
}
