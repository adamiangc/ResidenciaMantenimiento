using Dapper;
using Microsoft.Data.Sqlite;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Transactions;
using static System.Net.Mime.MediaTypeNames;


namespace ResidenciaMantenimiento.Services
{
    public class DatabaseService
    {
        private static readonly object _dbLock = new object();

        public static string GetDataFolder()
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Residencia");       // → C:\ProgramData\Residencia
            Directory.CreateDirectory(folder);
            return folder;
        }
        private readonly string _connectionString =
            $"Data Source={Path.Combine(GetDataFolder(), "residencia_pro.db")};" +
            "Default Timeout=30;" +
            "Pooling=true;";

        /// <summary>
        /// Devuelve la ruta física del archivo .db (para backups de emergencia).
        /// Coincide exactamente con la usada en _connectionString.
        /// </summary>
        public string GetDatabasePath()
            => Path.Combine(GetDataFolder(), "residencia_pro.db");


        public DatabaseService()
        {
            MigrarBaseAntiguaSiExiste();
            CrearTablas();

            // ❌ DESHABILITADO: no queremos datos de ejemplo automáticos
            // if (GetCount("Ubicaciones", "1=1") == 0)
            // {
            //     InsertarDatosEjemplo();
            // }
        }

        private void MigrarBaseAntiguaSiExiste()
        {
            // Migración obsoleta: las BDs ahora viven en GetDataFolder() (ProgramData).
            // Si necesitas migrar desde una versión antigua, hazlo una vez manualmente
            // copiando los archivos a C:\ProgramData\Residencia\.
            return;
        }
        #region 1. NÚCLEO Y ESTRUCTURA

        public IDbConnection GetConnection()
        {
            var conn = new SqliteConnection(_connectionString);
            conn.Open();

            // WAL permite leer mientras se escribe (evita "database is locked")
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA journal_mode=WAL;";
                cmd.ExecuteNonQuery();
            }

            // 🆕 P7: si hay un TransactionScope ambiental, enlazar la conexión
            // para que los Upsert/Update/Insert participen del rollback global.
            try
            {
                if (Transaction.Current != null)
                {
                    conn.EnlistTransaction(Transaction.Current);
                }
            }
            catch (Exception ex)
            {
                // Si falla el enlist (raro), seguimos sin transacción ambiental.
                // Es mejor que la sync funcione sin atomicidad global a que falle entera.
                RotatingFileLogger.Instance.Error(
                    $"[DB] No se pudo enlistar la conexión al TransactionScope: {ex.Message}");
            }

