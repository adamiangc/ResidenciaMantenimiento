using Dapper;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Globalization;          // 🆕 P9
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;

namespace ResidenciaMantenimiento.Services
{
    public class SyncServerService
    {
        private static readonly object _syncLock = new object();
        private HttpListener? _listener;
        private bool _isRunning = false;
        private CancellationTokenSource? _ctsEscucha;
        public bool IsRunning => _isRunning;
        private readonly int _port = 9888;

        public SyncServerService(DatabaseService dbService) { }

        public List<string> ConflictosPendientes { get; private set; } = new();

        /// <summary>
        /// Se dispara cuando el móvil ha enviado datos y se han procesado (POST /api/datos).
        /// Se lanza en un hilo de fondo: los suscriptores deben marshalar a UI.
        /// </summary>
        public event Action? DatosActualizados;

      

        public static string GetLocalIP()
        {
            try
            {
                // ═══════════════════════════════════════════════════════════
                // 1. Buscar la interfaz que tiene el gateway por defecto
                //    (la que Windows usa para salir a la red del centro)
                // ═══════════════════════════════════════════════════════════
                var interfacesActivas = NetworkInterface
                    .GetAllNetworkInterfaces()
                    .Where(ni =>
                        ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
                        !EsInterfazVirtual(ni))
                    .ToList();

                // 1.a. Preferir la que tiene gateway por defecto (salida a red)
                foreach (var ni in interfacesActivas)
                {
                    var props = ni.GetIPProperties();
                    bool tieneGateway = props.GatewayAddresses
                        .Any(g => g.Address != null &&
                                  g.Address.AddressFamily == AddressFamily.InterNetwork &&
                                  !g.Address.Equals(IPAddress.Any));

                    if (!tieneGateway) continue;

                    var ipv4 = props.UnicastAddresses
                        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                        .Select(a => a.Address)
                        .FirstOrDefault(a => !IPAddress.IsLoopback(a));

                    if (ipv4 != null)
                        return ipv4.ToString();
                }

                // 1.b. Si ninguna tiene gateway, devolver la primera IPv4 no loopback
                foreach (var ni in interfacesActivas)
                {
                    var ipv4 = ni.GetIPProperties().UnicastAddresses
                        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                        .Select(a => a.Address)
                        .FirstOrDefault(a => !IPAddress.IsLoopback(a));

                    if (ipv4 != null)
                        return ipv4.ToString();
                }

                // ═══════════════════════════════════════════════════════════
                // 2. Fallback: DNS (menos fiable si hay adaptadores virtuales)
                // ═══════════════════════════════════════════════════════════
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
            }
            catch { }

            return "127.0.0.1";
        }

        /// <summary>
        /// Detecta interfaces virtuales que no interesan para la sync:
        /// Hyper-V, VMware, VirtualBox, WSL, Docker, VPN, Bluetooth, etc.
        /// </summary>
        private static bool EsInterfazVirtual(NetworkInterface ni)
        {
            string nombre = (ni.Name ?? "").ToLowerInvariant();
            string desc = (ni.Description ?? "").ToLowerInvariant();

            string[] palabrasVirtuales = new[]
            {
        "virtual", "vmware", "virtualbox", "vbox", "hyper-v", "vethernet",
        "wsl", "docker", "vpn", "tun", "tap", "loopback", "pseudo",
        "bluetooth", "hamachi", "radmin", "zerotier", "tailscale",
        "wireguard", "openvpn", "cisco anyconnect", "fortinet", "globalprotect"
    };

            return palabrasVirtuales.Any(p => nombre.Contains(p) || desc.Contains(p));
        }


        private void AbrirFirewall()
        {
            try
            {
                var del = new System.Diagnostics.ProcessStartInfo("netsh",
                    $"advfirewall firewall delete rule name=\"ResidenciaGMAO_{_port}\"")
                {
                    Verb = "runas",
                    CreateNoWindow = true,
                    UseShellExecute = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                };
                try { System.Diagnostics.Process.Start(del)?.WaitForExit(2000); } catch { }

                var add = new System.Diagnostics.ProcessStartInfo("netsh",
                    $"advfirewall firewall add rule name=\"ResidenciaGMAO_{_port}\" dir=in action=allow protocol=TCP localport={_port} profile=private,domain")
                {
                    Verb = "runas",
                    CreateNoWindow = true,
                    UseShellExecute = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                };
                System.Diagnostics.Process.Start(add)?.WaitForExit(3000);
            }
            catch { }
        }

        public void Start()
        {
            if (_isRunning)
            {
                Stop();
                System.Threading.Thread.Sleep(300);
            }
            _isRunning = false;
            Task.Run(() => AbrirFirewall());
            Task.Run(() => IniciarServidor());
        }