            return conn;
        }

        public DataTable ExecuteQuery(string sql)
        {
            DataTable dt = new DataTable();
            try
            {
                using var connection = GetConnection();   // ✅ aplica WAL
                using var command = (SqliteCommand)connection.CreateCommand();
                command.CommandText = sql;
                using var reader = command.ExecuteReader();
                dt.Load(reader);
            }
            catch (Exception ex) { Debug.WriteLine($"Error en ExecuteQuery: {ex.Message}"); }
            return dt;
        }

        private void CrearTablas()
        {
            using var db = GetConnection();

            // ── Migración Ubicaciones: añadir IsDeleted, FechaModificacion y Uuid si faltan ──
            try
            {
                var colsUbi = db.Query<string>("SELECT name FROM pragma_table_info('Ubicaciones')").ToList();
                if (!colsUbi.Contains("IsDeleted"))
                {
                    db.Execute("ALTER TABLE Ubicaciones ADD COLUMN IsDeleted INTEGER DEFAULT 0");
                    RotatingFileLogger.Instance.Info("[DB] Columna IsDeleted añadida a Ubicaciones");
                }
                if (!colsUbi.Contains("FechaModificacion"))
                {
                    db.Execute("ALTER TABLE Ubicaciones ADD COLUMN FechaModificacion TEXT NOT NULL DEFAULT (datetime('now'))");
                    RotatingFileLogger.Instance.Info("[DB] Columna FechaModificacion añadida a Ubicaciones");
                }
                // 🆕 Uuid en Ubicaciones (necesario para sync por Uuid)
                if (!colsUbi.Contains("Uuid"))
                {
                    db.Execute("ALTER TABLE Ubicaciones ADD COLUMN Uuid TEXT");
                    RotatingFileLogger.Instance.Info("[DB] Columna Uuid añadida a Ubicaciones");
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DB] Error migración Ubicaciones: {ex.Message}");
            }

            db.Execute(@"
        CREATE TABLE IF NOT EXISTS Ubicaciones (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Nombre TEXT NOT NULL,
            Planta TEXT,
            Tipo TEXT DEFAULT 'Habitación'
        );

        CREATE TABLE IF NOT EXISTS Repuestos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Codigo TEXT UNIQUE,
            Nombre TEXT,
            Stock INTEGER,
            Minimo INTEGER,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS Mantenimientos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            UbicacionId INTEGER,
            Descripcion TEXT,
            Fecha TEXT,
            FechaProgramada TEXT,
            Tecnico TEXT,
            Urgente INTEGER,
            Estado TEXT,
            Tipo TEXT,
            Categoria TEXT,
            RecordatorioId INTEGER,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now')),
            FOREIGN KEY(UbicacionId) REFERENCES Ubicaciones(Id)
        );

        CREATE TABLE IF NOT EXISTS Recordatorios (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Fecha TEXT,
            UbicacionId INTEGER,
            Tipo TEXT,
            Periodicidad TEXT,
            Descripcion TEXT,
            Activo INTEGER DEFAULT 1,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now')),
            FOREIGN KEY(UbicacionId) REFERENCES Ubicaciones(Id)
        );


        CREATE TABLE IF NOT EXISTS Usuarios (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Username TEXT UNIQUE,
            Password TEXT,
            Rol TEXT
        );

        CREATE TABLE IF NOT EXISTS Historial (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            FechaHora TEXT,
            Accion TEXT,
            Entidad TEXT,
            Detalle TEXT
        );

        CREATE TABLE IF NOT EXISTS RepuestosUsados (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            MantenimientoId INTEGER,
            RepuestoId INTEGER,
            Cantidad INTEGER,
            FOREIGN KEY(MantenimientoId) REFERENCES Mantenimientos(Id),
            FOREIGN KEY(RepuestoId) REFERENCES Repuestos(Id)
        );

        CREATE TABLE IF NOT EXISTS TiposUbicacion (
            Nombre TEXT PRIMARY KEY
        );

        CREATE TABLE IF NOT EXISTS Contactos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Nombre TEXT NOT NULL,
            Empresa TEXT,
            Telefono TEXT NOT NULL,
            Email TEXT,
            Notas TEXT,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS Productos (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Codigo TEXT UNIQUE NOT NULL,
            Descripcion TEXT,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS PuntosMuestreo (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Nombre TEXT NOT NULL,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS Borrados (
            SyncId TEXT NOT NULL,
            Entidad TEXT NOT NULL,
            FechaBorrado TEXT NOT NULL
        );
        
CREATE TABLE IF NOT EXISTS Notas (
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    Uuid              TEXT NOT NULL UNIQUE,
    Titulo            TEXT NOT NULL,
    Descripcion       TEXT,
    Fecha             TEXT NOT NULL,        -- 'YYYY-MM-DD'
    Hora              TEXT,                 -- 'HH:mm'
    Prioridad         TEXT DEFAULT 'media', -- 'baja' | 'media' | 'alta'
    UbicacionId       INTEGER DEFAULT 0,    -- 0 = sin ubicación
    Completada        INTEGER DEFAULT 0,    -- 0/1 (SQLite no tiene bool)
    PausadoHasta      TEXT, 
    IsDeleted         INTEGER DEFAULT 0,    -- 0/1 (borrado lógico)
    FechaCreacion     TEXT,
    FechaModificacion TEXT NOT NULL         -- ISO 8601
);
 CREATE TABLE IF NOT EXISTS ControlSeguridad (
        Id INTEGER PRIMARY KEY AUTOINCREMENT,
        Uuid TEXT DEFAULT '',
        Habitacion TEXT NOT NULL,
        HabTimbre TEXT,
        HabBusca TEXT,
        HabPila TEXT,
        AseoTimbre TEXT,
        AseoBusca TEXT,
        AseoPila TEXT,
        FechaRevision TEXT,
        Usuario TEXT,
        IsDeleted INTEGER DEFAULT 0,
        FechaModificacion TEXT
    );

CREATE INDEX IF NOT EXISTS IX_Notas_Fecha ON Notas(Fecha);
CREATE INDEX IF NOT EXISTS IX_Notas_Uuid ON Notas(Uuid);
CREATE INDEX IF NOT EXISTS IX_Notas_IsDeleted ON Notas(IsDeleted);

    CREATE TABLE IF NOT EXISTS NotasHistorial (
        Id              INTEGER PRIMARY KEY AUTOINCREMENT,
        NotaId          INTEGER NOT NULL,
        Uuid            TEXT NOT NULL,
        Titulo          TEXT,
        Accion          TEXT NOT NULL,
        FechaAccion     TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS IX_NotasHistorial_NotaId  ON NotasHistorial(NotaId);
    CREATE INDEX IF NOT EXISTS IX_NotasHistorial_Uuid    ON NotasHistorial(Uuid);
    CREATE INDEX IF NOT EXISTS IX_NotasHistorial_Fecha   ON NotasHistorial(FechaAccion);

    CREATE TABLE IF NOT EXISTS Configuracion (
    Clave TEXT PRIMARY KEY,
    Valor TEXT
);


    ");

            // ============================================================
            // MIGRACIONES AUTOMÁTICAS (idempotentes, se ejecutan cada arranque)
            // ============================================================
            try
            {
                // ── 1. Renombrar tombstones antiguos sin sufijo ──────────────────
                var tombstonesSinSufijo = db.Query<int>(@"
        SELECT COUNT(*) FROM Productos 
        WHERE IsDeleted = 1 
          AND Codigo NOT LIKE '%\_DEL\_%' ESCAPE '\' 
          AND Codigo NOT LIKE '%\_OLD\_%' ESCAPE '\'").FirstOrDefault();

                if (tombstonesSinSufijo > 0)
                {
                    db.Execute(@"
            UPDATE Productos 
            SET Codigo = Codigo || '_OLD_' || Id
            WHERE IsDeleted = 1 
              AND Codigo NOT LIKE '%\_DEL\_%' ESCAPE '\' 
              AND Codigo NOT LIKE '%\_OLD\_%' ESCAPE '\'");
                    RotatingFileLogger.Instance.Info($"[DB] {tombstonesSinSufijo} tombstones antiguos renombrados con sufijo _OLD_");
                }

                //// ── 2. Añadir columnas faltantes a PpclTurbidez ─────────────────
                //var colsTurbidez = db.Query<string>("SELECT name FROM pragma_table_info('PpclTurbidez')").ToList();
                //if (!colsTurbidez.Contains("TurbidezFria"))
                //{
                //    db.Execute("ALTER TABLE PpclTurbidez ADD COLUMN TurbidezFria TEXT");
                //    RotatingFileLogger.Instance.Info("[DB] Columna TurbidezFria añadida a PpclTurbidez");
                //}
                //if (!colsTurbidez.Contains("TurbidezCal"))
                //{
                //    db.Execute("ALTER TABLE PpclTurbidez ADD COLUMN TurbidezCal TEXT");
                //    RotatingFileLogger.Instance.Info("[DB] Columna TurbidezCal añadida a PpclTurbidez");
                //}

                // ── 3. Añadir columnas faltantes a PpclCloroPh ──────────────────
                // ⚠️ La tabla está en OTRA BD (residencia_ppcl.db), se arregla allí.
                //    Lo dejamos para PpclDatabaseService.

                // ── 4. PuntosMuestreo — asegurar que exista (por si migración) ──
                db.Execute(@"
        CREATE TABLE IF NOT EXISTS PuntosMuestreo (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Nombre TEXT NOT NULL,
            Uuid TEXT,
            IsDeleted INTEGER DEFAULT 0,
            FechaModificacion TEXT NOT NULL DEFAULT (datetime('now'))
        )");

                // ── 5. Mantenimientos — añadir columna FinalizadoDesde ──────────
                var colsMant = db.Query<string>("SELECT name FROM pragma_table_info('Mantenimientos')").ToList();
                if (!colsMant.Contains("FinalizadoDesde"))
                {
                    db.Execute("ALTER TABLE Mantenimientos ADD COLUMN FinalizadoDesde TEXT");
                    RotatingFileLogger.Instance.Info("[DB] Columna FinalizadoDesde añadida a Mantenimientos");
                }

                // ── 6. Recordatorios — añadir columna PausadoHasta ─────────────
                var colsRec = db.Query<string>("SELECT name FROM pragma_table_info('Recordatorios')").ToList();
                if (!colsRec.Contains("PausadoHasta"))
                {
                    db.Execute("ALTER TABLE Recordatorios ADD COLUMN PausadoHasta TEXT");
                    RotatingFileLogger.Instance.Info("[DB] Columna PausadoHasta añadida a Recordatorios");
                }

                // ── 7. 🆕 Notas — añadir columna PausadoHasta ─────────────────
                var colsNotas = db.Query<string>("SELECT name FROM pragma_table_info('Notas')").ToList();
                if (!colsNotas.Contains("PausadoHasta"))
                {
                    db.Execute("ALTER TABLE Notas ADD COLUMN PausadoHasta TEXT");
                    RotatingFileLogger.Instance.Info("[DB] Columna PausadoHasta añadida a Notas");
                }

                // ── 8. 🆕 Mantenimientos — añadir columna PausadoHasta ─────────
                var colsMantPausa = db.Query<string>("SELECT name FROM pragma_table_info('Mantenimientos')").ToList();
                if (!colsMantPausa.Contains("PausadoHasta"))
                {
                    db.Execute("ALTER TABLE Mantenimientos ADD COLUMN PausadoHasta TEXT");
                    RotatingFileLogger.Instance.Info("[DB] Columna PausadoHasta añadida a Mantenimientos");
                }

                // ── 9. 🆕 Productos — añadir columnas Stock y Minimo ──────────
                var colsProd = db.Query<string>("SELECT name FROM pragma_table_info('Productos')").ToList();
                if (!colsProd.Contains("Stock"))
                {
                    db.Execute("ALTER TABLE Productos ADD COLUMN Stock INTEGER NOT NULL DEFAULT 0");
                    RotatingFileLogger.Instance.Info("[DB] Columna Stock añadida a Productos");
                }
                if (!colsProd.Contains("Minimo"))
                {
                    db.Execute("ALTER TABLE Productos ADD COLUMN Minimo INTEGER NOT NULL DEFAULT 0");
                    RotatingFileLogger.Instance.Info("[DB] Columna Minimo añadida a Productos");
                }

                // ── 10. 🆕 Productos — índice único en Uuid ──────
                try
                {
                    db.Execute(@"
        CREATE UNIQUE INDEX IF NOT EXISTS UX_Productos_Uuid 
        ON Productos(Uuid);");   // 👈 SIN WHERE
                }
                catch (Exception ex)
                {
                    RotatingFileLogger.Instance.Error($"[DB] Error creando UX_Productos_Uuid: {ex.Message}");
                }

                // ── 11. 🆕 Productos — índice parcial en Codigo (solo vivos) ───
                //    (Comentado: requiere recrear tabla porque el UNIQUE(Codigo) está en la definición)
                //    Si algún día recreas la tabla sin UNIQUE, descomenta esto:
                //
                // try
                // {
                //     db.Execute(@"
                //         CREATE UNIQUE INDEX IF NOT EXISTS UX_Productos_CodigoVivo 
                //         ON Productos(Codigo) 
                //         WHERE IsDeleted = 0;");
                // }
                // catch (Exception ex)
                // {
                //     RotatingFileLogger.Instance.Error($"[DB] Error creando UX_Productos_CodigoVivo: {ex.Message}");
                // }



                // ═══════════════════════════════════════════════════════════
                // ── 12. 🆕 Índices UNIQUE(Uuid) en todas las tablas de sync ──
                //     Objetivo: garantizar que el Uuid es la identidad global
                //     y evitar duplicados si el sync intenta insertar dos veces
                //     la misma fila (por ejemplo, desde dos móviles a la vez).
                //     Se usa WHERE Uuid IS NOT NULL AND Uuid <> '' para no
                //     bloquear filas antiguas sin Uuid (que se bautizan en EnviarDatos).
                // ═══════════════════════════════════════════════════════════
                // Eliminar índices viejos con WHERE (para recrearlos sin WHERE)
                try
                {
                    db.Execute(@"
    DROP INDEX IF EXISTS UX_Productos_Uuid;
    DROP INDEX IF EXISTS UX_Ubicaciones_Uuid;
    DROP INDEX IF EXISTS UX_Mantenimientos_Uuid;
    DROP INDEX IF EXISTS UX_Recordatorios_Uuid;
    DROP INDEX IF EXISTS UX_Contactos_Uuid;
    DROP INDEX IF EXISTS UX_PuntosMuestreo_Uuid;
    DROP INDEX IF EXISTS UX_Repuestos_Uuid;
    DROP INDEX IF EXISTS UX_Notas_Uuid;
");

                    // Luego crear los nuevos sin WHERE
                    db.Execute(@"
    CREATE UNIQUE INDEX UX_Productos_Uuid ON Productos(Uuid);
    CREATE UNIQUE INDEX UX_Ubicaciones_Uuid ON Ubicaciones(Uuid);
    CREATE UNIQUE INDEX UX_Mantenimientos_Uuid ON Mantenimientos(Uuid);
    CREATE UNIQUE INDEX UX_Recordatorios_Uuid ON Recordatorios(Uuid);
    CREATE UNIQUE INDEX UX_Contactos_Uuid ON Contactos(Uuid);
    CREATE UNIQUE INDEX UX_PuntosMuestreo_Uuid ON PuntosMuestreo(Uuid);
    CREATE UNIQUE INDEX UX_Repuestos_Uuid ON Repuestos(Uuid);
    CREATE UNIQUE INDEX UX_Notas_Uuid ON Notas(Uuid);
");
                    RotatingFileLogger.Instance.Info("[DB] Índices UNIQUE(Uuid) creados/verificados");
                }
                catch (Exception ex)
                {
                    RotatingFileLogger.Instance.Error($"[DB] Error creando índices UNIQUE(Uuid): {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DB] Error en migraciones automáticas: {ex.Message}");
            }

            // ============================================================
            // MIGRACIÓN USUARIOS → esquema con hash + sync
            // ============================================================
            try
            {
                var colsUsuarios = db.Query<string>("SELECT name FROM pragma_table_info('Usuarios')").ToList();

                // Si NO existe la columna Uuid → esquema antiguo → reseteamos todos los usuarios
                if (!colsUsuarios.Contains("Uuid"))
                {
                    db.Execute("DELETE FROM Usuarios");
                    RotatingFileLogger.Instance.Info("[DB] Usuarios reseteados (migración a esquema con hash)");
                }

                if (!colsUsuarios.Contains("Uuid"))
                    db.Execute("ALTER TABLE Usuarios ADD COLUMN Uuid TEXT");
                if (!colsUsuarios.Contains("Activo"))
                    db.Execute("ALTER TABLE Usuarios ADD COLUMN Activo INTEGER DEFAULT 1");
                if (!colsUsuarios.Contains("DebeCambiarPassword"))
                    db.Execute("ALTER TABLE Usuarios ADD COLUMN DebeCambiarPassword INTEGER DEFAULT 0");
                if (!colsUsuarios.Contains("IsDeleted"))
                    db.Execute("ALTER TABLE Usuarios ADD COLUMN IsDeleted INTEGER DEFAULT 0");
                if (!colsUsuarios.Contains("FechaModificacion"))
                    db.Execute("ALTER TABLE Usuarios ADD COLUMN FechaModificacion TEXT");
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DB] Error migración Usuarios: {ex.Message}");
            }

            // Migración: añadir columnas si la tabla ya existía sin ellas
            try
            {
                var cols = db.Query<string>("PRAGMA table_info(ControlSeguridad)").ToList();
                if (!cols.Contains("Uuid"))
                    db.Execute("ALTER TABLE ControlSeguridad ADD COLUMN Uuid TEXT DEFAULT ''");
                if (!cols.Contains("FechaModificacion"))
                    db.Execute("ALTER TABLE ControlSeguridad ADD COLUMN FechaModificacion TEXT");
            }
            catch { }
        }
        #endregion

        #region 2. MÓDULO: UBICACIONES

        public List<Ubicacion> GetUbicaciones()
        {
            string sql = @"
        SELECT u.*, 
        (SELECT COUNT(*) FROM Mantenimientos m 
         WHERE m.UbicacionId = u.Id AND m.Tipo = 'Correctivo' 
         AND m.Fecha >= date('now', '-30 days')) as ConteoAverias30Dias,
        (SELECT COUNT(*) FROM Mantenimientos m 
         WHERE m.UbicacionId = u.Id AND m.Tipo = 'Correctivo' 
         AND m.Fecha >= date('now', '-1 year')) as ConteoAveriasAnual
        FROM Ubicaciones u 
        ORDER BY Planta, Nombre";

            using var db = GetConnection();
            return db.Query<Ubicacion>(sql).ToList();
        }

        /// <summary>
        /// Devuelve solo las ubicaciones activas (no borradas).
        /// Usar SIEMPRE para mostrar en UI (dropdowns, listas, datalists).
        /// Para sync usar GetUbicaciones() que incluye tombstones.
        /// </summary>
        public List<Ubicacion> GetUbicacionesActivas()
        {
            using var db = GetConnection();
            return db.Query<Ubicacion>(
                "SELECT * FROM Ubicaciones WHERE IsDeleted = 0 ORDER BY Planta, Nombre")
                .ToList();
        }

        public List<dynamic> GetTopUbicaciones()
        {
            string sql = @"SELECT u.Nombre as NombreUbicacion, COUNT(m.Id) as Total FROM Mantenimientos m 
                           JOIN Ubicaciones u ON m.UbicacionId = u.Id GROUP BY u.Nombre ORDER BY Total DESC LIMIT 5";
            using var db = GetConnection();
            return db.Query(sql).ToList();
        }

        /// <summary>
        /// Asigna un Uuid a un registro que no lo tiene (bautizar registros antiguos).
        /// Usado por el sync para garantizar que TODO registro que viaja al móvil tiene Uuid.
        /// Es idempotente: si el registro ya tiene Uuid, no lo sobreescribe.
        /// </summary>
        /// <param name="tabla">Nombre de la tabla (Mantenimientos, Repuestos, Productos, etc.)</param>
        /// <param name="id">Id local del registro</param>
        /// <param name="uuid">Uuid a asignar</param>
        public void AsignarUuidSiVacio(string tabla, long id, string uuid)
        {
            if (string.IsNullOrWhiteSpace(tabla)) return;
            if (string.IsNullOrWhiteSpace(uuid)) return;

            using var db = GetConnection();
            try
            {
                db.Execute(
                    $"UPDATE {tabla} SET Uuid = @uuid WHERE Id = @id AND (Uuid IS NULL OR Uuid = '')",
                    new { uuid, id });
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error(
                    $"[DB] Error AsignarUuidSiVacio({tabla}, {id}): {ex.Message}");
            }
        }

        public void InsertUbicacion(Ubicacion u)
        {
            if (u == null) return;

            // 🆕 Asignar Uuid si no lo tiene (identidad global para sync)
            if (string.IsNullOrWhiteSpace(u.Uuid))
                u.Uuid = Guid.NewGuid().ToString();

            // 🆕 Asignar FechaModificacion si no la tiene
            if (u.FechaModificacion == default)
                u.FechaModificacion = DateTime.Now;

            using var db = GetConnection();
            db.Execute(@"
        INSERT INTO Ubicaciones (Nombre, Planta, Tipo, Uuid, IsDeleted, FechaModificacion) 
        VALUES (@Nombre, @Planta, @Tipo, @Uuid, @IsDeleted, @FechaModificacion)",
                new
                {
                    u.Nombre,
                    u.Planta,
                    u.Tipo,
                    u.Uuid,
                    IsDeleted = u.IsDeleted ? 1 : 0,
                    u.FechaModificacion
                });
        }
        public void AddUbicacion(Ubicacion u)
        {
            using var db = GetConnection();
            db.Execute(@"
        INSERT INTO Ubicaciones (Nombre, Planta, Tipo, Uuid, IsDeleted, FechaModificacion) 
        VALUES (@Nombre, @Planta, @Tipo, @Uuid, @IsDeleted, @FechaModificacion)",
                new
                {
                    u.Nombre,
                    u.Planta,
                    u.Tipo,
                    u.Uuid,                                    // 🆕
                    IsDeleted = u.IsDeleted ? 1 : 0,
                    u.FechaModificacion
                });
        }
        public void UpdateUbicacion(Ubicacion u)
        {
            using var db = GetConnection();
            db.Execute(@"
        UPDATE Ubicaciones 
        SET Nombre = @Nombre, 
            Planta = @Planta, 
            Tipo = @Tipo,
            Uuid = @Uuid,                              -- 🆕
            IsDeleted = @IsDeleted, 
            FechaModificacion = @FechaModificacion 
        WHERE Id = @Id",
                new
                {
                    u.Nombre,
                    u.Planta,
                    u.Tipo,
                    u.Uuid,                                    // 🆕
                    IsDeleted = u.IsDeleted ? 1 : 0,
                    u.FechaModificacion,
                    u.Id
                });
        }
        public void DeleteUbicacion(int id) { using var db = GetConnection(); db.Execute("DELETE FROM Ubicaciones WHERE Id = @id", new { id }); }

        public List<string> GetTiposUbicacion()
        {
            using var db = GetConnection();

            // Lista maestra de tipos por defecto (idempotente)
            var iniciales = new List<string>
    {
        "Habitación", "Pasillo", "Exterior", "Almacén",
        "Servicios", "Baño", "Otros"
    };

            // Insertar solo los que falten (sin duplicar los existentes)
            foreach (var t in iniciales)
            {
                db.Execute("INSERT OR IGNORE INTO TiposUbicacion (Nombre) VALUES (@t)", new { t });
            }

            // Devolver TODOS los tipos (los nuevos + los que el usuario haya añadido a mano)
            return db.Query<string>("SELECT Nombre FROM TiposUbicacion ORDER BY Nombre").ToList();
        }

        public void UpsertUbicacion(Ubicacion nuevo)
        {
            if (nuevo == null) return;
            using var db = GetConnection();
            try
            {
                // ── BÚSQUEDA 1: por UUID (la identidad real) ────────────────────
                var existente = db.QueryFirstOrDefault<Ubicacion>(
                    "SELECT * FROM Ubicaciones WHERE Uuid = @Uuid AND Uuid IS NOT NULL AND Uuid <> ''",
                    new { nuevo.Uuid });

                // 🛡️ ESCUDO 1: PC tombstone + móvil vivo → NO resucitar
                if (existente != null && existente.IsDeleted && !nuevo.IsDeleted)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Ubicación '{nuevo.Nombre}' protegida por UUID (tombstone en PC)");
                    return;
                }

                // ── BÚSQUEDA 2: por Nombre (huérfanos sin Uuid) ────────────────
                //    Solo si la búsqueda por UUID falló. Sirve para unificar
                //    ubicaciones creadas antes de tener Uuid.
                if (existente == null && !string.IsNullOrWhiteSpace(nuevo.Nombre))
                {
                    existente = db.QueryFirstOrDefault<Ubicacion>(@"
                SELECT * FROM Ubicaciones
                WHERE LOWER(TRIM(Nombre)) = LOWER(TRIM(@Nombre))
                  AND (Uuid IS NULL OR Uuid = '')
                LIMIT 1",
                        new { nuevo.Nombre });

                    if (existente != null)
                    {
                        // Adoptar UUID del móvil (unificar)
                        if (existente.Uuid != nuevo.Uuid)
                        {
                            // 🆕 DB-2: proteger la adopción de Uuid contra colisiones UNIQUE
                            try
                            {
                                db.Execute("UPDATE Ubicaciones SET Uuid = @uuid WHERE Id = @id",
                                    new { uuid = nuevo.Uuid, id = existente.Id });
                                existente.Uuid = nuevo.Uuid;

                                RotatingFileLogger.Instance.Info(
                                    $"[UPSERT] Ubicación huérfana '{nuevo.Nombre}' unificada con UUID del móvil.");
                            }
                            catch (Exception exUuid)
                            {
                                RotatingFileLogger.Instance.Error(
                                    $"[UPSERT] No se pudo adoptar UUID en Ubicación '{nuevo.Nombre}': {exUuid.Message}");
                                // Seguimos sin adoptar; existente conserva su Uuid actual (o vacío).
                            }
                        }
                    }
                }

                // ─── CASO B: PC activo + móvil manda BORRAR → APLICAR BORRADO ───
                if (existente != null && !existente.IsDeleted && nuevo.IsDeleted)
                {
                    existente.Uuid = nuevo.Uuid;
                    existente.IsDeleted = true;
                    existente.FechaModificacion = nuevo.FechaModificacion;
                    UpdateUbicacion(existente);

                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Ubicación '{nuevo.Nombre}' ELIMINADA desde el móvil");
                    return;
                }

                // ── INSERCIÓN / ACTUALIZACIÓN FINAL ─────────────────────────────
                if (existente == null)
                {
                    // ❌ NO insertar Id del móvil → SQLite lo genera (AUTOINCREMENT)
                    db.Execute(@"
                INSERT INTO Ubicaciones (Nombre, Planta, Tipo, Uuid, IsDeleted, FechaModificacion)
                VALUES (@Nombre, @Planta, @Tipo, @Uuid, @IsDeleted, @FechaModificacion)",
                        new
                        {
                            nuevo.Nombre,
                            nuevo.Planta,
                            nuevo.Tipo,
                            nuevo.Uuid,
                            IsDeleted = nuevo.IsDeleted ? 1 : 0,
                            nuevo.FechaModificacion
                        });

                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Ubicación '{nuevo.Nombre}' INSERTADA (Id local generado por SQLite)");
                }
                else if (nuevo.FechaModificacion > existente.FechaModificacion
                         || nuevo.IsDeleted != existente.IsDeleted)
                {
                    // UPDATE sin tocar Id (local del PC)
                    existente.Nombre = nuevo.Nombre;
                    existente.Planta = nuevo.Planta;
                    existente.Tipo = nuevo.Tipo;
                    existente.IsDeleted = nuevo.IsDeleted;
                    existente.FechaModificacion = nuevo.FechaModificacion;
                    UpdateUbicacion(existente);

                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Ubicación '{nuevo.Nombre}' ACTUALIZADA por UUID");
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DATABASE] Error en UpsertUbicacion: {ex.Message}");
            }
        }

        public void InsertTipoUbicacion(string nombre) { using var db = GetConnection(); db.Execute("INSERT OR IGNORE INTO TiposUbicacion (Nombre) VALUES (@nombre)", new { nombre }); }
        #endregion

        #region 3. MÓDULO: MANTENIMIENTOS

        public List<Mantenimiento> GetMantenimientosCompletos()
        {
            string sql = @"SELECT 
        m.Id, 
        m.Uuid,
        date(m.Fecha) as Fecha, 
        m.FechaProgramada,
        m.UbicacionId, 
        m.Tipo, 
        m.Descripcion, 
        m.Estado, 
        m.Urgente, 
        m.Tecnico, 
        m.Categoria,
        m.RecordatorioId,
        m.IsDeleted,
        m.FechaModificacion,
        m.FinalizadoDesde,
         m.PausadoHasta,
        u.Nombre as NombreUbicacion 
       FROM Mantenimientos m 
       LEFT JOIN Ubicaciones u ON m.UbicacionId = u.Id 
       ORDER BY m.Fecha DESC";

            using var db = GetConnection();
            return db.Query<Mantenimiento>(sql).ToList();
        }

        public List<Mantenimiento> GetMantenimientosPendientes()
        {
            string sql = @"SELECT m.Id, m.Uuid, m.Fecha, m.FechaProgramada, m.UbicacionId, m.Tipo, m.Descripcion, 
              m.Estado, m.Urgente, m.Tecnico, m.Categoria, m.RecordatorioId, m.IsDeleted, m.FechaModificacion,
              m.FinalizadoDesde, m.PausadoHasta,
              u.Nombre as NombreUbicacion 
       FROM Mantenimientos m 
       JOIN Ubicaciones u ON m.UbicacionId = u.Id 
       WHERE m.Estado != 'Finalizado' AND m.IsDeleted = 0
         AND (m.PausadoHasta IS NULL OR m.PausadoHasta <= datetime('now', 'localtime'))
       ORDER BY m.Urgente DESC, m.FechaProgramada ASC";

            using var db = GetConnection();
            return db.Query<Mantenimiento>(sql).ToList();
        }

        public void AddMantenimiento(Mantenimiento m)
        {
            if (m == null) return;

            // 🆕 Validar que UbicacionId existe (si no, poner 0 para evitar FK failed)
            if (m.UbicacionId > 0)
            {
                using var dbCheck = GetConnection();
                var existe = dbCheck.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM Ubicaciones WHERE Id = @Id", new { Id = m.UbicacionId });
                if (existe == 0)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[ADD] UbicacionId {m.UbicacionId} no existe en PC → asignando 0");
                    m.UbicacionId = 0;
                }
            }

            // Comprobación anti-duplicado: verificar que no exista ya un registro con
            // el mismo UUID o con la misma Descripcion+UbicacionId+Fecha (registros sin UUID previo)
            var actuales = GetMantenimientosCompletos() ?? new List<Mantenimiento>();

            // 1. Si ya existe un registro con el mismo UUID, no insertar
            if (!string.IsNullOrWhiteSpace(m.Uuid) && actuales.Any(x => x.Uuid == m.Uuid))
            {
                RotatingFileLogger.Instance.Error($"[ADD] Bloqueado: ya existe UUID={m.Uuid}");
                return;
            }

            // 2. Si ya existe un registro con misma Descripcion+UbicacionId+Fecha (huérfanos sin UUID)
            bool yaExistePorContenido = actuales.Any(x =>
                string.Equals(x.Descripcion?.Trim(), m.Descripcion?.Trim(), StringComparison.OrdinalIgnoreCase)
                && x.UbicacionId == m.UbicacionId
                && x.Fecha.HasValue && m.Fecha.HasValue
                && x.Fecha.Value.Date == m.Fecha.Value.Date
                && !x.IsDeleted
            );

            if (yaExistePorContenido)
            {
                RotatingFileLogger.Instance.Error($"[ADD] Bloqueado duplicado por contenido: '{m.Descripcion}' Ubic={m.UbicacionId} Fecha={m.Fecha?.Date:dd/MM/yyyy}");
                return;
            }

            using var db = GetConnection();
            string sql = @"
               INSERT INTO Mantenimientos (
    Uuid, Fecha, FechaProgramada, FechaModificacion, 
    UbicacionId, Tipo, Categoria, Descripcion, 
    Tecnico, Estado, RecordatorioId, Urgente, IsDeleted, FinalizadoDesde, PausadoHasta
) VALUES (
    @Uuid, @Fecha, @FechaProgramada, @FechaModificacion, 
    @UbicacionId, @Tipo, @Categoria, @Descripcion, 
    @Tecnico, @Estado, @RecordatorioId, @Urgente, @IsDeleted, @FinalizadoDesde, @PausadoHasta
);";

            try
            {
                db.Execute(sql, m);
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[SQL-ERROR] Fallo al insertar mantenimiento {m.Uuid}: {ex.Message}");
            }
        }

        public void UpdateMantenimiento(Mantenimiento m)
        {
            if (m == null) return;
            using var db = GetConnection();

            string sql = @"
       UPDATE Mantenimientos SET 
    Fecha = @Fecha,
    FechaProgramada = @FechaProgramada,
    FechaModificacion = @FechaModificacion,
    UbicacionId = @UbicacionId,
    Tipo = @Tipo,
    Categoria = @Categoria,
    Descripcion = @Descripcion,
    Tecnico = @Tecnico,
    Estado = @Estado,
    RecordatorioId = @RecordatorioId,
    Urgente = @Urgente,
    IsDeleted = @IsDeleted,
    FinalizadoDesde = @FinalizadoDesde,
  PausadoHasta = @PausadoHasta
WHERE Id = @Id";

            try
            {
                db.Execute(sql, m);
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[SQL-ERROR] Fallo al actualizar mantenimiento {m.Uuid}: {ex.Message}");
            }
        }
        public void AddMantenimientoConId(Mantenimiento m)
        {
            m.FechaModificacion = DateTime.Now;
            using var db = GetConnection();
            string sql = @"INSERT INTO Mantenimientos 
    (Id, Uuid, UbicacionId, Descripcion, Fecha, FechaProgramada, Tecnico, Urgente, Estado, Tipo, Categoria, RecordatorioId, IsDeleted, FechaModificacion, FinalizadoDesde, PausadoHasta) 
    VALUES (@Id, @Uuid, @UbicacionId, @Descripcion, @Fecha, @FechaProgramada, @Tecnico, @Urgente, @Estado, @Tipo, @Categoria, @RecordatorioId, @IsDeleted, @FechaModificacion, @FinalizadoDesde, @PausadoHasta)";
            // 🆕 DB-3: faltaba ejecutar el INSERT (método muerto anteriormente)
            db.Execute(sql, m);
        }

        public void UpsertMantenimiento(Mantenimiento nuevo)
        {
            if (nuevo == null) return;
            using var db = GetConnection();
            try
            {
                // ── BÚSQUEDA 1: por UUID ────────────────────────────────────────
                var existente = db.QueryFirstOrDefault<Mantenimiento>(
                    "SELECT * FROM Mantenimientos WHERE Uuid = @Uuid", new { nuevo.Uuid });

                // 🛡️ ESCUDO 1: PC tombstone + móvil vivo → NO resucitar
                if (existente != null && existente.IsDeleted && !nuevo.IsDeleted)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Mantenimiento '{nuevo.Descripcion}' protegido por UUID");
                    return;
                }

                // ── BÚSQUEDA 2: por clave secundaria SIN filtrar IsDeleted ──────
                if (existente == null && !string.IsNullOrWhiteSpace(nuevo.Descripcion))
                {
                    existente = db.QueryFirstOrDefault<Mantenimiento>(@"
                SELECT * FROM Mantenimientos
                WHERE LOWER(TRIM(Descripcion)) = LOWER(TRIM(@Descripcion))
                  AND UbicacionId = @UbicacionId
                  AND date(Fecha) = date(@Fecha)
                LIMIT 1",
                        new { nuevo.Descripcion, nuevo.UbicacionId, Fecha = nuevo.Fecha?.ToString("yyyy-MM-dd") });

                    if (existente != null)
                    {
                        // ─── CASO A: PC tombstone + móvil vivo → adoptar UUID, no resucitar ───
                        if (existente.IsDeleted && !nuevo.IsDeleted)
                        {
                            if (existente.Uuid != nuevo.Uuid)
                            {
                                db.Execute("UPDATE Mantenimientos SET Uuid = @uuid WHERE Id = @id",
                                    new { uuid = nuevo.Uuid, id = existente.Id });
                            }
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Tombstone Mantenimiento '{nuevo.Descripcion}' adoptó UUID del móvil. No se resucita.");
                            return;
                        }

                        // ─── CASO B: PC activo + móvil manda BORRAR → APLICAR BORRADO ───
                        if (!existente.IsDeleted && nuevo.IsDeleted)
                        {
                            existente.Uuid = nuevo.Uuid;
                            existente.IsDeleted = true;
                            existente.FechaModificacion = nuevo.FechaModificacion;
                            UpdateMantenimiento(existente);   // ✅ SIN "db."
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Mantenimiento '{nuevo.Descripcion}' ELIMINADO desde el móvil");
                            return;
                        }

                        // ─── CASO C: huérfano → adoptar UUID del móvil ───
                        if (existente.Uuid != nuevo.Uuid)
                        {
                            db.Execute("UPDATE Mantenimientos SET Uuid = @uuid, FechaModificacion = @fm WHERE Id = @id",
                                new { uuid = nuevo.Uuid, fm = nuevo.FechaModificacion, id = existente.Id });
                        }
                        return;
                    }
                }
                // 🆕 Si la tarea llega finalizada sin especificar desde dónde, se asume móvil
                if (string.Equals(nuevo.Estado, "Finalizado", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrEmpty(nuevo.FinalizadoDesde))
                {
                    nuevo.FinalizadoDesde = "Movil";
                }

                // ── INSERT/UPDATE FINAL ─────────────────────────────────────────
                if (existente == null)
                {
                    AddMantenimiento(nuevo);
                }
                else if (nuevo.FechaModificacion > existente.FechaModificacion
                         || nuevo.IsDeleted != existente.IsDeleted)
                {
                    nuevo.Id = existente.Id;
                    UpdateMantenimiento(nuevo);   // ✅ SIN "db."
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DATABASE] Error en UpsertMantenimiento: {ex.Message}");
            }
        }
        public void DeleteMantenimientoCompleto(int id)
        {
            using var db = GetConnection();
            db.Open();
            using var transaction = db.BeginTransaction();
            try
            {
                var desc = db.ExecuteScalar<string>("SELECT Descripcion FROM Mantenimientos WHERE Id = @id", new { id }, transaction);
                if (!string.IsNullOrEmpty(desc)) db.Execute("DELETE FROM Historial WHERE Detalle LIKE @mencion", new { mencion = "%" + desc + "%" }, transaction);
                db.Execute("UPDATE Mantenimientos SET IsDeleted = 1, FechaModificacion = @fecha WHERE Id = @id", new { id, fecha = DateTime.Now }, transaction);
                transaction.Commit();
            }
            catch { transaction.Rollback(); throw; }
        }

        public void DeleteMantenimientoByRecordatorioId(int recordatorioId)
        {
            using var db = GetConnection();
            db.Execute("UPDATE Mantenimientos SET IsDeleted = 1, FechaModificacion = @fecha WHERE RecordatorioId = @id AND Estado != 'Finalizado'", new { id = recordatorioId, fecha = DateTime.Now });
        }

        public void FinalizarMantenimiento(Mantenimiento m, List<RepuestoUsado> repuestos)
        {
            using var db = GetConnection();
            db.Open();
            using var transaction = db.BeginTransaction();
            try
            {
                db.Execute(
     "UPDATE Mantenimientos SET Estado = 'Finalizado', FinalizadoDesde = 'PC' WHERE Id = @Id",
     m, transaction);
                if (repuestos != null)
                {
                    foreach (var r in repuestos)
                    {
                        r.MantenimientoId = m.Id;
                        db.Execute("INSERT INTO RepuestosUsados (MantenimientoId, RepuestoId, Cantidad) VALUES (@MantenimientoId, @RepuestoId, @Cantidad)", r, transaction);
                        var item = db.QueryFirstOrDefault<Repuesto>("SELECT * FROM Repuestos WHERE Id = @RepuestoId", new { r.RepuestoId }, transaction);
                        if (item != null) db.Execute("UPDATE Repuestos SET Stock = @nuevo WHERE Id = @Id", new { nuevo = Math.Max(0, item.Stock - r.Cantidad), Id = item.Id }, transaction);
                    }
                }
                transaction.Commit();
            }
            catch { transaction.Rollback(); throw; }
        }

        public DataTable GetDetalleMantenimientoUbicacion(int ubicacionId, DateTime? inicio = null, DateTime? fin = null)
        {
            string sql = @"
        SELECT 
            strftime('%d/%m/%Y', Fecha) AS [FECHA], 
            Descripcion AS [TAREA], 
            Tecnico AS [TÉCNICO], 
            Tipo AS [TIPO],
            CASE WHEN Urgente = 1 THEN 'SÍ' ELSE 'NO' END as [URGENTE],
            Estado AS [ESTADO]
        FROM Mantenimientos 
        WHERE UbicacionId = @id";

            if (inicio.HasValue && fin.HasValue)
            {
                sql += " AND date(Fecha) BETWEEN @inicio AND @fin";
            }

            sql += " ORDER BY Fecha DESC";

            using var connection = GetConnection();
            var reader = connection.ExecuteReader(sql, new
            {
                id = ubicacionId,
                inicio = inicio?.ToString("yyyy-MM-dd"),
                fin = fin?.ToString("yyyy-MM-dd")
            });

            var dt = new DataTable();
            dt.Load(reader);
            return dt;
        }

        public void RegistrarBorrado(string syncId, string entidad)
        {
            using var db = GetConnection();
            db.Execute("INSERT OR REPLACE INTO Borrados (SyncId, Entidad, FechaBorrado) VALUES (@syncId, @entidad, @fecha)",
                new { syncId, entidad, fecha = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") });
        }

        public List<(string SyncId, string Entidad, DateTime FechaBorrado)> GetBorrados(string entidad)
        {
            using var db = GetConnection();
            return db.Query<(string, string, string)>("SELECT SyncId, Entidad, FechaBorrado FROM Borrados WHERE Entidad = @entidad", new { entidad })
                     .Select(x => (x.Item1, x.Item2, DateTime.Parse(x.Item3))).ToList();
        }

        public void LimpiarBorradosAntiguos(int dias = 30)
        {
            using var db = GetConnection();
            var fechaLimite = DateTime.Now.AddDays(-dias).ToString("yyyy-MM-dd HH:mm:ss");
            db.Execute("DELETE FROM Borrados WHERE FechaBorrado < @fechaLimite", new { fechaLimite });
        }

        /// <summary>
        /// Obtiene mantenimientos filtrados directamente en SQLite (sin cargar RAM).
        /// </summary>
        public List<Mantenimiento> GetMantenimientosFiltrados(DateTime? inicio, DateTime? fin, int? ubicacionId = null)
        {
            string sql = @"SELECT m.Id, m.Uuid, date(m.Fecha) as Fecha, m.FechaProgramada, m.UbicacionId,
            m.Tipo, m.Descripcion, m.Estado, m.Urgente, m.Tecnico, m.Categoria,
            m.RecordatorioId, m.IsDeleted, m.FechaModificacion,
            m.FinalizadoDesde,
            u.Nombre as NombreUbicacion
        FROM Mantenimientos m
        LEFT JOIN Ubicaciones u ON m.UbicacionId = u.Id
        WHERE m.IsDeleted = 0";

            if (inicio.HasValue)
                sql += " AND date(m.Fecha) >= @inicio";

            if (fin.HasValue)
                sql += " AND date(m.Fecha) <= @fin";

            if (ubicacionId.HasValue && ubicacionId.Value > 0)
                sql += " AND m.UbicacionId = @ubicacionId";

            sql += " ORDER BY m.Fecha DESC";

            using var db = GetConnection();
            return db.Query<Mantenimiento>(sql, new
            {
                inicio = inicio?.ToString("yyyy-MM-dd"),
                fin = fin?.ToString("yyyy-MM-dd"),
                ubicacionId
            }).ToList();
        }
        /// <summary>
        /// Obtiene los repuestos usados en un mantenimiento concreto,
        /// incluyendo el nombre y código del repuesto (JOIN con Repuestos).
        /// </summary>
        public List<RepuestoUsadoDetalle> GetRepuestosUsadosDeMantenimiento(int mantenimientoId)
        {
            try
            {
                using var db = GetConnection();
                return db.Query<RepuestoUsadoDetalle>(@"
            SELECT 
                ru.Id,
                ru.MantenimientoId,
                ru.RepuestoId,
                ru.Cantidad,
                COALESCE(r.Nombre, '') AS Nombre,
                COALESCE(r.Codigo, '') AS Codigo
            FROM RepuestosUsados ru
            LEFT JOIN Repuestos r ON r.Id = ru.RepuestoId
            WHERE ru.MantenimientoId = @mantenimientoId
            ORDER BY r.Nombre",
                    new { mantenimientoId }).ToList();
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DB] Error GetRepuestosUsadosDeMantenimiento: {ex.Message}");
                return new List<RepuestoUsadoDetalle>();
            }
        }

        /// <summary>
        /// Pausa una tarea hasta una fecha/hora concreta.
        /// </summary>
        public void PausarTarea(int id, DateTime hasta)
        {
            using var db = GetConnection();
            db.Execute(@"
                UPDATE Mantenimientos 
                SET PausadoHasta = @hasta, FechaModificacion = @fm 
                WHERE Id = @id",
                new
                {
                    id,
                    hasta = hasta.ToString("o"),
                    fm = DateTime.Now.ToString("o")
                });
            RotatingFileLogger.Instance.Info(
                $"[TAREA] Tarea {id} pausada hasta {hasta:dd/MM/yyyy HH:mm}");
        }

        /// <summary>
        /// Reanuda una tarea pausada (le quita el PausadoHasta).
        /// </summary>
        public void ReanudarTarea(int id)
        {
            using var db = GetConnection();
            db.Execute(@"
                UPDATE Mantenimientos 
                SET PausadoHasta = NULL, FechaModificacion = @fm 
                WHERE Id = @id",
                new { id, fm = DateTime.Now.ToString("o") });
            RotatingFileLogger.Instance.Info($"[TAREA] Tarea {id} reanudada");
        }

        /// <summary>
        /// Devuelve las tareas que están pausadas en este momento.
        /// </summary>
        public List<Mantenimiento> GetTareasPausadas()
        {
            string sql = @"SELECT m.*, u.Nombre as NombreUbicacion
                           FROM Mantenimientos m
                           LEFT JOIN Ubicaciones u ON m.UbicacionId = u.Id
                           WHERE m.IsDeleted = 0
                             AND m.Estado != 'Finalizado'
                             AND m.PausadoHasta IS NOT NULL
                             AND m.PausadoHasta > datetime('now', 'localtime')
                           ORDER BY m.PausadoHasta ASC";
            using var db = GetConnection();
            return db.Query<Mantenimiento>(sql).ToList();
        }


        #endregion

        #region 4. MÓDULO: REPUESTOS

        public List<Repuesto> GetRepuestos()
        {
            // ✅ CORRECCIÓN: Filtra para que el DataGrid del PC no cargue registros fantasmas eliminados
            using var db = GetConnection();
            return db.Query<Repuesto>("SELECT * FROM Repuestos WHERE IsDeleted = 0 ORDER BY Nombre").ToList();
        }

        // 🆕 Devuelve TODOS los repuestos (vivos + tombstones).
        //    Uso exclusivo para lógica de resucitar / sync.
        public List<Repuesto> GetRepuestosIncluyendoBorrados()
        {
            using var db = GetConnection();
            return db.Query<Repuesto>("SELECT * FROM Repuestos").ToList();
        }


        public void AddRepuesto(Repuesto r)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO Repuestos (Codigo, Nombre, Stock, Minimo, Uuid, IsDeleted, FechaModificacion) VALUES (@Codigo, @Nombre, @Stock, @Minimo, @Uuid, @IsDeleted, @FechaModificacion)", r);
        }

        public void AddRepuestoConId(Repuesto r)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO Repuestos (Id, Codigo, Nombre, Stock, Minimo, Uuid, IsDeleted, FechaModificacion) VALUES (@Id, @Codigo, @Nombre, @Stock, @Minimo, @Uuid, @IsDeleted, @FechaModificacion)", r);
        }

        public void UpdateRepuesto(Repuesto r)
        {
            using var db = GetConnection();
            db.Execute(@"UPDATE Repuestos SET 
                    Codigo=@Codigo, 
                    Nombre=@Nombre, 
                    Stock=@Stock, 
                    Minimo=@Minimo, 
                    Uuid=@Uuid, 
                    IsDeleted=@IsDeleted, 
                    FechaModificacion=@FechaModificacion 
                 WHERE Id=@Id", r);
        }

        public void UpsertRepuesto(Repuesto nuevo)
        {
            if (nuevo == null) return;
            using var db = GetConnection();
            try
            {
                // ── BÚSQUEDA 1: por UUID ────────────────────────────────────────
                var existente = db.QueryFirstOrDefault<Repuesto>(
                    "SELECT * FROM Repuestos WHERE Uuid = @Uuid", new { nuevo.Uuid });

                // 🛡️ ESCUDO 1: PC tombstone + móvil vivo → NO resucitar
                if (existente != null && existente.IsDeleted && !nuevo.IsDeleted)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Repuesto '{nuevo.Codigo}' protegido por UUID (tombstone en PC)");
                    return;
                }

                // ── BÚSQUEDA 2: por Código (SIN filtrar IsDeleted para incluir tombstones) ──
                if (existente == null && !string.IsNullOrWhiteSpace(nuevo.Codigo))
                {
                    existente = db.QueryFirstOrDefault<Repuesto>(@"
                SELECT * FROM Repuestos
                WHERE LOWER(TRIM(Codigo)) = LOWER(TRIM(@Codigo))
                LIMIT 1",
                        new { nuevo.Codigo });

                    if (existente != null)
                    {
                        // ─── CASO A: PC tombstone + móvil vivo → RESUCITAR con los datos del móvil ───
                        if (existente.IsDeleted && !nuevo.IsDeleted)
                        {
                            existente.Uuid = nuevo.Uuid;
                            existente.Codigo = nuevo.Codigo;
                            existente.Nombre = !string.IsNullOrWhiteSpace(nuevo.Nombre) ? nuevo.Nombre : existente.Nombre;
                            existente.Stock = nuevo.Stock;
                            existente.Minimo = nuevo.Minimo;
                            existente.IsDeleted = false;
                            existente.FechaModificacion = nuevo.FechaModificacion;

                            db.Execute(@"UPDATE Repuestos SET 
                    Uuid = @Uuid, 
                    Codigo = @Codigo, 
                    Nombre = @Nombre, 
                    Stock = @Stock, 
                    Minimo = @Minimo, 
                    IsDeleted = 0, 
                    FechaModificacion = @FechaModificacion
                 WHERE Id = @Id", existente);

                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Repuesto '{nuevo.Codigo}' RESUCITADO desde el móvil (stock {nuevo.Stock}).");
                            return;
                        }

                        // ─── CASO B: PC activo + móvil manda BORRAR → APLICAR BORRADO ───
                        if (!existente.IsDeleted && nuevo.IsDeleted)
                        {
                            existente.Uuid = nuevo.Uuid;
                            existente.IsDeleted = true;
                            existente.FechaModificacion = nuevo.FechaModificacion;
                            UpdateRepuesto(existente);

                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Repuesto '{nuevo.Codigo}' ELIMINADO desde el móvil (unificado por código)");
                            return;
                        }

                        // ─── CASO C: huérfano (ambos activos, UUID distinto) → adoptar UUID del móvil ───
                        if (existente.Uuid != nuevo.Uuid)
                        {
                            db.Execute("UPDATE Repuestos SET Uuid = @uuid WHERE Id = @id",
                                new { uuid = nuevo.Uuid, id = existente.Id });

                            existente.Uuid = nuevo.Uuid;

                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Repuesto huérfano '{nuevo.Codigo}' unificado con UUID del móvil.");
                        }

                        // 🆕 SIN return → caemos al bloque final para actualizar Stock/Minimo
                        //    si la fecha del móvil es más reciente.
                    }
                }

                // ── INSERCIÓN / ACTUALIZACIÓN FINAL ─────────────────────────────
                if (existente == null)
                {
                    AddRepuesto(nuevo);
                }
                else if (nuevo.FechaModificacion > existente.FechaModificacion
                         || nuevo.IsDeleted != existente.IsDeleted)
                {
                    nuevo.Id = existente.Id;
                    UpdateRepuesto(nuevo);
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"Error en UpsertRepuesto: {ex.Message}");
            }
        }


        public void DeleteRepuesto(int id)
        {
            using var db = GetConnection();
            db.Execute("UPDATE Repuestos SET IsDeleted = 1, FechaModificacion = @fecha WHERE Id = @id", new { id, fecha = DateTime.Now });
        }
        #endregion

        #region 5. MÓDULO: RECORDATORIOS

        public List<Recordatorio> GetRecordatorios()
        {
            using var db = GetConnection();
            return db.Query<Recordatorio>("SELECT r.*, u.Nombre as NombreUbicacion FROM Recordatorios r LEFT JOIN Ubicaciones u ON r.UbicacionId = u.Id").ToList();
        }

        public int AddRecordatorio(Recordatorio r)
        {
            // 🆕 Validar que UbicacionId existe (si no, poner 0 para evitar FK failed)
            if (r.UbicacionId > 0)
            {
                using var dbCheck = GetConnection();
                var existe = dbCheck.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM Ubicaciones WHERE Id = @Id", new { Id = r.UbicacionId });
                if (existe == 0)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[ADD] UbicacionId {r.UbicacionId} no existe en PC → asignando 0");
                    r.UbicacionId = 0;
                }
            }

            using var db = GetConnection();
            return db.ExecuteScalar<int>(@"
        INSERT INTO Recordatorios 
            (Fecha, UbicacionId, Tipo, Periodicidad, Descripcion, 
             Uuid, Activo, PausadoHasta, IsDeleted, FechaModificacion) 
        VALUES 
            (@Fecha, @UbicacionId, @Tipo, @Periodicidad, @Descripcion, 
             @Uuid, @Activo, @PausadoHasta, @IsDeleted, @FechaModificacion); 
        SELECT last_insert_rowid();",
                new
                {
                    r.Fecha,
                    r.UbicacionId,
                    r.Tipo,
                    r.Periodicidad,
                    r.Descripcion,
                    r.Uuid,
                    Activo = r.Activo ? 1 : 0,
                    r.PausadoHasta,
                    IsDeleted = r.IsDeleted ? 1 : 0,
                    r.FechaModificacion
                });
        }

        public void AddRecordatorioConId(Recordatorio r)
        {
            // 🆕 Validar que UbicacionId existe (si no, poner 0 para evitar FK failed)
            if (r.UbicacionId > 0)
            {
                using var dbCheck = GetConnection();
                var existe = dbCheck.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM Ubicaciones WHERE Id = @Id", new { Id = r.UbicacionId });
                if (existe == 0)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[ADD] UbicacionId {r.UbicacionId} no existe en PC → asignando 0");
                    r.UbicacionId = 0;
                }
            }

            using var db = GetConnection();
            string sql = @"INSERT INTO Recordatorios 
    (Id, Uuid, Fecha, UbicacionId, Tipo, Periodicidad, Descripcion, 
     Activo, PausadoHasta, IsDeleted, FechaModificacion) 
    VALUES 
    (@Id, @Uuid, @Fecha, @UbicacionId, @Tipo, @Periodicidad, @Descripcion, 
     @Activo, @PausadoHasta, @IsDeleted, @FechaModificacion)";
            db.Execute(sql, new
            {
                r.Id,
                r.Uuid,
                r.Fecha,
                r.UbicacionId,
                r.Tipo,
                r.Periodicidad,
                r.Descripcion,
                Activo = r.Activo ? 1 : 0,
                r.PausadoHasta,
                IsDeleted = r.IsDeleted ? 1 : 0,
                r.FechaModificacion
            });
        }

        public bool UpdateRecordatorio(Recordatorio r)
        {
            using var db = GetConnection();
            string sql = @"UPDATE Recordatorios SET 
        Uuid = @Uuid,
        Fecha = @Fecha,
        UbicacionId = @UbicacionId,
        Tipo = @Tipo,
        Periodicidad = @Periodicidad,
        Descripcion = @Descripcion,
        Activo = @Activo,
        PausadoHasta = @PausadoHasta,
        IsDeleted = @IsDeleted,
        FechaModificacion = @FechaModificacion
        WHERE Id = @Id";
            return db.Execute(sql, r) > 0;
        }

        public void UpsertRecordatorio(Recordatorio nuevo)
        {
            if (nuevo == null) return;
            using var db = GetConnection();
            try
            {
                // ── BÚSQUEDA 1: por UUID ────────────────────────────────────────
                var existente = db.QueryFirstOrDefault<Recordatorio>(
                    "SELECT * FROM Recordatorios WHERE Uuid = @Uuid", new { nuevo.Uuid });

                // 🛡️ ESCUDO 1: PC tombstone + móvil vivo → NO resucitar
                if (existente != null && existente.IsDeleted && !nuevo.IsDeleted)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Recordatorio '{nuevo.Descripcion}' protegido por UUID");
                    return;
                }

                // ── BÚSQUEDA 2: por clave secundaria SIN filtrar IsDeleted ──────
                if (existente == null && !string.IsNullOrWhiteSpace(nuevo.Descripcion))
                {
                    existente = db.QueryFirstOrDefault<Recordatorio>(@"
                SELECT * FROM Recordatorios
                WHERE LOWER(TRIM(Descripcion)) = LOWER(TRIM(@Descripcion))
                  AND UbicacionId = @UbicacionId
                LIMIT 1",
                        new { nuevo.Descripcion, nuevo.UbicacionId });

                    if (existente != null)
                    {
                        // ─── CASO A: PC tombstone + móvil vivo → adoptar UUID, no resucitar ───
                        if (existente.IsDeleted && !nuevo.IsDeleted)
                        {
                            if (existente.Uuid != nuevo.Uuid)
                            {
                                db.Execute("UPDATE Recordatorios SET Uuid = @uuid WHERE Id = @id",
                                    new { uuid = nuevo.Uuid, id = existente.Id });
                            }
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Tombstone Recordatorio '{nuevo.Descripcion}' adoptó UUID del móvil. No se resucita.");
                            return;
                        }

                        // ─── CASO B: PC activo + móvil manda BORRAR → APLICAR BORRADO ───
                        if (!existente.IsDeleted && nuevo.IsDeleted)
                        {
                            existente.Uuid = nuevo.Uuid;
                            existente.IsDeleted = true;
                            existente.FechaModificacion = nuevo.FechaModificacion;
                            UpdateRecordatorio(existente);   // ✅ SIN "db."
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Recordatorio '{nuevo.Descripcion}' ELIMINADO desde el móvil");
                            return;
                        }

                        // ─── CASO C: huérfano → adoptar UUID del móvil ───
                        if (existente.Uuid != nuevo.Uuid)
                        {
                            db.Execute("UPDATE Recordatorios SET Uuid = @uuid, FechaModificacion = @fm WHERE Id = @id",
                                new { uuid = nuevo.Uuid, fm = nuevo.FechaModificacion, id = existente.Id });
                        }
                        return;
                    }
                }

                // ── INSERT/UPDATE FINAL ─────────────────────────────────────────
                if (existente == null)
                {
                    AddRecordatorio(nuevo);   // ✅ Ahora sí guarda PausadoHasta
                }
                else if (nuevo.FechaModificacion > existente.FechaModificacion
                         || nuevo.IsDeleted != existente.IsDeleted)
                {
                    nuevo.Id = existente.Id;
                    UpdateRecordatorio(nuevo);
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DATABASE] Error en UpsertRecordatorio: {ex.Message}");
            }
        }
        public bool DeleteRecordatorio(int id)
        {
            using var db = GetConnection();
            return db.Execute("UPDATE Recordatorios SET IsDeleted = 1, FechaModificacion = @fecha WHERE Id = @id", new { id, fecha = DateTime.Now }) > 0;
        }
        #endregion

        #region 6. MÓDULO: USUARIOS Y LOGS

        /// <summary>
        /// ¿Hay algún usuario en la BD? Usado para detectar el primer arranque.
        /// </summary>
        public bool ExisteAlgunUsuario()
        {
            using var db = GetConnection();
            return db.ExecuteScalar<int>("SELECT COUNT(*) FROM Usuarios WHERE IsDeleted = 0") > 0;
        }

        /// <summary>
        /// Login con verificación BCrypt.
        /// </summary>
        public Usuario? Login(string username, string password)
        {
            using var db = GetConnection();
            var user = db.QueryFirstOrDefault<Usuario>(
                "SELECT * FROM Usuarios WHERE Username = @username AND IsDeleted = 0 AND Activo = 1",
                new { username });

            if (user == null) return null;

            try
            {
                if (BCrypt.Net.BCrypt.Verify(password, user.Password))
                    return user;
            }
            catch
            {
                // Hash inválido o contraseña corrupta → login fallido
            }

            return null;
        }

        public IEnumerable<Usuario> GetUsuarios()
        {
            using var db = GetConnection();
            return db.Query<Usuario>(@"
        SELECT Id,
               COALESCE(Uuid, '') AS Uuid,
               COALESCE(Username, '') AS Username,
               COALESCE(Password, '') AS Password,
               COALESCE(Rol, 'Tecnico') AS Rol,
               COALESCE(Activo, 1) AS Activo,
               COALESCE(DebeCambiarPassword, 0) AS DebeCambiarPassword,
               COALESCE(IsDeleted, 0) AS IsDeleted,
               COALESCE(FechaModificacion, datetime('now')) AS FechaModificacion
        FROM Usuarios
        WHERE IsDeleted = 0
        ORDER BY Username").ToList();
        }

        /// <summary>
        /// Registra un usuario nuevo hasheando la contraseña.
        /// </summary>
        public bool RegistrarUsuario(Usuario nuevo, string passwordPlano)
        {
            if (nuevo == null || string.IsNullOrWhiteSpace(passwordPlano)) return false;

            try
            {
                nuevo.Uuid = string.IsNullOrWhiteSpace(nuevo.Uuid) ? Guid.NewGuid().ToString() : nuevo.Uuid;
                nuevo.Password = BCrypt.Net.BCrypt.HashPassword(passwordPlano);
                nuevo.FechaModificacion = DateTime.Now;

                using var db = GetConnection();
                return db.Execute(@"
            INSERT INTO Usuarios (Uuid, Username, Password, Rol, Activo, DebeCambiarPassword, IsDeleted, FechaModificacion)
            VALUES (@Uuid, @Username, @Password, @Rol, @Activo, @DebeCambiarPassword, @IsDeleted, @FechaModificacion)",
                    new
                    {
                        nuevo.Uuid,
                        nuevo.Username,
                        nuevo.Password,
                        nuevo.Rol,
                        Activo = nuevo.Activo ? 1 : 0,
                        DebeCambiarPassword = nuevo.DebeCambiarPassword ? 1 : 0,
                        IsDeleted = 0,
                        FechaModificacion = nuevo.FechaModificacion.ToString("O")
                    }) > 0;
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DB] Error RegistrarUsuario: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Actualiza datos del usuario (nombre, rol, activo). NO toca la contraseña.
        /// </summary>
        public bool ActualizarUsuario(Usuario u)
        {
            using var db = GetConnection();
            return db.Execute(@"
        UPDATE Usuarios SET
            Username = @Username,
            Rol = @Rol,
            Activo = @Activo,
            FechaModificacion = @FechaModificacion
        WHERE Id = @Id",
                new
                {
                    u.Username,
                    u.Rol,
                    Activo = u.Activo ? 1 : 0,
                    FechaModificacion = DateTime.Now.ToString("O"),
                    u.Id
                }) > 0;
        }

        /// <summary>
        /// Cambia la contraseña hasheándola. Usado por el propio usuario o por el admin.
        /// </summary>
        public bool UpdatePassword(string nombreUsuario, string nuevaPassword)
        {
            if (string.IsNullOrWhiteSpace(nuevaPassword)) return false;

            try
            {
                var hash = BCrypt.Net.BCrypt.HashPassword(nuevaPassword);
                using var db = GetConnection();
                return db.Execute(@"
            UPDATE Usuarios SET
                Password = @hash,
                DebeCambiarPassword = 0,
                FechaModificacion = @fm
            WHERE Username = @nombreUsuario",
                    new { hash, fm = DateTime.Now.ToString("O"), nombreUsuario }) > 0;
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DB] Error UpdatePassword: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Soft delete: el usuario sigue en BD pero no puede entrar ni aparecer en listas.
        /// </summary>
        public bool EliminarUsuario(int id)
        {
            using var db = GetConnection();
            return db.Execute(@"
        UPDATE Usuarios SET IsDeleted = 1, FechaModificacion = @fm
        WHERE Id = @id",
                new { id, fm = DateTime.Now.ToString("O") }) > 0;
        }

        /// <summary>
        /// Reactiva un usuario previamente desactivado.
        /// </summary>
        public bool ReactivarUsuario(int id)
        {
            using var db = GetConnection();
            return db.Execute(@"
        UPDATE Usuarios SET IsDeleted = 0, Activo = 1, FechaModificacion = @fm
        WHERE Id = @id",
                new { id, fm = DateTime.Now.ToString("O") }) > 0;
        }

        public void RegistrarLog(string accion, string entidad, string detalle)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO Historial (FechaHora, Accion, Entidad, Detalle) VALUES (datetime('now', 'localtime'), @accion, @entidad, @detalle)",
                new { accion, entidad, detalle });
        }

        public List<Historial> GetUltimasActividades(int limite)
        {
            using var db = GetConnection();
            return db.Query<Historial>("SELECT * FROM Historial ORDER BY Id DESC LIMIT @limite", new { limite }).ToList();
        }

        /// <summary>
        /// Cuenta cuántos administradores activos y no borrados hay.
        /// Sirve para proteger al "último admin" y no quedarnos fuera del sistema.
        /// </summary>
        public int ContarAdminsActivos()
        {
            using var db = GetConnection();
            return db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM Usuarios WHERE Rol = 'Administrador' AND Activo = 1 AND IsDeleted = 0");
        }

        #endregion

        #region MÓDULO: CONFIGURACIÓN (KEY-VALUE)

        /// <summary>
        /// Obtiene un valor de configuración como string.
        /// Devuelve null si no existe.
        /// </summary>
        public string? GetConfig(string clave)
        {
            using var db = GetConnection();
            return db.QueryFirstOrDefault<string>(
                "SELECT Valor FROM Configuracion WHERE Clave = @clave",
                new { clave });
        }

        /// <summary>
        /// Guarda un valor de configuración (string).
        /// Si existe, lo actualiza. Si no, lo inserta.
        /// </summary>
        public void SetConfig(string clave, string valor)
        {
            using var db = GetConnection();
            db.Execute(@"
                INSERT INTO Configuracion (Clave, Valor) VALUES (@clave, @valor)
                ON CONFLICT(Clave) DO UPDATE SET Valor = excluded.Valor",
                new { clave, valor });
        }

        /// <summary>
        /// Obtiene un valor de configuración con tipo específico.
        /// </summary>
        public T GetConfig<T>(string clave, T defaultValue)
        {
            try
            {
                var raw = GetConfig(clave);
                if (string.IsNullOrWhiteSpace(raw)) return defaultValue;

                var type = typeof(T);

                if (type == typeof(bool))
                    return (T)(object)bool.Parse(raw);

                if (type == typeof(int))
                    return (T)(object)int.Parse(raw);

                if (type == typeof(double))
                    return (T)(object)double.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

                if (type == typeof(string))
                    return (T)(object)raw;

                if (type == typeof(TimeSpan))
                    return (T)(object)TimeSpan.Parse(raw);

                return defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        /// <summary>
        /// Guarda un valor de configuración con tipo específico.
        /// </summary>
        public void SetConfig<T>(string clave, T valor)
        {
            SetConfig(clave, valor?.ToString() ?? "");
        }

        #endregion


        #region 7. ESTADÍSTICAS E ErrorRMES

        public int GetCount(string tabla, string condicion = "")
        {
            string query = $"SELECT COUNT(*) FROM {tabla} " + (string.IsNullOrEmpty(condicion) ? "" : $"WHERE {condicion}");
            using var db = GetConnection();
            return db.ExecuteScalar<int>(query);
        }

        public DataTable GetErrorrmeUbicaciones() => ExecuteQuery("SELECT U.Nombre as Ubicación, COUNT(M.Id) as [Total Tareas], MAX(M.Fecha) as [Última Tarea] FROM Ubicaciones U LEFT JOIN Mantenimientos M ON U.Id = M.UbicacionId GROUP BY U.Nombre");
        public DataTable GetErrorrmeStock() => ExecuteQuery("SELECT Nombre, Stock as [Stock Actual], Minimo as [Stock Mínimo] FROM Repuestos WHERE Stock <= Minimo");

        public DataTable GetInformePreventivos(DateTime? inicio, DateTime? fin)
        {
            string sql = @"
        SELECT 
            strftime('%d/%m/%Y', M.Fecha) AS [FECHA],
            U.Nombre AS [UBICACIÓN],
            M.Tipo AS [TIPO],
            M.Descripcion AS [TAREA],
            M.Tecnico AS [TÉCNICO],
            M.Estado AS [ESTADO]
        FROM Mantenimientos M
        INNER JOIN Ubicaciones U ON M.UbicacionId = U.Id
        WHERE M.Tipo = 'Preventivo'";

            if (inicio.HasValue && fin.HasValue)
                sql += " AND date(M.Fecha) BETWEEN @inicio AND @fin";
            else if (inicio.HasValue)
                sql += " AND date(M.Fecha) >= @inicio";
            else if (fin.HasValue)
                sql += " AND date(M.Fecha) <= @fin";

            sql += " ORDER BY M.Fecha DESC";

            DataTable tabla = new DataTable();
            try
            {
                using var connection = GetConnection();
                using var command = (SqliteCommand)connection.CreateCommand();
                command.CommandText = sql;
                if (inicio.HasValue)
                    command.Parameters.AddWithValue("@inicio", inicio.Value.ToString("yyyy-MM-dd"));
                if (fin.HasValue)
                    command.Parameters.AddWithValue("@fin", fin.Value.ToString("yyyy-MM-dd"));
                using var reader = command.ExecuteReader();
                tabla.Load(reader);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("ERROR SQL GetInformePreventivos: " + ex.Message);
            }
            return tabla;
        }

        public DataTable GetInformeMantenimientos(DateTime? inicio, DateTime? fin, bool soloFinalizados)
        {
            string sql = @"
        SELECT 
            strftime('%d/%m/%Y', M.Fecha) AS [FECHA],
            COALESCE(U.Nombre, '(sin ubicación)') AS [UBICACIÓN],
            M.Tipo AS [TIPO],
            M.Descripcion AS [TAREA],
            M.Tecnico AS [TÉCNICO],
            CASE WHEN M.Urgente = 1 THEN 'SÍ' ELSE 'NO' END AS [URGENTE],
            M.Estado AS [ESTADO]
        FROM Mantenimientos M
        LEFT JOIN Ubicaciones U ON M.UbicacionId = U.Id
        WHERE M.IsDeleted = 0";

            if (inicio.HasValue && fin.HasValue)
                sql += " AND date(M.Fecha) BETWEEN @inicio AND @fin";
            else if (inicio.HasValue)
                sql += " AND date(M.Fecha) >= @inicio";
            else if (fin.HasValue)
                sql += " AND date(M.Fecha) <= @fin";

            if (soloFinalizados)
                sql += " AND M.Estado = 'Finalizado'";

            sql += " ORDER BY M.Fecha DESC";

            DataTable tabla = new DataTable();
            try
            {
                using var connection = GetConnection();
                using var command = (SqliteCommand)connection.CreateCommand();
                command.CommandText = sql;
                if (inicio.HasValue)
                    command.Parameters.AddWithValue("@inicio", inicio.Value.ToString("yyyy-MM-dd"));
                if (fin.HasValue)
                    command.Parameters.AddWithValue("@fin", fin.Value.ToString("yyyy-MM-dd"));
                using var reader = command.ExecuteReader();
                tabla.Load(reader);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("ERROR SQL GetInformeMantenimientos: " + ex.Message);
            }
            return tabla;
        }

        public DataTable GetInformeUbicaciones()
        {
            string sql = @"
        SELECT 
            U.Nombre AS [Ubicación], 
            COUNT(CASE WHEN M.IsDeleted = 0 THEN M.Id END) AS [Total Tareas], 
            COALESCE(MAX(CASE WHEN M.IsDeleted = 0 THEN M.Fecha END), '') AS [Última Tarea]
        FROM Ubicaciones U 
        LEFT JOIN Mantenimientos M ON U.Id = M.UbicacionId 
        WHERE U.IsDeleted = 0
        GROUP BY U.Id, U.Nombre
        ORDER BY U.Nombre";

            return ExecuteQuery(sql);
        }

        public DataTable GetInformeStock()
        {
            string sql = @"SELECT Nombre, Stock as [Stock Actual], Minimo as [Stock Mínimo] 
                   FROM Repuestos WHERE Stock <= Minimo";
            return ExecuteQuery(sql);
        }

        // Si GetInformePreventivos ya existe pero da error, verifica que sea public y que los parámetros coincidan
        #endregion

        #region 8. DATOS DE EJEMPLO

        //        public void InsertarDatosEjemplo()
        //        {
        //            using var connection = new SqliteConnection(_connectionString);
        //            connection.Open();

        //            string queryLimpieza = "DELETE FROM Mantenimientos; DELETE FROM Ubicaciones; DELETE FROM Repuestos; DELETE FROM Historial;";
        //            try { new SqliteCommand(queryLimpieza, connection).ExecuteNonQuery(); } catch { }

        //            using var transaction = connection.BeginTransaction();
        //            try
        //            {
        //                string[] ubiQueries = {
        //                    "INSERT INTO Ubicaciones (Nombre, Planta, Tipo) VALUES ('Cocina Central', 'Baja', 'Servicios')",
        //                    "INSERT INTO Ubicaciones (Nombre, Planta, Tipo) VALUES ('Habitación 101', '1', 'Habitación')",
        //                    "INSERT INTO Ubicaciones (Nombre, Planta, Tipo) VALUES ('Sala de Calderas', 'Sótano', 'Técnico')"
        //                };
        //                foreach (var q in ubiQueries) new SqliteCommand(q, connection, transaction).ExecuteNonQuery();

        //                string[] repQueries = {
        //                    "INSERT INTO Repuestos (Codigo, Nombre, Stock, Minimo) VALUES ('BOM01', 'Bombilla LED 10W', 50, 10)",
        //                    "INSERT INTO Repuestos (Codigo, Nombre, Stock, Minimo) VALUES ('FIL01', 'Filtro Aire HEPA', 2, 5)",
        //                    "INSERT INTO Repuestos (Codigo, Nombre, Stock, Minimo) VALUES ('JUN01', 'Junta Tórica 20mm', 100, 20)"
        //                };
        //                foreach (var q in repQueries) new SqliteCommand(q, connection, transaction).ExecuteNonQuery();

        //                string[] mantQueries = {
        //    "INSERT INTO Mantenimientos (UbicacionId, Descripcion, Fecha, FechaProgramada, Tecnico, Urgente, Estado, Tipo, Categoria, Uuid, FechaModificacion) " +
        //    "VALUES (1, 'Cambio de bombillas fundidas', '2026-05-10 10:00:00', '2026-05-10 10:00:00', 'Juan', 0, 'Finalizado', 'Correctivo', 'Electricidad', '" + Guid.NewGuid().ToString() + "', '" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "')",

        //    "INSERT INTO Mantenimientos (UbicacionId, Descripcion, Fecha, FechaProgramada, Tecnico, Urgente, Estado, Tipo, Categoria, Uuid, FechaModificacion) " +
        //    "VALUES (3, 'Fuga en purgador de caldera', '2026-05-12 09:00:00', '2026-05-12 09:00:00', 'Pedro', 1, 'Pendiente', 'Correctivo', 'Fontanería', '" + Guid.NewGuid().ToString() + "', '" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "')"
        //};
        //                foreach (var q in mantQueries) new SqliteCommand(q, connection, transaction).ExecuteNonQuery();

        //                string fechaAhora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        //                string[] logQueries = {
        //                    $"INSERT INTO Historial (Entidad, Accion, Detalle, FechaHora) VALUES ('Mantenimiento', 'Finalizado', 'Finalizado: Cambio de bombillas cocina', '{fechaAhora}')",
        //                    $"INSERT INTO Historial (Entidad, Accion, Detalle, FechaHora) VALUES ('Mantenimiento', 'Finalizado', 'Finalizado: Reparación de grifo - Material: 2 art.', '{fechaAhora}')",
        //                    $"INSERT INTO Historial (Entidad, Accion, Detalle, FechaHora) VALUES ('Repuestos', 'Stock', 'Stock: Quedan pocas unidades de Filtro Aire HEPA', '{fechaAhora}')"
        //                };
        //                foreach (var q in logQueries) new SqliteCommand(q, connection, transaction).ExecuteNonQuery();

        //                transaction.Commit();
        //            }
        //            catch (Exception ex)
        //            {
        //                transaction.Rollback();
        //                System.Diagnostics.Debug.WriteLine("CRÍTICO - Error en datos ejemplo: " + ex.Message);
        //            }
        //        }
        #endregion



        #region MÓDULO: CONTACTOS

        public List<Contactos> GetContactos()
        {
            // ✅ CORRECCIÓN: Oculta contactos borrados lógicamente en el PC
            using var db = GetConnection();
            return db.Query<Contactos>("SELECT * FROM Contactos WHERE IsDeleted = 0 ORDER BY Nombre").ToList();
        }

        public int InsertContacto(Contactos c)
        {
            if (string.IsNullOrWhiteSpace(c.Uuid))
                c.Uuid = Guid.NewGuid().ToString();

            using var conn = GetConnection();
            conn.Execute(@"
        INSERT INTO Contactos (Uuid, Nombre, Empresa, Telefono, Email, Notas, IsDeleted, FechaModificacion)
        VALUES (@Uuid, @Nombre, @Empresa, @Telefono, @Email, @Notas, @IsDeleted, @FechaModificacion)",
                c);

            return Convert.ToInt32(conn.ExecuteScalar("SELECT last_insert_rowid()"));
        }

        public void UpdateContacto(Contactos c)
        {
            using var db = GetConnection();
            db.Execute("UPDATE Contactos SET Nombre=@Nombre, Empresa=@Empresa, Telefono=@Telefono, Email=@Email, Notas=@Notas, Uuid=@Uuid, IsDeleted=@IsDeleted, FechaModificacion=@FechaModificacion WHERE Id=@Id", c);
        }

        public void UpsertContacto(Contactos nuevo)
        {
            if (nuevo == null) return;

            if (string.IsNullOrWhiteSpace(nuevo.Uuid))
                nuevo.Uuid = Guid.NewGuid().ToString();

            using var db = GetConnection();
            try
            {
                var existente = db.QueryFirstOrDefault<Contactos>(
                    "SELECT * FROM Contactos WHERE Uuid = @Uuid", new { nuevo.Uuid });

                if (existente != null && existente.IsDeleted && !nuevo.IsDeleted)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] Contacto '{nuevo.Nombre}' protegido por UUID (tombstone en PC)");
                    return;
                }

                if (existente == null && !string.IsNullOrWhiteSpace(nuevo.Nombre))
                {
                    existente = db.QueryFirstOrDefault<Contactos>(@"
                SELECT * FROM Contactos
                WHERE LOWER(TRIM(Nombre)) = LOWER(TRIM(@Nombre))
                  AND LOWER(TRIM(Telefono)) = LOWER(TRIM(@Telefono))
                LIMIT 1",
                        new { nuevo.Nombre, nuevo.Telefono });

                    if (existente != null)
                    {
                        // CASO A: tombstone + móvil vivo
                        if (existente.IsDeleted && !nuevo.IsDeleted)
                        {
                            if (existente.Uuid != nuevo.Uuid)
                            {
                                var ocupado = db.QueryFirstOrDefault<int>(
                                    "SELECT COUNT(1) FROM Contactos WHERE Uuid = @Uuid AND Id <> @Id",
                                    new { nuevo.Uuid, existente.Id });
                                if (ocupado == 0)
                                    db.Execute("UPDATE Contactos SET Uuid = @uuid WHERE Id = @id",
                                        new { uuid = nuevo.Uuid, id = existente.Id });
                                else
                                    RotatingFileLogger.Instance.Warn(
                                        $"[UPSERT] Tombstone Contacto '{nuevo.Nombre}' no adoptó UUID {nuevo.Uuid}: ya está en otra fila.");
                            }
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Tombstone Contacto '{nuevo.Nombre}' adoptó UUID del móvil. No se resucita.");
                            return;
                        }

                        // CASO B: activo + móvil borra
                        if (!existente.IsDeleted && nuevo.IsDeleted)
                        {
                            if (existente.Uuid != nuevo.Uuid)
                            {
                                var ocupado = db.QueryFirstOrDefault<int>(
                                    "SELECT COUNT(1) FROM Contactos WHERE Uuid = @Uuid AND Id <> @Id",
                                    new { nuevo.Uuid, existente.Id });
                                if (ocupado > 0)
                                {
                                    existente.IsDeleted = true;
                                    existente.FechaModificacion = nuevo.FechaModificacion;
                                    UpdateContacto(existente);
                                    RotatingFileLogger.Instance.Warn(
                                        $"[UPSERT] Contacto '{nuevo.Nombre}' eliminado sin adoptar UUID (colisión).");
                                    return;
                                }
                            }
                            existente.Uuid = nuevo.Uuid;
                            existente.IsDeleted = true;
                            existente.FechaModificacion = nuevo.FechaModificacion;
                            UpdateContacto(existente);
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Contacto '{nuevo.Nombre}' ELIMINADO desde el móvil");
                            return;
                        }

                        // CASO C: huérfano → adoptar UUID
                        if (existente.Uuid != nuevo.Uuid)
                        {
                            var ocupado = db.QueryFirstOrDefault<int>(
                                "SELECT COUNT(1) FROM Contactos WHERE Uuid = @Uuid AND Id <> @Id",
                                new { nuevo.Uuid, existente.Id });
                            if (ocupado == 0)
                                db.Execute("UPDATE Contactos SET Uuid = @uuid, FechaModificacion = @fm WHERE Id = @id",
                                    new { uuid = nuevo.Uuid, fm = nuevo.FechaModificacion, id = existente.Id });
                            else
                                RotatingFileLogger.Instance.Warn(
                                    $"[UPSERT] Contacto '{nuevo.Nombre}' no adoptó UUID {nuevo.Uuid}: ya está en otra fila.");
                        }
                        return;
                    }
                }

                // INSERCIÓN / ACTUALIZACIÓN FINAL
                if (existente == null)
                {
                    nuevo.Id = InsertContacto(nuevo);
                }
                else if (nuevo.FechaModificacion > existente.FechaModificacion
                         || nuevo.IsDeleted != existente.IsDeleted)
                {
                    nuevo.Id = existente.Id;
                    UpdateContacto(nuevo);
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DATABASE] Error en UpsertContacto: {ex.Message}");
                throw;   // 🆕 que Sincronizar pueda hacer rollback
            }
        }
        public void DeleteContacto(int id)
        {
            using var db = GetConnection();
            db.Execute("UPDATE Contactos SET IsDeleted = 1, FechaModificacion = @fecha WHERE Id = @id", new { id, fecha = DateTime.Now });
        }

        public void RepararContactosSinUuid()
        {
            using var conn = GetConnection();
            var filas = conn.Query<Contactos>(
                "SELECT * FROM Contactos WHERE Uuid IS NULL OR TRIM(Uuid) = ''").ToList();

            foreach (var c in filas)
            {
                c.Uuid = Guid.NewGuid().ToString();
                conn.Execute("UPDATE Contactos SET Uuid = @Uuid WHERE Id = @Id", new { c.Uuid, c.Id });
            }
        }
        #endregion

        #region MÓDULO: PRODUCTOS

        public List<Producto> GetProductos()
        {
            // ✅ CORRECCIÓN: Filtra para ocultar los productos borrados lógicamente de la pantalla visual del PC
            using var db = GetConnection();
            return db.Query<Producto>("SELECT * FROM Productos WHERE IsDeleted = 0 ORDER BY Codigo").ToList();
        }

        public void InsertProducto(Producto p)
        {
            using var db = GetConnection();
            db.Execute(@"
        INSERT INTO Productos (Codigo, Descripcion, Uuid, IsDeleted, FechaModificacion)
        VALUES (@Codigo, @Descripcion, @Uuid, @IsDeleted, @FechaModificacion)",
                p);
        }

        public void UpdateProducto(Producto p)
        {
            using var db = GetConnection();
            db.Execute(@"
        UPDATE Productos 
        SET Codigo = @Codigo, 
            Descripcion = @Descripcion,
            IsDeleted = @IsDeleted,
            FechaModificacion = @FechaModificacion
        WHERE Id = @Id",
                p);
        }

        public void UpsertProducto(Producto p)
        {
            using var db = GetConnection();
            db.Execute(@"
        INSERT INTO Productos (Codigo, Descripcion, Uuid, IsDeleted, FechaModificacion)
        VALUES (@Codigo, @Descripcion, @Uuid, @IsDeleted, @FechaModificacion)
        ON CONFLICT(Uuid) DO UPDATE SET
            Codigo = excluded.Codigo,
            Descripcion = excluded.Descripcion,
            IsDeleted = excluded.IsDeleted,
            FechaModificacion = excluded.FechaModificacion
        WHERE Productos.FechaModificacion < excluded.FechaModificacion",
                p);
        }
        // ✅ Opción A: pasar DateTime directamente
        public void DeleteProducto(long id)
        {
            using var db = GetConnection();
            db.Execute("UPDATE Productos SET IsDeleted = 1, FechaModificacion = @fecha WHERE Id = @id",
                new { id, fecha = DateTime.UtcNow });
        }

        #endregion

        // ═══════════════════════════════════════════════════════════
        // NOTAS
        // ═══════════════════════════════════════════════════════════

        public List<Notas> GetNotas()
        {
            return GetConnection()
                .Query<Notas>(@"SELECT n.*, IFNULL(u.Nombre, '') AS NombreUbicacion
                        FROM Notas n
                        LEFT JOIN Ubicaciones u ON u.Id = n.UbicacionId
                        WHERE n.IsDeleted = 0
                        ORDER BY n.Fecha ASC, n.Hora ASC")
                .ToList();
        }

        /// <summary>
        /// Registra en el historial una acción del usuario sobre una nota:
        /// "visto", "cerrado", "pausa_30m", "pausa_2h", "silencio_manana", "pausa_custom_Xmin"
        /// Sirve para reconstruir el historial en el futuro.
        /// </summary>
        public void RegistrarAccionNota(int notaId, string uuid, string titulo, string accion)
        {
            try
            {
                GetConnection().Execute(@"
            INSERT INTO NotasHistorial (NotaId, Uuid, Titulo, Accion, FechaAccion)
            VALUES (@NotaId, @Uuid, @Titulo, @Accion, @FechaAccion)",
                    new
                    {
                        NotaId = notaId,
                        Uuid = uuid ?? "",
                        Titulo = titulo ?? "",
                        Accion = accion ?? "",
                        FechaAccion = DateTime.Now.ToString("O")
                    });
            }
            catch (Exception ex)
            {
                try
                {
                    RotatingFileLogger.Instance.Error(
                        $"[NOTAS-HISTORIAL] Error registrando: {ex.Message}");
                }
                catch { }
            }
        }

        public void UpsertNota(Notas nota)
        {
            var existente = GetConnection()
                .QueryFirstOrDefault<Notas>(
                    "SELECT * FROM Notas WHERE Uuid = @Uuid", new { nota.Uuid });

            if (existente != null
                && existente.IsDeleted
                && existente.FechaModificacion >= nota.FechaModificacion
                && !nota.IsDeleted)
            {
                return;
            }

            GetConnection().Execute(@"
        INSERT INTO Notas (Uuid, Titulo, Descripcion, Fecha, Hora, Prioridad,
                           UbicacionId, Completada, PausadoHasta, IsDeleted,
                           FechaCreacion, FechaModificacion)
        VALUES (@Uuid, @Titulo, @Descripcion, @Fecha, @Hora, @Prioridad,
                @UbicacionId, @Completada, @PausadoHasta, @IsDeleted,
                @FechaCreacion, @FechaModificacion)
        ON CONFLICT(Uuid) DO UPDATE SET
            Titulo            = excluded.Titulo,
            Descripcion       = excluded.Descripcion,
            Fecha             = excluded.Fecha,
            Hora              = excluded.Hora,
            Prioridad         = excluded.Prioridad,
            UbicacionId       = excluded.UbicacionId,
            Completada        = excluded.Completada,
            PausadoHasta      = excluded.PausadoHasta,     -- 🆕
            IsDeleted         = excluded.IsDeleted,
            FechaModificacion = excluded.FechaModificacion",
                nota);
        }

        public void UpdateNota(Notas nota)
        {
            GetConnection().Execute(@"
        UPDATE Notas SET
            Titulo            = @Titulo,
            Descripcion       = @Descripcion,
            Fecha             = @Fecha,
            Hora              = @Hora,
            Prioridad         = @Prioridad,
            UbicacionId       = @UbicacionId,
            Completada        = @Completada,
            PausadoHasta      = @PausadoHasta, 
            IsDeleted         = @IsDeleted,
            FechaModificacion = @FechaModificacion
        WHERE Id = @Id", nota);
        }

        #region PUNTOS MUESTREO 
        public List<PuntoMuestreo> GetPuntosMuestreo()
        {
            using var db = GetConnection();
            return db.Query<PuntoMuestreo>("SELECT * FROM PuntosMuestreo WHERE IsDeleted = 0 ORDER BY Nombre").ToList();
        }

        public void AddPuntoMuestreo(PuntoMuestreo p)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PuntosMuestreo (Nombre, Uuid, IsDeleted, FechaModificacion) VALUES (@Nombre, @Uuid, @IsDeleted, @FechaModificacion)", p);
        }

        public void UpdatePuntoMuestreo(PuntoMuestreo p)
        {
            using var db = GetConnection();
            db.Execute(
                "UPDATE PuntosMuestreo SET Nombre = @Nombre, FechaModificacion = @FechaModificacion WHERE Id = @Id",
                p);
        }

        public void SoftDeletePuntoMuestreo(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(
                "UPDATE PuntosMuestreo SET IsDeleted = 1, FechaModificacion = @now WHERE Id = @id",
                new { id, now = DateTime.Now });
        }

        public void UpsertPuntoMuestreo(PuntoMuestreo nuevo)
        {
            if (nuevo == null) return;
            using var db = GetConnection();
            try
            {
                // ── BÚSQUEDA 1: por UUID ────────────────────────────────────────
                var existente = db.QueryFirstOrDefault<PuntoMuestreo>(
                    "SELECT * FROM PuntosMuestreo WHERE Uuid = @Uuid", new { nuevo.Uuid });

                // 🛡️ ESCUDO 1: PC tombstone + móvil vivo → NO resucitar
                if (existente != null && existente.IsDeleted && !nuevo.IsDeleted)
                {
                    RotatingFileLogger.Instance.Info(
                        $"[UPSERT] PuntoMuestreo '{nuevo.Nombre}' protegido por UUID");
                    return;
                }

                // ── BÚSQUEDA 2: por Nombre (SIN filtrar IsDeleted para ver tombstones) ──
                if (existente == null && !string.IsNullOrWhiteSpace(nuevo.Nombre))
                {
                    existente = db.QueryFirstOrDefault<PuntoMuestreo>(@"
                SELECT * FROM PuntosMuestreo
                WHERE LOWER(TRIM(Nombre)) = LOWER(TRIM(@Nombre))
                LIMIT 1",
                        new { nuevo.Nombre });

                    if (existente != null)
                    {
                        // ─── CASO A: PC tombstone + móvil vivo → adoptar UUID, NO resucitar ───
                        if (existente.IsDeleted && !nuevo.IsDeleted)
                        {
                            if (existente.Uuid != nuevo.Uuid)
                            {
                                db.Execute("UPDATE PuntosMuestreo SET Uuid = @uuid WHERE Id = @id",
                                    new { uuid = nuevo.Uuid, id = existente.Id });
                            }
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] Tombstone PuntoMuestreo '{nuevo.Nombre}' adoptó UUID del móvil");
                            return;
                        }

                        // ─── CASO B: PC activo + móvil manda BORRAR → APLICAR BORRADO ───
                        if (!existente.IsDeleted && nuevo.IsDeleted)
                        {
                            existente.Uuid = nuevo.Uuid;
                            existente.IsDeleted = true;
                            existente.FechaModificacion = nuevo.FechaModificacion;
                            UpdatePuntoMuestreo(existente);   // ✅ SIN "db."
                            RotatingFileLogger.Instance.Info(
                                $"[UPSERT] PuntoMuestreo '{nuevo.Nombre}' ELIMINADO desde el móvil");
                            return;
                        }

                        // ─── CASO C: huérfano → adoptar UUID del móvil ───
                        if (existente.Uuid != nuevo.Uuid)
                        {
                            db.Execute("UPDATE PuntosMuestreo SET Uuid = @uuid, FechaModificacion = @fm WHERE Id = @id",
                                new { uuid = nuevo.Uuid, fm = nuevo.FechaModificacion, id = existente.Id });
                        }
                        return;
                    }
                }

                // ── INSERCIÓN / ACTUALIZACIÓN FINAL ─────────────────────────────
                if (existente == null)
                {
                    AddPuntoMuestreo(nuevo);
                }
                else if (nuevo.FechaModificacion > existente.FechaModificacion
                         || nuevo.IsDeleted != existente.IsDeleted)
                {
                    nuevo.Id = existente.Id;
                    UpdatePuntoMuestreo(nuevo);
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[DATABASE] Error en UpsertPuntoMuestreo: {ex.Message}");
            }
        }


        #endregion

        public List<ControlSeguridadItem> GetControlSeguridad(bool incluirBorrados = false)
        {
            using var conn = GetConnection();
            var sql = incluirBorrados
                ? "SELECT * FROM ControlSeguridad ORDER BY Habitacion"
                : "SELECT * FROM ControlSeguridad WHERE IsDeleted = 0 ORDER BY Habitacion";
            var lista = conn.Query<ControlSeguridadItem>(sql).ToList();
            foreach (var c in lista)
            {
                if (string.IsNullOrWhiteSpace(c.Uuid))
                {
                    c.Uuid = Guid.NewGuid().ToString();
                    conn.Execute("UPDATE ControlSeguridad SET Uuid = @Uuid WHERE Id = @Id",
                        new { c.Uuid, c.Id });
                }
            }
            return lista;
        }

        public void GuardarControlSeguridad(ControlSeguridadItem item)
        {
            using var conn = GetConnection();
            if (string.IsNullOrWhiteSpace(item.Uuid)) item.Uuid = Guid.NewGuid().ToString();
            item.FechaModificacion = DateTime.Now;

            var existente = conn.QueryFirstOrDefault<ControlSeguridadItem>(
                "SELECT * FROM ControlSeguridad WHERE Habitacion = @Habitacion AND IsDeleted = 0",
                new { item.Habitacion });

            if (existente != null)
            {
                item.Id = existente.Id;
                if (string.IsNullOrWhiteSpace(item.Uuid)) item.Uuid = existente.Uuid;
                conn.Execute(@"
            UPDATE ControlSeguridad SET
                Uuid = @Uuid,
                HabTimbre = @HabTimbre, HabBusca = @HabBusca, HabPila = @HabPila,
                AseoTimbre = @AseoTimbre, AseoBusca = @AseoBusca, AseoPila = @AseoPila,
                FechaRevision = @FechaRevision, Usuario = @Usuario,
                FechaModificacion = @FechaModificacion
            WHERE Id = @Id", item);
            }
            else
            {
                item.FechaModificacion = DateTime.Now;
                conn.Execute(@"
            INSERT INTO ControlSeguridad
                (Uuid, Habitacion, HabTimbre, HabBusca, HabPila,
                 AseoTimbre, AseoBusca, AseoPila, FechaRevision, Usuario,
                 IsDeleted, FechaModificacion)
            VALUES
                (@Uuid, @Habitacion, @HabTimbre, @HabBusca, @HabPila,
                 @AseoTimbre, @AseoBusca, @AseoPila, @FechaRevision, @Usuario,
                 0, @FechaModificacion)", item);
            }
        }

        public void UpsertControlSeguridad(ControlSeguridadItem item)
        {
            using var conn = GetConnection();
            var existente = conn.QueryFirstOrDefault<ControlSeguridadItem>(
                "SELECT * FROM ControlSeguridad WHERE Uuid = @Uuid", new { item.Uuid });

            if (existente != null)
            {
                item.Id = existente.Id;
                item.FechaModificacion = item.FechaModificacion == default
                    ? DateTime.Now : item.FechaModificacion;
                conn.Execute(@"
            UPDATE ControlSeguridad SET
                Habitacion = @Habitacion,
                HabTimbre = @HabTimbre, HabBusca = @HabBusca, HabPila = @HabPila,
                AseoTimbre = @AseoTimbre, AseoBusca = @AseoBusca, AseoPila = @AseoPila,
                FechaRevision = @FechaRevision, Usuario = @Usuario,
                IsDeleted = @IsDeleted, FechaModificacion = @FechaModificacion
            WHERE Uuid = @Uuid", item);
            }
            else
            {
                conn.Execute(@"
            INSERT INTO ControlSeguridad
                (Uuid, Habitacion, HabTimbre, HabBusca, HabPila,
                 AseoTimbre, AseoBusca, AseoPila, FechaRevision, Usuario,
                 IsDeleted, FechaModificacion)
            VALUES
                (@Uuid, @Habitacion, @HabTimbre, @HabBusca, @HabPila,
                 @AseoTimbre, @AseoBusca, @AseoPila, @FechaRevision, @Usuario,
                 @IsDeleted, @FechaModificacion)", item);
            }
        }

        public void EliminarControlSeguridad(int id)
        {
            using var conn = GetConnection();
            conn.Execute(
                "UPDATE ControlSeguridad SET IsDeleted = 1, FechaModificacion = @F " +
                "WHERE Id = @Id",
                new { F = DateTime.Now, Id = id });
        }



    }
}