        private void IniciarServidor()
        {
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://localhost:{_port}/");
                _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
                _listener.Prefixes.Add($"http://localhost:8080/");
                _listener.Prefixes.Add($"http://+:{_port}/");

                try
                {
                    string ipLocal = GetLocalIP();
                    if (ipLocal != "127.0.0.1")
                        _listener.Prefixes.Add($"http://{ipLocal}:{_port}/");
                }
                catch { }

                _listener.Start();
                _isRunning = true;
                _ = Task.Run(async () =>
                {
                    try { await EscucharPeticiones(); }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine("[SyncServer] Fin escucha: " + ex.Message);
                    }
                });
            }
            catch { _isRunning = false; }
        }


        public void Stop()
        {
            _isRunning = false;

            try { _ctsEscucha?.Cancel(); } catch { }
            try { _ctsEscucha?.Dispose(); } catch { }
            _ctsEscucha = null;

            try
            {
                if (_listener != null && _listener.IsListening)
                    _listener.Stop();
                _listener?.Close();
            }
            catch { }
            finally { _listener = null; }
        }



        private async Task EscucharPeticiones()
        {
            _ctsEscucha = new CancellationTokenSource();
            var token = _ctsEscucha.Token;

            while (_isRunning)
            {
                var listenerLocal = _listener;
                if (listenerLocal == null || !listenerLocal.IsListening)
                    break;

                try
                {
                    var getContextTask = listenerLocal.GetContextAsync();
                    var delayTask = Task.Delay(Timeout.Infinite, token);

                    var completada = await Task.WhenAny(getContextTask, delayTask);

                    if (completada == delayTask)
                        break;

                    var context = await getContextTask;
                    _ = Task.Run(() => ProcesarPeticion(context));
                }
                catch (ObjectDisposedException) { break; }
                catch (HttpListenerException) { break; }
                catch (OperationCanceledException) { break; }
                catch
                {
                    await Task.Delay(1000);
                }
            }
        }

        private async Task ProcesarPeticion(HttpListenerContext context)
        {
            try { await HandleIncomingRequest(context); }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"Error en sincronización: {ex.Message}");
                try { context.Response.Close(); } catch { }
            }
        }

        private async Task HandleIncomingRequest(HttpListenerContext context)
        {
            var response = context.Response;
            try
            {
                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                if (context.Request.HttpMethod == "OPTIONS")
                {
                    response.StatusCode = 204; response.Close(); return;
                }

                var path = context.Request.Url?.LocalPath ?? "/";

                if (path == "/api/ping" || path == "/ping")
                {
                    string json = $"{{\"ok\":true,\"ip\":\"{GetLocalIP()}\",\"puerto\":{_port}}}";
                    byte[] buffer = Encoding.UTF8.GetBytes(json);
                    response.ContentType = "application/json; charset=utf-8";
                    response.ContentLength64 = buffer.Length;
                    await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                    response.OutputStream.Close(); response.Close();
                    return;
                }

                if (path == "/api/datos" || path == "/datos")
                {
                    bool huboSincronizacion = false;   // 🆕

                    if (context.Request.HttpMethod == "POST")
                    {
                        const long MAX_PAYLOAD_BYTES = 5 * 1024 * 1024;
                        if (context.Request.ContentLength64 > MAX_PAYLOAD_BYTES)
                        {
                            RotatingFileLogger.Instance.Warn(
                                $"[SYNC] Payload rechazado: {context.Request.ContentLength64} bytes " +
                                $"(> {MAX_PAYLOAD_BYTES / (1024 * 1024)} MB)");
                            await ResponderJsonAsync(response, 413, new
                            {
                                ok = false,
                                error = "Payload too large",
                                maxBytes = MAX_PAYLOAD_BYTES
                            });
                            return;
                        }
                        try
                        {
                            using var reader = new StreamReader(context.Request.InputStream);
                            string json = await reader.ReadToEndAsync();
                            if (!string.IsNullOrEmpty(json))
                            {
                                using var doc = JsonDocument.Parse(json);
                                try
                                {
                                    Sincronizar(doc.RootElement);
                                    huboSincronizacion = true;   // 🆕 solo si Sincronizar terminó bien
                                }
                                catch (Exception ex)
                                {
                                    RotatingFileLogger.Instance.Error($"Error en Sincronizar: {ex.Message}");
                                    RotatingFileLogger.Instance.Error($"StackTrace: {ex.StackTrace}");
                                    await ResponderJsonAsync(response, 500, new
                                    {
                                        ok = false,
                                        error = "Error al procesar los datos del móvil",
                                        detalle = ex.Message
                                    });
                                    return;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"Error al leer POST /api/datos: {ex.Message}");
                            await ResponderJsonAsync(response, 500, new
                            {
                                ok = false,
                                error = "Error al leer el cuerpo de la petición",
                                detalle = ex.Message
                            });
                            return;
                        }
                    }

                    await EnviarDatos(response);

                    // 🆕 Avisar a la UI del PC tras la respuesta al móvil
                    if (huboSincronizacion)
                    {
                        try { DatosActualizados?.Invoke(); }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Warn($"[SYNC] Error notificando UI: {ex.Message}");
                        }
                    }
                    return;
                }

                // ============================================================
                // ENDPOINT /api/logs-info
                // ============================================================
                if (path == "/api/logs-info" && context.Request.HttpMethod == "GET")
                {
                    var sb = new StringBuilder();

                    var logDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                        "Residencia", "Logs");
                    var logPath = Path.Combine(logDir, "residencia.log");

                    sb.AppendLine("=== Rutas de sistema ===");
                    sb.AppendLine($"CommonApplicationData: {Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)}");
                    sb.AppendLine($"BaseDirectory:         {AppDomain.CurrentDomain.BaseDirectory}");
                    sb.AppendLine();
                    sb.AppendLine("=== Carpeta del log ===");
                    sb.AppendLine($"Directorio: {logDir}");
                    sb.AppendLine($"Existe:     {(Directory.Exists(logDir) ? "SÍ ✅" : "NO ❌")}");
                    sb.AppendLine();

                    if (Directory.Exists(logDir))
                    {
                        sb.AppendLine("=== Archivos dentro de la carpeta ===");
                        foreach (var f in Directory.GetFiles(logDir))
                        {
                            var fi = new FileInfo(f);
                            sb.AppendLine($"  📄 {Path.GetFileName(f)}  ({fi.Length} bytes, modificado {fi.LastWriteTime:dd/MM/yyyy HH:mm:ss})");
                        }
                    }

                    byte[] buf = Encoding.UTF8.GetBytes(sb.ToString());
                    response.ContentType = "text/plain; charset=utf-8";
                    response.ContentLength64 = buf.Length;
                    await response.OutputStream.WriteAsync(buf, 0, buf.Length);
                    response.Close();
                    return;
                }

                // ============================================================
                // ENDPOINT /api/log
                // ============================================================
                if (path == "/api/log" && context.Request.HttpMethod == "GET")
                {
                    try
                    {
                        var logDir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                            "Residencia", "Logs");
                        var logPath = Path.Combine(logDir, "residencia.log");

                        var sb = new StringBuilder();

                        sb.AppendLine($"📁 Directorio: {logDir}");
                        sb.AppendLine($"📄 Archivo:    {logPath}");
                        sb.AppendLine($"📊 Existe:     {(File.Exists(logPath) ? "SÍ ✅" : "NO ❌")}");

                        if (File.Exists(logPath))
                        {
                            var fi = new FileInfo(logPath);
                            sb.AppendLine($"📏 Tamaño:     {fi.Length} bytes");
                            sb.AppendLine($"🕐 Modificado: {fi.LastWriteTime:dd/MM/yyyy HH:mm:ss}");
                        }
                        sb.AppendLine(new string('─', 80));
                        sb.AppendLine();

                        if (File.Exists(logPath))
                        {
                            using var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                            using var sr = new StreamReader(fs);
                            var lineas = new List<string>();
                            string? linea;
                            while ((linea = sr.ReadLine()) != null) lineas.Add(linea);
                            sb.AppendLine(string.Join("\n", lineas.TakeLast(80)));
                        }
                        else
                        {
                            sb.AppendLine("(todavía no existe residencia.log)");
                            sb.AppendLine();
                            sb.AppendLine("Archivos cercanos en la carpeta:");
                            if (Directory.Exists(logDir))
                            {
                                foreach (var f in Directory.GetFiles(logDir))
                                {
                                    var fi = new FileInfo(f);
                                    sb.AppendLine($"  📄 {Path.GetFileName(f)}  ({fi.Length} bytes, {fi.LastWriteTime:dd/MM HH:mm})");
                                }
                            }
                            else
                            {
                                sb.AppendLine($"  ❌ La carpeta {logDir} no existe");
                                sb.AppendLine();
                                sb.AppendLine("👉 Ejecuta la app WPF una vez como Administrador");
                                sb.AppendLine("   para que RotatingFileLogger pueda crear la carpeta.");
                            }
                        }

                        byte[] buf = Encoding.UTF8.GetBytes(sb.ToString());
                        response.ContentType = "text/plain; charset=utf-8";
                        response.ContentLength64 = buf.Length;
                        await response.OutputStream.WriteAsync(buf, 0, buf.Length);
                        response.Close();
                        return;
                    }
                    catch (Exception ex)
                    {
                        var msg = $"❌ Error leyendo log: {ex.Message}\n\nStackTrace:\n{ex.StackTrace}";
                        byte[] buf = Encoding.UTF8.GetBytes(msg);
                        response.ContentType = "text/plain; charset=utf-8";
                        response.ContentLength64 = buf.Length;
                        await response.OutputStream.WriteAsync(buf, 0, buf.Length);
                        response.Close();
                        return;
                    }
                }
                // ============================================================
                // ENDPOINT /ppcl/upload
                // ============================================================
                if (path == "/ppcl/upload" && context.Request.HttpMethod == "POST")
                {
                    await HandlePpclUpload(context);
                    return;
                }

                // ============================================================
                // ENDPOINT /ppcl/list
                // ============================================================
                if (path == "/ppcl/list" && context.Request.HttpMethod == "GET")
                {
                    await HandlePpclList(context);
                    return;
                }

                // ============================================================
                // ENDPOINT /ppcl/download
                // ============================================================
                if (path == "/ppcl/download" && context.Request.HttpMethod == "GET")
                {
                    await HandlePpclDownload(context);
                    return;
                }

                response.StatusCode = 404; response.Close();
            }
            catch { try { response.Close(); } catch { } }
        }

        private async Task EnviarDatos(HttpListenerResponse response)
        {
            try
            {
                var db = new DatabaseService();

                // 🆕 P5: una sola conexión para todas las consultas de lectura.
                using var conn = db.GetConnection();

                // ── Bautizar registros sin UUID antes de enviarlos ──────────────
                var mantenimientosSinUuid = conn
                    .Query<Mantenimiento>("SELECT * FROM Mantenimientos WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var m in mantenimientosSinUuid)
                    db.AsignarUuidSiVacio("Mantenimientos", m.Id, Guid.NewGuid().ToString());

                var repuestosSinUuid = conn
                    .Query<Repuesto>("SELECT * FROM Repuestos WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var r in repuestosSinUuid)
                    db.AsignarUuidSiVacio("Repuestos", r.Id, Guid.NewGuid().ToString());

                var recordatoriosSinUuid = conn
                    .Query<Recordatorio>("SELECT * FROM Recordatorios WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var r in recordatoriosSinUuid)
                    db.AsignarUuidSiVacio("Recordatorios", r.Id, Guid.NewGuid().ToString());

                var contactosSinUuid = conn
                    .Query<Contactos>("SELECT * FROM Contactos WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var c in contactosSinUuid)
                    db.AsignarUuidSiVacio("Contactos", c.Id, Guid.NewGuid().ToString());

                var productosSinUuid = conn
                    .Query<Producto>("SELECT * FROM Productos WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var p in productosSinUuid)
                    db.AsignarUuidSiVacio("Productos", p.Id, Guid.NewGuid().ToString());

                var notasSinUuid = conn
                    .Query<Notas>("SELECT * FROM Notas WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var n in notasSinUuid)
                    db.AsignarUuidSiVacio("Notas", n.Id, Guid.NewGuid().ToString());

                var puntosSinUuid = conn
                    .Query<PuntoMuestreo>("SELECT * FROM PuntosMuestreo WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var p in puntosSinUuid)
                    db.AsignarUuidSiVacio("PuntosMuestreo", p.Id, Guid.NewGuid().ToString());

                var ubicacionesSinUuid = conn
                    .Query<Ubicacion>("SELECT * FROM Ubicaciones WHERE Uuid IS NULL OR Uuid = ''")
                    .ToList();
                foreach (var u in ubicacionesSinUuid)
                    db.AsignarUuidSiVacio("Ubicaciones", u.Id, Guid.NewGuid().ToString());
                var controlSeguridadSinUuid = conn
    .Query<ControlSeguridadItem>("SELECT * FROM ControlSeguridad WHERE Uuid IS NULL OR Uuid = ''")
    .ToList();
                foreach (var c in controlSeguridadSinUuid)
                    db.AsignarUuidSiVacio("ControlSeguridad", c.Id, Guid.NewGuid().ToString());

                // ── DIAGNÓSTICO ────────────────────────────────────────────────
                var todosProductos = conn.Query<Producto>("SELECT * FROM Productos").ToList();
                RotatingFileLogger.Instance.Info(
                    $"[SYNC] Productos totales en PC: {todosProductos.Count} " +
                    $"(activos: {todosProductos.Count(p => !p.IsDeleted)}, " +
                    $"borrados: {todosProductos.Count(p => p.IsDeleted)})");

                if (todosProductos.Any(p => p.IsDeleted))
                {
                    var codigosBorrados = todosProductos.Where(p => p.IsDeleted).Select(p => p.Codigo).Take(10);
                    RotatingFileLogger.Instance.Info($"[SYNC] Códigos borrados: {string.Join(", ", codigosBorrados)}");
                }

                var todasUbicaciones = conn.Query<Ubicacion>("SELECT * FROM Ubicaciones").ToList();
                RotatingFileLogger.Instance.Info(
                    $"[SYNC] Ubicaciones totales en PC: {todasUbicaciones.Count} " +
                    $"(activos: {todasUbicaciones.Count(u => !u.IsDeleted)}, " +
                    $"borrados: {todasUbicaciones.Count(u => u.IsDeleted)})");

                var data = new
                {
                    Ubicaciones = conn.Query<Ubicacion>("SELECT * FROM Ubicaciones")
                        .Select(u => new
                        {
                            u.Id,
                            Uuid = u.Uuid ?? "",
                            u.Nombre,
                            u.Planta,
                            u.Tipo,
                            u.IsDeleted,
                            FechaModificacion = u.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00"
                        }).ToList(),

                    TiposUbicacion = (db.GetTiposUbicacion() ?? new()).ToList(),

                    Mantenimientos = conn.Query<Mantenimiento>("SELECT * FROM Mantenimientos")
                        .Select(m =>
                        {
                            var ubic = m.UbicacionId > 0
                                ? conn.QueryFirstOrDefault<Ubicacion>(
                                    "SELECT * FROM Ubicaciones WHERE Id = @Id", new { Id = m.UbicacionId })
                                : null;
                            var rec = m.RecordatorioId > 0
                                ? conn.QueryFirstOrDefault<Recordatorio>(
                                    "SELECT * FROM Recordatorios WHERE Id = @Id", new { Id = m.RecordatorioId })
                                : null;

                            return new
                            {
                                m.Id,
                                Uuid = m.Uuid ?? "",
                                m.Descripcion,
                                UbicacionUuid = ubic?.Uuid ?? "",
                                RecordatorioUuid = rec?.Uuid ?? "",
                                Fecha = (m.Fecha ?? DateTime.MinValue).ToString("O"),
                                FechaProgramada = (m.FechaProgramada ?? DateTime.MinValue).ToString("O"),
                                m.Estado,
                                m.Urgente,
                                m.NombreUbicacion,
                                m.Tipo,
                                m.Tecnico,
                                m.Categoria,
                                m.IsDeleted,
                                FechaModificacion = m.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00",
                                PausadoHasta = m.PausadoHasta ?? null
                            };
                        }).ToList(),

                    Repuestos = conn.Query<Repuesto>("SELECT * FROM Repuestos")
                        .Select(r => new
                        {
                            r.Id,
                            Uuid = r.Uuid ?? "",
                            r.Codigo,
                            r.Nombre,
                            r.Stock,
                            r.Minimo,
                            r.IsDeleted,
                            FechaModificacion = r.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00"
                        }).ToList(),

                    Recordatorios = conn.Query<Recordatorio>("SELECT * FROM Recordatorios")
                        .Select(rc =>
                        {
                            var ubic = rc.UbicacionId > 0
                                ? conn.QueryFirstOrDefault<Ubicacion>(
                                    "SELECT * FROM Ubicaciones WHERE Id = @Id", new { Id = rc.UbicacionId })
                                : null;

                            return new
                            {
                                rc.Id,
                                Uuid = rc.Uuid ?? "",
                                rc.Tipo,
                                rc.Descripcion,
                                FechaProxima = rc.Fecha.ToString("O") ?? "1970-01-01T00:00:00",
                                rc.Activo,
                                rc.Periodicidad,
                                UbicacionUuid = ubic?.Uuid ?? "",
                                rc.NombreUbicacion,
                                rc.PausadoHasta,
                                rc.IsDeleted,
                                FechaModificacion = rc.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00"
                            };
                        }).ToList(),

                    Contactos = conn.Query<Contactos>("SELECT * FROM Contactos")
                        .Select(c => new
                        {
                            c.Id,
                            Uuid = c.Uuid ?? "",
                            c.Nombre,
                            c.Empresa,
                            c.Telefono,
                            c.Email,
                            c.Notas,
                            c.IsDeleted,
                            FechaModificacion = c.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00"
                        }).ToList(),

                    Notas = conn.Query<Notas>(
                        @"SELECT n.*, IFNULL(u.Nombre, '') AS NombreUbicacion
                          FROM Notas n
                          LEFT JOIN Ubicaciones u ON u.Id = n.UbicacionId")
                        .Select(n =>
                        {
                            var ubic = n.UbicacionId > 0
                                ? conn.QueryFirstOrDefault<Ubicacion>(
                                    "SELECT * FROM Ubicaciones WHERE Id = @Id", new { Id = n.UbicacionId })
                                : null;

                            return new
                            {
                                n.Id,
                                Uuid = n.Uuid ?? "",
                                n.Titulo,
                                n.Descripcion,
                                n.Fecha,
                                n.Hora,
                                n.Prioridad,
                                UbicacionUuid = ubic?.Uuid ?? "",
                                n.NombreUbicacion,
                                Completada = n.Completada ? 1 : 0,
                                PausadoHasta = n.PausadoHasta ?? null,
                                n.IsDeleted,
                                n.FechaCreacion,
                                FechaModificacion = n.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00"
                            };
                        }).ToList(),

                    Productos = conn.Query<Producto>("SELECT * FROM Productos")
                        .Select(p => new
                        {
                            p.Id,
                            Uuid = p.Uuid ?? "",
                            p.Codigo,
                            p.Descripcion,
                            p.IsDeleted,
                            FechaModificacion = p.FechaModificacion.ToString("O") ?? "1970-01-01T00:00:00"
                        }).ToList(),

                    Usuarios = conn.Query<Usuario>(
                        "SELECT * FROM Usuarios WHERE IsDeleted = 0")
                        .Select(u => new
                        {
                            u.Uuid,
                            u.Username,
                            u.Password,
                            u.Rol,
                            u.Activo,
                            u.IsDeleted,
                            FechaModificacion = u.FechaModificacion.ToString("O")
                        }).ToList(),

                    PuntosMuestreo = (db.GetPuntosMuestreo() ?? new()).Select(p => new
                    {
                        p.Id,
                        p.Nombre,
                        Uuid = p.Uuid ?? "",
                        p.IsDeleted,
                        FechaModificacion = p.FechaModificacion.ToString("O")
                    }).ToList(),

                    Conflictos = ConflictosPendientes.ToList(),
                    ControlSeguridad = conn.Query<ControlSeguridadItem>("SELECT * FROM ControlSeguridad")
    .Select(c => new
    {
        c.Id,
        Uuid = c.Uuid ?? "",
        c.Habitacion,
        c.HabTimbre,
        c.HabBusca,
        c.HabPila,
        c.AseoTimbre,
        c.AseoBusca,
        c.AseoPila,
        c.FechaRevision,
        c.Usuario,
        IsDeleted = c.IsDeleted ? 1 : 0,
        FechaModificacion = c.FechaModificacion == default
            ? "1970-01-01T00:00:00"
            : c.FechaModificacion.ToString("O")
    }).ToList(),
                };


                RotatingFileLogger.Instance.Info(
                    $"Enviando al móvil: Mantenimientos {data.Mantenimientos.Count}, " +
                    $"Repuestos {data.Repuestos.Count}, Productos {data.Productos.Count}, " +
                    $"Notas {data.Notas.Count}, etc.");

                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = null,
                    WriteIndented = false
                };
                string json = JsonSerializer.Serialize(data, jsonOptions);
                byte[] buffer = Encoding.UTF8.GetBytes(json);

                // 🆕 P11: si el cliente ya desconectó, no intentamos escribir (lanza excepción)
                if (!response.OutputStream.CanWrite)
                {
                    RotatingFileLogger.Instance.Error("[SYNC] Cliente desconectado antes de escribir la respuesta");
                    try { response.Abort(); } catch { }
                    return;
                }

                response.ContentType = "application/json; charset=utf-8";
                response.ContentLength64 = buffer.Length;

                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                response.OutputStream.Close();

                response.Close();
                ConflictosPendientes.Clear();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"Error en EnviarDatos: {ex.Message}");
                RotatingFileLogger.Instance.Error($"StackTrace: {ex.StackTrace}");
                try
                {
                    if (response.OutputStream.CanWrite)
                        response.Close();
                    else
                        response.Abort();
                }
                catch { }
            }
        }


        private void Sincronizar(JsonElement root)
        {
            // 🆕 P10: acumulamos la primera excepción crítica para relanzarla al final
            Exception primeraExcepcion = null;

            try
            {
                var db = new DatabaseService();

                // 🆕 Cachés para resolver Uuid → Id local
                var actualesUbiCache = db.GetUbicaciones() ?? new List<Ubicacion>();
                var actualesRecCache = db.GetRecordatorios() ?? new List<Recordatorio>();

                // 🆕 P7: un único TransactionScope global.
                // Si algo falla, NO se llama a Complete() → rollback automático.
                using (var transaction = new TransactionScope(
                    TransactionScopeOption.Required,
                    new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }))
                {
                    // ===== UBICACIONES =====
                    if (root.TryGetProperty("Ubicaciones", out var ubics))
                    {
                        try
                        {
                            var entrantes = ubics.EnumerateArray().ToList();
                            var actuales = db.GetUbicaciones() ?? new();

                            if (entrantes.Count > 0)
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado: '{uuid}' (no es GUID)");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string nombre = "";
                                        if (item.TryGetProperty("Nombre", out var n1)) nombre = n1.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("nombre", out var n2)) nombre = n2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(nombre)) continue;

                                        string planta = "";
                                        if (item.TryGetProperty("Planta", out var p1)) planta = p1.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("planta", out var p2)) planta = p2.GetString()?.Trim() ?? "";

                                        string tipo = "";
                                        if (item.TryGetProperty("Tipo", out var t1)) tipo = t1.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("tipo", out var t2)) tipo = t2.GetString()?.Trim() ?? "";

                                        // 🆕 P2: protección de tombstones
                                        var existenteU = actuales.FirstOrDefault(x => x.Uuid == uuid);
                                        if (existenteU != null
                                            && existenteU.IsDeleted
                                            && existenteU.FechaModificacion >= fechaModEntrante
                                            && !isDeleted)
                                        {
                                            RotatingFileLogger.Instance.Debug(
                                                $"[SYNC] Ubicación '{nombre}' protegida (tombstone del PC más reciente)");
                                            continue;
                                        }

                                        // 🆕 P1: merge por nombre si existe legacy sin Uuid
                                        var legacy = actuales.FirstOrDefault(u =>
                                            string.IsNullOrWhiteSpace(u.Uuid) &&
                                            string.Equals(u.Nombre, nombre, StringComparison.OrdinalIgnoreCase));

                                        if (legacy != null)
                                        {
                                            legacy.Uuid = uuid;
                                            legacy.Planta = planta;
                                            legacy.Tipo = tipo;
                                            legacy.IsDeleted = isDeleted;
                                            legacy.FechaModificacion = fechaModEntrante;
                                            db.UpsertUbicacion(legacy);
                                            RotatingFileLogger.Instance.Info(
                                                $"[SYNC] Ubicación legacy '{nombre}' adoptó Uuid {uuid} (Id {legacy.Id})");
                                        }
                                        else
                                        {
                                            var nuevo = new Ubicacion
                                            {
                                                Uuid = uuid,
                                                Nombre = nombre,
                                                Planta = planta,
                                                Tipo = tipo,
                                                IsDeleted = isDeleted,
                                                FechaModificacion = fechaModEntrante
                                            };
                                            db.UpsertUbicacion(nuevo);
                                        }

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "Ubicacion");
                                            RotatingFileLogger.Instance.Info($"[SYNC] Ubicación '{nombre}' (Uuid {uuid}) ELIMINADA desde el móvil");
                                        }
                                    }
                                    catch (Exception exItem)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error ubicación individual: {exItem.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = exItem;
                                    }
                                }

                                RotatingFileLogger.Instance.Info($"[SYNC] Ubicaciones: {entrantes.Count} recibidas");
                            }
                            else
                            {
                                RotatingFileLogger.Instance.Debug("[SYNC] Ubicaciones: lista vacía, se omite.");
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error al procesar ubicaciones: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // Refrescar la caché de ubicaciones (puede haber nuevas)
                    actualesUbiCache = db.GetUbicaciones() ?? new List<Ubicacion>();

                    // ===== PUNTOS DE MUESTREO =====
                    if (root.TryGetProperty("PuntosMuestreo", out var puntosProp))
                    {
                        try
                        {
                            var entrantes = puntosProp.EnumerateArray().ToList();
                            // 🆕 DB-4: consulta directa para incluir tombstones
                            var actuales = db.GetConnection()
                                .Query<PuntoMuestreo>("SELECT * FROM PuntosMuestreo")
                                .ToList();

                            foreach (var item in entrantes)
                            {
                                try
                                {
                                    string uuid = "";
                                    if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                    if (string.IsNullOrWhiteSpace(uuid)) continue;
                                    // 🆕 D.2: validar que el Uuid sea un GUID válido
                                    if (!Guid.TryParse(uuid, out _))
                                    {
                                        RotatingFileLogger.Instance.Warn(
                                            $"[SYNC] Uuid inválido descartado en PuntoMuestreo: '{uuid}'");
                                        continue;
                                    }

                                    DateTime fechaModEntrante = DateTime.MinValue;
                                    if (item.TryGetProperty("FechaModificacion", out var fm1))
                                        DateTime.TryParse(fm1.GetString(), CultureInfo.InvariantCulture,
                                            DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                    else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                        DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                            DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                    if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                    bool isDeleted = false;
                                    JsonElement delEl;
                                    if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                    {
                                        if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                        else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                        else if (delEl.ValueKind == JsonValueKind.String)
                                        {
                                            var s = delEl.GetString()?.Trim().ToLower();
                                            isDeleted = (s == "1" || s == "true");
                                        }
                                    }

                                    string nombre = "";
                                    if (item.TryGetProperty("nombre", out var n1)) nombre = n1.GetString()?.Trim() ?? "";
                                    if (string.IsNullOrWhiteSpace(nombre) && item.TryGetProperty("Nombre", out var n2))
                                        nombre = n2.GetString()?.Trim() ?? "";
                                    if (string.IsNullOrWhiteSpace(nombre)) continue;

                                    // 🆕 P2: protección de tombstones
                                    var existenteP = actuales.FirstOrDefault(x => x.Uuid == uuid);
                                    if (existenteP != null
                                        && existenteP.IsDeleted
                                        && existenteP.FechaModificacion >= fechaModEntrante
                                        && !isDeleted)
                                    {
                                        RotatingFileLogger.Instance.Debug(
                                            $"[SYNC] PuntoMuestreo '{nombre}' protegido (tombstone del PC más reciente)");
                                        continue;
                                    }

                                    // 🆕 P1: merge por nombre si existe legacy sin Uuid
                                    var legacyP = actuales.FirstOrDefault(p =>
                                        string.IsNullOrWhiteSpace(p.Uuid) &&
                                        string.Equals(p.Nombre, nombre, StringComparison.OrdinalIgnoreCase));

                                    if (legacyP != null)
                                    {
                                        legacyP.Uuid = uuid;
                                        legacyP.IsDeleted = isDeleted;
                                        legacyP.FechaModificacion = fechaModEntrante;
                                        db.UpsertPuntoMuestreo(legacyP);
                                        RotatingFileLogger.Instance.Info(
                                            $"[SYNC] PuntoMuestreo legacy '{nombre}' adoptó Uuid {uuid} (Id {legacyP.Id})");
                                    }
                                    else
                                    {
                                        db.UpsertPuntoMuestreo(new PuntoMuestreo
                                        {
                                            Uuid = uuid,
                                            Nombre = nombre,
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante
                                        });
                                    }

                                    if (isDeleted)
                                    {
                                        db.RegistrarBorrado(uuid, "PuntoMuestreo");
                                        RotatingFileLogger.Instance.Info($"[SYNC] PuntoMuestreo '{nombre}' ELIMINADO desde el móvil");
                                    }
                                }
                                catch (Exception exItem)
                                {
                                    RotatingFileLogger.Instance.Error($"[SYNC] Error punto individual: {exItem.Message}");
                                    if (primeraExcepcion == null) primeraExcepcion = exItem;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error PuntosMuestreo: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // ===== MANTENIMIENTOS =====
                    if (root.TryGetProperty("Mantenimientos", out var mants))
                    {
                        try
                        {
                            var entrantes = mants.EnumerateArray().ToList();
                            var actuales = db.GetMantenimientosCompletos() ?? new List<Mantenimiento>();

                            bool envióListaVacia = entrantes.Count == 0;
                            bool pCTieneMuchos = actuales.Count > 10;

                            if (envióListaVacia && pCTieneMuchos)
                            {
                                RotatingFileLogger.Instance.Debug($"[SYNC] Mantenimientos: móvil envió lista vacía con {actuales.Count} registros en PC, se omite.");
                            }
                            else
                            {
                                RotatingFileLogger.Instance.Info($"[SYNC] Mantenimientos: {entrantes.Count} recibidos");

                                foreach (var item in entrantes)
                                {
                                    string uuid = "";
                                    try
                                    {
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en Mantenimiento: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm1))
                                            DateTime.TryParse(fm1.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);

                                        bool isDeleted = false;
                                        if (item.TryGetProperty("IsDeleted", out var del1))
                                            isDeleted = (del1.ValueKind == JsonValueKind.True || (del1.ValueKind == JsonValueKind.Number && del1.GetInt32() == 1));

                                        string desc = "";
                                        if (item.TryGetProperty("descripcion", out var d1)) desc = d1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(desc) && item.TryGetProperty("Descripcion", out var d2))
                                            desc = d2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(desc)) continue;

                                        var existente = actuales.FirstOrDefault(x => x.Uuid == uuid);

                                        // Leer UbicacionUuid y resolver a Id local
                                        string ubicacionUuidEntrante = "";
                                        if (item.TryGetProperty("UbicacionUuid", out var ubuProp))
                                            ubicacionUuidEntrante = ubuProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("ubicacionUuid", out var ubuProp2))
                                            ubicacionUuidEntrante = ubuProp2.GetString()?.Trim() ?? "";

                                        int ubicacionIdLocal = 0;
                                        if (!string.IsNullOrWhiteSpace(ubicacionUuidEntrante))
                                        {
                                            var ubicLocal = actualesUbiCache.FirstOrDefault(u => u.Uuid == ubicacionUuidEntrante);
                                            ubicacionIdLocal = ubicLocal?.Id ?? 0;
                                        }

                                        // Leer RecordatorioUuid y resolver a Id local
                                        string recordatorioUuidEntrante = "";
                                        if (item.TryGetProperty("RecordatorioUuid", out var recuProp))
                                            recordatorioUuidEntrante = recuProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("recordatorioUuid", out var recuProp2))
                                            recordatorioUuidEntrante = recuProp2.GetString()?.Trim() ?? "";

                                        int recordatorioIdLocal = 0;
                                        if (!string.IsNullOrWhiteSpace(recordatorioUuidEntrante))
                                        {
                                            var recLocal = actualesRecCache.FirstOrDefault(r => r.Uuid == recordatorioUuidEntrante);
                                            recordatorioIdLocal = recLocal?.Id ?? 0;
                                        }

                                        var nuevo = new Mantenimiento
                                        {
                                            Uuid = uuid,
                                            Descripcion = desc,
                                            Estado = existente?.Estado ?? "Pendiente",
                                            Tecnico = existente?.Tecnico ?? "",
                                            Tipo = existente?.Tipo ?? "General",
                                            Categoria = existente?.Categoria ?? "General",
                                            Urgente = existente?.Urgente ?? 0,
                                            UbicacionId = ubicacionIdLocal != 0 ? ubicacionIdLocal : (existente?.UbicacionId ?? 0),
                                            RecordatorioId = recordatorioIdLocal != 0 ? recordatorioIdLocal : (existente?.RecordatorioId ?? 0),
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante == DateTime.MinValue ? DateTime.Now : fechaModEntrante,
                                            PausadoHasta = existente?.PausadoHasta
                                        };

                                        if (item.TryGetProperty("completado", out var comp))
                                            nuevo.Estado = (comp.ValueKind == JsonValueKind.True || (comp.ValueKind == JsonValueKind.Number && comp.GetInt32() == 1)) ? "Finalizado" : "Pendiente";
                                        else if (item.TryGetProperty("Completado", out var comp2))
                                            nuevo.Estado = (comp2.ValueKind == JsonValueKind.True || (comp2.ValueKind == JsonValueKind.Number && comp2.GetInt32() == 1)) ? "Finalizado" : "Pendiente";

                                        if (item.TryGetProperty("tecnico", out var tec)) nuevo.Tecnico = tec.GetString() ?? "";
                                        else if (item.TryGetProperty("Tecnico", out var tec2)) nuevo.Tecnico = tec2.GetString() ?? "";

                                        if (item.TryGetProperty("tipo", out var tip)) nuevo.Tipo = tip.GetString() ?? "General";
                                        else if (item.TryGetProperty("Tipo", out var tip2)) nuevo.Tipo = tip2.GetString() ?? "General";

                                        if (item.TryGetProperty("categoria", out var cat)) nuevo.Categoria = cat.GetString() ?? "General";
                                        else if (item.TryGetProperty("Categoria", out var cat2)) nuevo.Categoria = cat2.GetString() ?? "General";

                                        if (item.TryGetProperty("urgente", out var urg))
                                            nuevo.Urgente = (urg.ValueKind == JsonValueKind.True || (urg.ValueKind == JsonValueKind.Number && urg.GetInt32() == 1)) ? 1 : 0;
                                        else if (item.TryGetProperty("Urgente", out var urg2))
                                            nuevo.Urgente = (urg2.ValueKind == JsonValueKind.True || (urg2.ValueKind == JsonValueKind.Number && urg2.GetInt32() == 1)) ? 1 : 0;

                                        string fechaStr = "";
                                        if (item.TryGetProperty("fecha", out var f1)) fechaStr = f1.GetString() ?? "";
                                        else if (item.TryGetProperty("Fecha", out var f2)) fechaStr = f2.GetString() ?? "";
                                        if (!string.IsNullOrWhiteSpace(fechaStr))
                                        {
                                            fechaStr = fechaStr.Replace("T", " ").Substring(0, Math.Min(fechaStr.Length, 19));
                                            if (DateTime.TryParse(fechaStr, CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out DateTime dt))
                                                nuevo.Fecha = dt;
                                            else nuevo.Fecha = existente?.Fecha ?? DateTime.Now;
                                        }
                                        else nuevo.Fecha = existente?.Fecha ?? DateTime.Now;

                                        string fechaProgStr = "";
                                        if (item.TryGetProperty("fechaProgramada", out var fp1)) fechaProgStr = fp1.GetString() ?? "";
                                        else if (item.TryGetProperty("FechaProgramada", out var fp2)) fechaProgStr = fp2.GetString() ?? "";
                                        if (!string.IsNullOrWhiteSpace(fechaProgStr))
                                        {
                                            fechaProgStr = fechaProgStr.Replace("T", " ").Substring(0, Math.Min(fechaProgStr.Length, 19));
                                            if (DateTime.TryParse(fechaProgStr, CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out DateTime dtProg))
                                                nuevo.FechaProgramada = dtProg;
                                            else nuevo.FechaProgramada = existente?.FechaProgramada ?? nuevo.Fecha;
                                        }
                                        else nuevo.FechaProgramada = existente?.FechaProgramada ?? nuevo.Fecha;

                                        // 🆕 P3: distinguir "no enviado" de "enviado null"
                                        if (item.TryGetProperty("PausadoHasta", out var ph1))
                                        {
                                            nuevo.PausadoHasta = ph1.ValueKind == JsonValueKind.Null ? null : ph1.GetString();
                                        }
                                        else if (item.TryGetProperty("pausadoHasta", out var ph2))
                                        {
                                            nuevo.PausadoHasta = ph2.ValueKind == JsonValueKind.Null ? null : ph2.GetString();
                                        }

                                        db.UpsertMantenimiento(nuevo);

                                        if (isDeleted)
                                        {
                                            RotatingFileLogger.Instance.Info($"[SYNC] Mantenimiento '{desc}' ELIMINADO desde el móvil");
                                        }

                                        if (existente == null && isDeleted)
                                            db.RegistrarBorrado(uuid, "Mantenimiento");
                                        else if (existente != null && fechaModEntrante > existente.FechaModificacion && isDeleted)
                                            db.RegistrarBorrado(uuid, "Mantenimiento");
                                    }
                                    catch (Exception ex)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] ERROR mantenimiento UUID {(string.IsNullOrEmpty(uuid) ? "?" : uuid)}: {ex.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = ex;
                                    }
                                }

                                var borrados = db.GetBorrados("Mantenimiento");
                                foreach (var b in borrados)
                                {
                                    var local = actuales.FirstOrDefault(x => x.Uuid == b.SyncId);
                                    if (local != null && local.FechaModificacion < b.FechaBorrado)
                                    {
                                        local.IsDeleted = true;
                                        local.FechaModificacion = b.FechaBorrado;
                                        db.UpdateMantenimiento(local);
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error en bloque mantenimientos: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // ===== REPUESTOS =====
                    if (root.TryGetProperty("Repuestos", out var reps))
                    {
                        try
                        {
                            var entrantes = reps.EnumerateArray().ToList();
                            // 🆕 DB-4: consulta directa para incluir tombstones
                            var actuales = db.GetRepuestosIncluyendoBorrados() ?? new();

                            if (entrantes.Count > 0)
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en Repuesto: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string codigo = "";
                                        if (item.TryGetProperty("codigo", out var c1)) codigo = c1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(codigo) && item.TryGetProperty("Codigo", out var c2)) codigo = c2.GetString()?.Trim() ?? "";

                                        string nombre = "";
                                        if (item.TryGetProperty("nombre", out var n1)) nombre = n1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(nombre) && item.TryGetProperty("Nombre", out var n2)) nombre = n2.GetString()?.Trim() ?? "";

                                        if (string.IsNullOrWhiteSpace(codigo) && string.IsNullOrWhiteSpace(nombre)) continue;

                                        var existente = actuales.FirstOrDefault(x => x.Uuid == uuid);
                                        if (existente != null
                                            && existente.IsDeleted
                                            && existente.FechaModificacion >= fechaModEntrante
                                            && !isDeleted)
                                        {
                                            RotatingFileLogger.Instance.Info(
                                                $"[SYNC] Repuesto '{codigo}' protegido: PC tiene tombstone más reciente");
                                            continue;
                                        }

                                        // 🆕 P1: si no hay match por Uuid, intentar por Codigo legacy sin Uuid
                                        if (existente == null && !string.IsNullOrWhiteSpace(codigo))
                                        {
                                            var legacyR = actuales.FirstOrDefault(r =>
                                                string.IsNullOrWhiteSpace(r.Uuid) &&
                                                string.Equals(r.Codigo, codigo, StringComparison.OrdinalIgnoreCase));

                                            if (legacyR != null)
                                            {
                                                legacyR.Uuid = uuid;
                                                legacyR.Nombre = !string.IsNullOrWhiteSpace(nombre) ? nombre : legacyR.Nombre;
                                                legacyR.IsDeleted = isDeleted;
                                                legacyR.FechaModificacion = fechaModEntrante;
                                                db.UpsertRepuesto(legacyR);
                                                existente = legacyR;
                                                RotatingFileLogger.Instance.Info(
                                                    $"[SYNC] Repuesto legacy '{codigo}' adoptó Uuid {uuid} (Id {legacyR.Id})");
                                            }
                                        }

                                        var nuevo = new Repuesto
                                        {
                                            Uuid = uuid,
                                            Codigo = !string.IsNullOrWhiteSpace(codigo) ? codigo : (existente?.Codigo ?? ""),
                                            Nombre = !string.IsNullOrWhiteSpace(nombre) ? nombre : (existente?.Nombre ?? "Repuesto sin nombre"),
                                            Stock = existente?.Stock ?? 0,
                                            Minimo = existente?.Minimo ?? 0,
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante
                                        };

                                        if (item.TryGetProperty("stock", out var s1)) nuevo.Stock = s1.GetInt32();
                                        else if (item.TryGetProperty("Stock", out var s2)) nuevo.Stock = s2.GetInt32();

                                        if (item.TryGetProperty("minimo", out var m1)) nuevo.Minimo = m1.GetInt32();
                                        else if (item.TryGetProperty("Minimo", out var m2)) nuevo.Minimo = m2.GetInt32();

                                        db.UpsertRepuesto(nuevo);

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "Repuesto");
                                            RotatingFileLogger.Instance.Info($"[SYNC] Repuesto '{codigo}' ELIMINADO desde el móvil");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error repuesto entrante: {ex.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = ex;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error repuestos: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // ===== RECORDATORIOS =====
                    if (root.TryGetProperty("Recordatorios", out var recs))
                    {
                        try
                        {
                            var entrantes = recs.EnumerateArray().ToList();
                            var actuales = db.GetRecordatorios() ?? new();

                            bool hayDatosValidos = entrantes.Count > 0;
                            bool caidaSospechosa = actuales.Count > 5 && entrantes.Count < actuales.Count * 0.2;
                            if (!hayDatosValidos || caidaSospechosa)
                            {
                                RotatingFileLogger.Instance.Debug($"[SYNC] Recordatorios: sync cancelada (PC {actuales.Count}, móvil {entrantes.Count})");
                            }
                            else
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en Recordatorio: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string desc = "";
                                        if (item.TryGetProperty("descripcion", out var d1)) desc = d1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(desc) && item.TryGetProperty("Descripcion", out var d2)) desc = d2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(desc)) continue;

                                        var existente = actuales.FirstOrDefault(x => x.Uuid == uuid);

                                        // Leer UbicacionUuid y resolver a Id local
                                        string ubicacionUuidEntrante = "";
                                        if (item.TryGetProperty("UbicacionUuid", out var ubuProp))
                                            ubicacionUuidEntrante = ubuProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("ubicacionUuid", out var ubuProp2))
                                            ubicacionUuidEntrante = ubuProp2.GetString()?.Trim() ?? "";

                                        int ubicacionIdLocal = 0;
                                        if (!string.IsNullOrWhiteSpace(ubicacionUuidEntrante))
                                        {
                                            var ubicLocal = actualesUbiCache.FirstOrDefault(u => u.Uuid == ubicacionUuidEntrante);
                                            ubicacionIdLocal = ubicLocal?.Id ?? 0;
                                        }

                                        var nuevo = new Recordatorio
                                        {
                                            Uuid = uuid,
                                            Descripcion = desc,
                                            Tipo = existente?.Tipo ?? "General",
                                            Periodicidad = existente?.Periodicidad ?? "Mensual",
                                            Activo = existente?.Activo ?? true,
                                            UbicacionId = ubicacionIdLocal != 0 ? ubicacionIdLocal : (existente?.UbicacionId ?? 0),
                                            PausadoHasta = existente?.PausadoHasta,
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante
                                        };

                                        if (item.TryGetProperty("tipo", out var t1)) nuevo.Tipo = t1.GetString() ?? "General";
                                        else if (item.TryGetProperty("Tipo", out var t2)) nuevo.Tipo = t2.GetString() ?? "General";

                                        if (item.TryGetProperty("periodicidad", out var p1)) nuevo.Periodicidad = p1.GetString() ?? "Mensual";
                                        else if (item.TryGetProperty("Periodicidad", out var p2)) nuevo.Periodicidad = p2.GetString() ?? "Mensual";

                                        if (item.TryGetProperty("activo", out var ac1)) nuevo.Activo = (ac1.ValueKind == JsonValueKind.True || (ac1.ValueKind == JsonValueKind.Number && ac1.GetInt32() == 1));
                                        else if (item.TryGetProperty("Activo", out var ac2)) nuevo.Activo = (ac2.ValueKind == JsonValueKind.True || (ac2.ValueKind == JsonValueKind.Number && ac2.GetInt32() == 1));

                                        string fechaStr = "";
                                        if (item.TryGetProperty("fechaProxima", out var f1)) fechaStr = f1.GetString() ?? "";
                                        else if (item.TryGetProperty("FechaProxima", out var f2)) fechaStr = f2.GetString() ?? "";
                                        else if (item.TryGetProperty("fecha", out var f3)) fechaStr = f3.GetString() ?? "";
                                        else if (item.TryGetProperty("Fecha", out var f4)) fechaStr = f4.GetString() ?? "";

                                        // 🆕 P3: distinguir "no enviado" de "enviado null"
                                        if (item.TryGetProperty("pausadoHasta", out var ph1))
                                        {
                                            nuevo.PausadoHasta = ph1.ValueKind == JsonValueKind.Null ? null : ph1.GetString();
                                        }
                                        else if (item.TryGetProperty("PausadoHasta", out var ph2))
                                        {
                                            nuevo.PausadoHasta = ph2.ValueKind == JsonValueKind.Null ? null : ph2.GetString();
                                        }

                                        if (!string.IsNullOrWhiteSpace(fechaStr))
                                        {
                                            fechaStr = fechaStr.Replace("T", " ").Substring(0, Math.Min(fechaStr.Length, 19));
                                            if (DateTime.TryParse(fechaStr, CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out DateTime dt))
                                                nuevo.Fecha = dt;
                                            else nuevo.Fecha = existente?.Fecha ?? DateTime.Now;
                                        }
                                        else nuevo.Fecha = existente?.Fecha ?? DateTime.Now;

                                        db.UpsertRecordatorio(nuevo);

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "Recordatorio");
                                            RotatingFileLogger.Instance.Info($"[SYNC] Recordatorio '{desc}' ELIMINADO desde el móvil");
                                        }
                                    }
                                    catch (Exception exItem)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error recordatorio individual: {exItem.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = exItem;
                                    }
                                }

                                var borrados = db.GetBorrados("Recordatorio");
                                foreach (var b in borrados)
                                {
                                    var local = actuales.FirstOrDefault(x => x.Uuid == b.SyncId);
                                    if (local != null && local.FechaModificacion < b.FechaBorrado)
                                    {
                                        local.IsDeleted = true;
                                        local.FechaModificacion = b.FechaBorrado;
                                        db.UpdateRecordatorio(local);
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error recordatorios: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }

                        // Refrescar la caché de recordatorios (puede haber nuevos)
                        actualesRecCache = db.GetRecordatorios() ?? new List<Recordatorio>();
                    }

                    // ===== PRODUCTOS =====
                    if (root.TryGetProperty("Productos", out var prods))
                    {
                        try
                        {
                            var entrantes = prods.EnumerateArray().ToList();
                            // 🆕 DB-4: consulta directa para incluir tombstones
                            var actuales = db.GetConnection()
                                .Query<Producto>("SELECT * FROM Productos")
                                .ToList();

                            if (entrantes.Count > 0)
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en Producto: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string codigo = "";
                                        if (item.TryGetProperty("codigo", out var c1)) codigo = c1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(codigo) && item.TryGetProperty("Codigo", out var c2)) codigo = c2.GetString()?.Trim() ?? "";

                                        string desc = "";
                                        if (item.TryGetProperty("descripcion", out var d1)) desc = d1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(desc) && item.TryGetProperty("Descripcion", out var d2)) desc = d2.GetString()?.Trim() ?? "";

                                        if (string.IsNullOrWhiteSpace(codigo) && string.IsNullOrWhiteSpace(desc)) continue;

                                        var existente = actuales.FirstOrDefault(x => x.Uuid == uuid);

                                        if (existente != null
                                            && existente.IsDeleted
                                            && existente.FechaModificacion >= fechaModEntrante
                                            && !isDeleted)
                                        {
                                            RotatingFileLogger.Instance.Debug($"[SYNC] Producto {uuid} protegido (tombstone del PC más reciente)");
                                            continue;
                                        }

                                        // 🆕 P1: si no hay match por Uuid, intentar por Codigo legacy sin Uuid
                                        if (existente == null && !string.IsNullOrWhiteSpace(codigo))
                                        {
                                            var legacyP = actuales.FirstOrDefault(p =>
                                                string.IsNullOrWhiteSpace(p.Uuid) &&
                                                string.Equals(p.Codigo, codigo, StringComparison.OrdinalIgnoreCase));

                                            if (legacyP != null)
                                            {
                                                legacyP.Uuid = uuid;
                                                legacyP.Descripcion = !string.IsNullOrWhiteSpace(desc) ? desc : legacyP.Descripcion;
                                                legacyP.IsDeleted = isDeleted;
                                                legacyP.FechaModificacion = fechaModEntrante;
                                                db.UpsertProducto(legacyP);
                                                existente = legacyP;
                                                RotatingFileLogger.Instance.Info(
                                                    $"[SYNC] Producto legacy '{codigo}' adoptó Uuid {uuid} (Id {legacyP.Id})");
                                            }
                                        }

                                        var nuevo = new Producto
                                        {
                                            Uuid = uuid,
                                            Codigo = !string.IsNullOrWhiteSpace(codigo) ? codigo : (existente?.Codigo ?? ""),
                                            Descripcion = !string.IsNullOrWhiteSpace(desc) ? desc : (existente?.Descripcion ?? ""),
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante
                                        };

                                        db.UpsertProducto(nuevo);

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "Producto");
                                            RotatingFileLogger.Instance.Info($"[SYNC] Producto {uuid} ELIMINADO desde el móvil");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error producto entrante: {ex.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = ex;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error al procesar productos: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // ===== CONTACTOS =====
                    if (root.TryGetProperty("Contactos", out var conts))
                    {
                        try
                        {
                            var entrantes = conts.EnumerateArray().ToList();
                            // 🆕 DB-4: consulta directa para incluir tombstones
                            var actuales = db.GetConnection()
                                .Query<Contactos>("SELECT * FROM Contactos")
                                .ToList();

                            if (entrantes.Count > 0)
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en Contacto: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string nombre = "";
                                        if (item.TryGetProperty("nombre", out var n1)) nombre = n1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(nombre) && item.TryGetProperty("Nombre", out var n2)) nombre = n2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(nombre)) continue;

                                        string empresa = item.TryGetProperty("empresa", out var e1) ? e1.GetString() ?? "" : (item.TryGetProperty("Empresa", out var e2) ? e2.GetString() ?? "" : "");
                                        string telefono = item.TryGetProperty("telefono", out var t1) ? t1.GetString() ?? "" : (item.TryGetProperty("Telefono", out var t2) ? t2.GetString() ?? "" : "");
                                        string email = item.TryGetProperty("email", out var em1) ? em1.GetString() ?? "" : (item.TryGetProperty("Email", out var em2) ? em2.GetString() ?? "" : "");
                                        string notas = item.TryGetProperty("notas", out var nt1) ? nt1.GetString() ?? "" : (item.TryGetProperty("Notas", out var nt2) ? nt2.GetString() ?? "" : "");

                                        var nuevo = new Contactos
                                        {
                                            Uuid = uuid,
                                            Nombre = nombre,
                                            Empresa = empresa,
                                            Telefono = telefono,
                                            Email = email,
                                            Notas = notas,
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante
                                        };

                                        db.UpsertContacto(nuevo);

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "Contacto");
                                            RotatingFileLogger.Instance.Info($"[SYNC] Contacto '{nombre}' ELIMINADO desde el móvil");
                                        }
                                    }
                                    catch (Exception exItem)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error contacto individual: {exItem.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = exItem;
                                    }
                                }
                            }
                            else
                            {
                                RotatingFileLogger.Instance.Debug("[SYNC] Contactos: lista vacía, se omite");
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error al procesar contactos: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // ===== NOTAS =====
                    if (root.TryGetProperty("Notas", out var notasProp))
                    {
                        try
                        {
                            var entrantes = notasProp.EnumerateArray().ToList();
                            // 🆕 DB-4: consulta directa para incluir tombstones
                            var actuales = db.GetConnection()
                                .Query<Notas>("SELECT * FROM Notas")
                                .ToList();

                            if (entrantes.Count > 0)
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        // 🆕 D.2: validar que el Uuid sea un GUID válido
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en Nota: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string titulo = "";
                                        if (item.TryGetProperty("titulo", out var ti1)) titulo = ti1.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(titulo) && item.TryGetProperty("Titulo", out var ti2))
                                            titulo = ti2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(titulo)) continue;

                                        string descripcion = item.TryGetProperty("descripcion", out var d1) ? d1.GetString() ?? ""
                                                           : item.TryGetProperty("Descripcion", out var d2) ? d2.GetString() ?? "" : "";

                                        string fecha = item.TryGetProperty("fecha", out var f1) ? f1.GetString() ?? ""
                                                     : item.TryGetProperty("Fecha", out var f2) ? f2.GetString() ?? "" : "";

                                        string hora = item.TryGetProperty("hora", out var h1) ? h1.GetString() ?? ""
                                                    : item.TryGetProperty("Hora", out var h2) ? h2.GetString() ?? "" : "";

                                        string prioridad = item.TryGetProperty("prioridad", out var p1) ? p1.GetString() ?? "media"
                                                         : item.TryGetProperty("Prioridad", out var p2) ? p2.GetString() ?? "media" : "media";

                                        string ubicacionUuidEntrante = "";
                                        if (item.TryGetProperty("UbicacionUuid", out var ubuProp))
                                            ubicacionUuidEntrante = ubuProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("ubicacionUuid", out var ubuProp2))
                                            ubicacionUuidEntrante = ubuProp2.GetString()?.Trim() ?? "";

                                        int ubicacionIdLocal = 0;
                                        if (!string.IsNullOrWhiteSpace(ubicacionUuidEntrante))
                                        {
                                            var ubicLocal = actualesUbiCache.FirstOrDefault(u => u.Uuid == ubicacionUuidEntrante);
                                            ubicacionIdLocal = ubicLocal?.Id ?? 0;
                                        }

                                        bool completada = false;
                                        if (item.TryGetProperty("Completada", out var c1))
                                            completada = c1.ValueKind == JsonValueKind.True
                                                      || (c1.ValueKind == JsonValueKind.Number && c1.GetInt32() == 1);
                                        else if (item.TryGetProperty("completada", out var c2))
                                            completada = c2.ValueKind == JsonValueKind.True
                                                      || (c2.ValueKind == JsonValueKind.Number && c2.GetInt32() == 1);

                                        string fechaCreacion = item.TryGetProperty("FechaCreacion", out var fc1) ? fc1.GetString() ?? ""
                                                             : item.TryGetProperty("fechaCreacion", out var fc2) ? fc2.GetString() ?? "" : "";

                                        // 🆕 P3: distinguir "no enviado" de "enviado null"
                                        string pausadoHasta = null;
                                        if (item.TryGetProperty("PausadoHasta", out var ph1))
                                        {
                                            pausadoHasta = ph1.ValueKind == JsonValueKind.Null ? null : ph1.GetString();
                                        }
                                        else if (item.TryGetProperty("pausadoHasta", out var ph2))
                                        {
                                            pausadoHasta = ph2.ValueKind == JsonValueKind.Null ? null : ph2.GetString();
                                        }

                                        var nuevo = new Notas
                                        {
                                            Uuid = uuid,
                                            Titulo = titulo,
                                            Descripcion = descripcion,
                                            Fecha = fecha,
                                            Hora = hora,
                                            Prioridad = prioridad,
                                            UbicacionId = ubicacionIdLocal,
                                            Completada = completada,
                                            PausadoHasta = pausadoHasta,
                                            IsDeleted = isDeleted,
                                            FechaCreacion = fechaCreacion,
                                            FechaModificacion = fechaModEntrante
                                        };

                                        db.UpsertNota(nuevo);

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "Nota");
                                            RotatingFileLogger.Instance.Info($"[SYNC] Nota '{titulo}' ELIMINADA desde el móvil");
                                        }
                                    }
                                    catch (Exception exItem)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error nota individual: {exItem.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = exItem;
                                    }
                                }
                            }
                            else
                            {
                                RotatingFileLogger.Instance.Debug("[SYNC] Notas: lista vacía, se omite.");
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error al procesar notas: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // ===== CONTROL DE SEGURIDAD =====
                    if (root.TryGetProperty("ControlSeguridad", out var csProp))
                    {
                        try
                        {
                            var entrantes = csProp.EnumerateArray().ToList();
                            var actuales = db.GetConnection()
                                .Query<ControlSeguridadItem>("SELECT * FROM ControlSeguridad")
                                .ToList();

                            if (entrantes.Count > 0)
                            {
                                foreach (var item in entrantes)
                                {
                                    try
                                    {
                                        string uuid = "";
                                        if (item.TryGetProperty("Uuid", out var uProp)) uuid = uProp.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("uuid", out var uProp2)) uuid = uProp2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                                        if (!Guid.TryParse(uuid, out _))
                                        {
                                            RotatingFileLogger.Instance.Warn(
                                                $"[SYNC] Uuid inválido descartado en ControlSeguridad: '{uuid}'");
                                            continue;
                                        }

                                        DateTime fechaModEntrante = DateTime.MinValue;
                                        if (item.TryGetProperty("FechaModificacion", out var fm))
                                            DateTime.TryParse(fm.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        else if (item.TryGetProperty("fechaModificacion", out var fm2))
                                            DateTime.TryParse(fm2.GetString(), CultureInfo.InvariantCulture,
                                                DateTimeStyles.RoundtripKind, out fechaModEntrante);
                                        if (fechaModEntrante == DateTime.MinValue) fechaModEntrante = DateTime.Now;

                                        bool isDeleted = false;
                                        JsonElement delEl;
                                        if (item.TryGetProperty("IsDeleted", out delEl) || item.TryGetProperty("isDeleted", out delEl))
                                        {
                                            if (delEl.ValueKind == JsonValueKind.True) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.Number && delEl.GetInt32() == 1) isDeleted = true;
                                            else if (delEl.ValueKind == JsonValueKind.String)
                                            {
                                                var s = delEl.GetString()?.Trim().ToLower();
                                                isDeleted = (s == "1" || s == "true");
                                            }
                                        }

                                        string habitacion = "";
                                        if (item.TryGetProperty("Habitacion", out var h1)) habitacion = h1.GetString()?.Trim() ?? "";
                                        else if (item.TryGetProperty("habitacion", out var h2)) habitacion = h2.GetString()?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(habitacion)) continue;

                                        var existente = actuales.FirstOrDefault(x => x.Uuid == uuid);
                                        if (existente != null
                                            && existente.IsDeleted
                                            && existente.FechaModificacion >= fechaModEntrante
                                            && !isDeleted)
                                        {
                                            RotatingFileLogger.Instance.Debug(
                                                $"[SYNC] ControlSeguridad '{habitacion}' protegido (tombstone del PC más reciente)");
                                            continue;
                                        }

                                        string LeerCampo(string pascal, string camel)
                                        {
                                            if (item.TryGetProperty(pascal, out var p)) return p.GetString() ?? "";
                                            if (item.TryGetProperty(camel, out var c)) return c.GetString() ?? "";
                                            return "";
                                        }

                                        var nuevo = new ControlSeguridadItem
                                        {
                                            Uuid = uuid,
                                            Habitacion = habitacion,
                                            HabTimbre = LeerCampo("HabTimbre", "habTimbre"),
                                            HabBusca = LeerCampo("HabBusca", "habBusca"),
                                            HabPila = LeerCampo("HabPila", "habPila"),
                                            AseoTimbre = LeerCampo("AseoTimbre", "aseoTimbre"),
                                            AseoBusca = LeerCampo("AseoBusca", "aseoBusca"),
                                            AseoPila = LeerCampo("AseoPila", "aseoPila"),
                                            FechaRevision = LeerCampo("FechaRevision", "fechaRevision"),
                                            Usuario = LeerCampo("Usuario", "usuario"),
                                            IsDeleted = isDeleted,
                                            FechaModificacion = fechaModEntrante
                                        };

                                        db.UpsertControlSeguridad(nuevo);

                                        if (isDeleted)
                                        {
                                            db.RegistrarBorrado(uuid, "ControlSeguridad");
                                            RotatingFileLogger.Instance.Info(
                                                $"[SYNC] ControlSeguridad '{habitacion}' ELIMINADO desde el móvil");
                                        }
                                    }
                                    catch (Exception exItem)
                                    {
                                        RotatingFileLogger.Instance.Error($"[SYNC] Error ControlSeguridad individual: {exItem.Message}");
                                        if (primeraExcepcion == null) primeraExcepcion = exItem;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            RotatingFileLogger.Instance.Error($"[SYNC] Error ControlSeguridad: {ex.Message}");
                            if (primeraExcepcion == null) primeraExcepcion = ex;
                        }
                    }

                    // 🆕 P7 + P10: si hubo excepción crítica, NO se llama a Complete() → rollback
                    if (primeraExcepcion == null)
                    {
                        transaction.Complete();
                    }
                    else
                    {
                        RotatingFileLogger.Instance.Error(
                            $"[SYNC] Rollback por excepción crítica: {primeraExcepcion.Message}");
                    }
                } // fin del using TransactionScope

                // 🆕 P10: relanzar la excepción crítica para que P4 (500) funcione
                if (primeraExcepcion != null)
                {
                    throw new InvalidOperationException(
                        $"Sincronización abortada: {primeraExcepcion.Message}",
                        primeraExcepcion);
                }

                // Limpieza de borrados antiguos (fuera de la transacción, no es crítico)
                try
                {
                    db.LimpiarBorradosAntiguos();
                }
                catch (Exception ex)
                {
                    RotatingFileLogger.Instance.Error($"[SYNC] Error al limpiar borrados antiguos: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"Error en Sincronizar: {ex.Message}");
                RotatingFileLogger.Instance.Error($"StackTrace: {ex.StackTrace}");
                // 🆕 P10: relanzar SIEMPRE para que P4 (500) se active
                throw;
            }
        }

        // ============================================================
        // PPCL · Recibir TXT desde el móvil
        // ============================================================
        private async Task HandlePpclUpload(HttpListenerContext context)
        {
            var response = context.Response;
            try
            {
                string texto;
                using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
                {
                    texto = await reader.ReadToEndAsync();
                }

                if (string.IsNullOrWhiteSpace(texto))
                {
                    await ResponderJsonAsync(response, 400, new { ok = false, error = "Body vacío" });
                    return;
                }

                if (!texto.Contains("@@JSON_START@@") || !texto.Contains("@@JSON_END@@"))
                {
                    await ResponderJsonAsync(response, 400, new
                    {
                        ok = false,
                        error = "Formato inválido: falta @@JSON_START@@ o @@JSON_END@@"
                    });
                    return;
                }

                string mes = ExtraerMesDeTxtPPCL(texto);

                var baseDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Residencia", "ppcl_pendientes");
                Directory.CreateDirectory(baseDir);

                var nombre = $"PPCL_{mes}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                var ruta = Path.Combine(baseDir, nombre);

                await File.WriteAllTextAsync(ruta, texto, new UTF8Encoding(false));

                int bytes = Encoding.UTF8.GetByteCount(texto);
                RotatingFileLogger.Instance.Info(
                    $"[PPCL-UPLOAD] Recibido {bytes} bytes (mes '{mes}') → {ruta}");

                await ResponderJsonAsync(response, 200, new
                {
                    ok = true,
                    bytes = bytes,
                    nombre = nombre,
                    mes = mes,
                    ruta = ruta
                });
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-UPLOAD] Error: {ex.Message}");
                try { await ResponderJsonAsync(response, 500, new { ok = false, error = ex.Message }); }
                catch { }
            }
        }

        private async Task ResponderJsonAsync(HttpListenerResponse response, int statusCode, object payload)
        {
            var json = JsonSerializer.Serialize(payload);
            var buffer = Encoding.UTF8.GetBytes(json);
            response.StatusCode = statusCode;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = buffer.Length;
            await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            response.OutputStream.Close();
            response.Close();
        }

        private static string ExtraerMesDeTxtPPCL(string texto)
        {
            try
            {
                var m = System.Text.RegularExpressions.Regex.Match(
                    texto, "\"mes\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success)
                {
                    var mes = m.Groups[1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(mes))
                        return SanearNombreArchivo(mes);
                }
            }
            catch { }

            try
            {
                var m = System.Text.RegularExpressions.Regex.Match(texto, @"MES:\s*(.+)");
                if (m.Success)
                {
                    var mes = m.Groups[1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(mes))
                        return SanearNombreArchivo(mes);
                }
            }
            catch { }

            return DateTime.Now.ToString("yyyy-MM");
        }

        private static string SanearNombreArchivo(string s)
        {
            var invalidos = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (var c in s)
                sb.Append(invalidos.Contains(c) ? '_' : c);
            var limpio = sb.ToString().Replace(' ', '_').Trim('_');
            return string.IsNullOrWhiteSpace(limpio) ? "sin_mes" : limpio;
        }

        // ============================================================
        // PPCL · Listar archivos disponibles para el móvil
        // ============================================================
        private async Task HandlePpclList(HttpListenerContext context)
        {
            var response = context.Response;
            try
            {
                var carpeta = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Residencia", "ppcl_para_movil");

                Directory.CreateDirectory(carpeta);

                var archivos = Directory.GetFiles(carpeta, "*.txt")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(fi => fi.LastWriteTimeUtc)
                    .Select(fi => new
                    {
                        nombre = fi.Name,
                        bytes = fi.Length,
                        fecha = fi.LastWriteTimeUtc.ToString("O"),
                        fechaLocal = fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm")
                    })
                    .ToList();

                var payload = new
                {
                    ok = true,
                    total = archivos.Count,
                    carpeta = carpeta,
                    archivos = archivos
                };

                await ResponderJsonAsync(response, 200, payload);
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-LIST] Error: {ex.Message}");
                try { await ResponderJsonAsync(response, 500, new { ok = false, error = ex.Message }); }
                catch { }
            }
        }

        // ============================================================
        // PPCL · Descargar un archivo concreto
        // ============================================================
        private async Task HandlePpclDownload(HttpListenerContext context)
        {
            var response = context.Response;
            try
            {
                var query = context.Request.QueryString;
                var nombre = query["nombre"]?.Trim() ?? "";

                if (string.IsNullOrWhiteSpace(nombre))
                {
                    await ResponderJsonAsync(response, 400, new
                    {
                        ok = false,
                        error = "Falta el parámetro 'nombre'"
                    });
                    return;
                }

                nombre = Path.GetFileName(nombre);

                if (!nombre.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    await ResponderJsonAsync(response, 400, new
                    {
                        ok = false,
                        error = "Solo se permiten archivos .txt"
                    });
                    return;
                }

                var carpeta = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Residencia", "ppcl_para_movil");
                var ruta = Path.Combine(carpeta, nombre);

                if (!File.Exists(ruta))
                {
                    await ResponderJsonAsync(response, 404, new
                    {
                        ok = false,
                        error = $"No existe el archivo '{nombre}'"
                    });
                    return;
                }

                string texto;
                using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                {
                    texto = await sr.ReadToEndAsync();
                }

                var bytes = Encoding.UTF8.GetBytes(texto);
                response.StatusCode = 200;
                response.ContentType = "text/plain; charset=utf-8";
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes, 0, bytes.Length);
                response.OutputStream.Close();
                response.Close();

                RotatingFileLogger.Instance.Info(
                    $"[PPCL-DOWNLOAD] Enviado '{nombre}' ({bytes.Length} bytes)");
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-DOWNLOAD] Error: {ex.Message}");
                try { await ResponderJsonAsync(response, 500, new { ok = false, error = ex.Message }); }
                catch { }
            }
        }


    }
}