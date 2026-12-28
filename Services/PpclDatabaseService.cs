using Dapper;
using Microsoft.Data.Sqlite;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ResidenciaMantenimiento.Services
{
    public class PpclDatabaseService
    {
        // ✅ BD PPCL — misma carpeta que la principal
        // 🆕 CAMBIADO: Pooling=True para evitar "database is locked"
        private readonly string _connectionString =
            $"Data Source={Path.Combine(DatabaseService.GetDataFolder(), "residencia_ppcl.db")};" +
            "Default Timeout=30;" +
            "Pooling=True;";

        public PpclDatabaseService()
        {
            CrearTablas();
        }

        public SqliteConnection GetConnection()
        {
            var conn = new SqliteConnection(_connectionString);
            conn.Open();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA journal_mode=WAL;";
                cmd.ExecuteNonQuery();
            }

            return conn;
        }

        private void CrearTablas()
        {
            using var db = GetConnection();

            // ── MIGRACIÓN: si la tabla antigua tiene FK a PuntosMuestreo (otra DB), la recreamos sin FK ──
            try
            {
                var tieneFkPuntos = db.Query<int>(@"
                    SELECT COUNT(*) FROM pragma_foreign_key_list('PpclPuntosTerminales')
                    WHERE ""table"" = 'PuntosMuestreo'").FirstOrDefault();

                if (tieneFkPuntos > 0)
                {
                    db.Execute("DROP TABLE IF EXISTS PpclPuntosTerminales");
                    RotatingFileLogger.Instance.Info(
                        "[PPCL] Tabla PpclPuntosTerminales migrada: FK a PuntosMuestreo eliminada (otra DB).");
                }
            }
            catch { /* la tabla no existe todavía → no hace falta migrar */ }

            db.Execute(@"
                CREATE TABLE IF NOT EXISTS PpclPuntosTerminales (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    PuntoMuestreoId INTEGER NOT NULL,
                    Fecha TEXT,
                    TFria TEXT,
                    TCal TEXT,
                    Cloro TEXT,
                    Estado TEXT DEFAULT 'OK',
                    Observaciones TEXT,
                    Firma TEXT,
                    Mes TEXT
                );
                CREATE TABLE IF NOT EXISTS PpclAperturaSemanal (Id INTEGER PRIMARY KEY AUTOINCREMENT, Semana TEXT, Fecha TEXT, Observaciones TEXT, Medidas TEXT, PuntosAbiertos TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclPurgaAcumulador (Id INTEGER PRIMARY KEY AUTOINCREMENT, Semana TEXT, Fecha TEXT, Observaciones TEXT, Medidas TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclTurbidez (Id INTEGER PRIMARY KEY AUTOINCREMENT, Semana TEXT, Fecha TEXT, Turbidez TEXT, Medidas TEXT, PuntoRevisado TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclCloroPh (Id INTEGER PRIMARY KEY AUTOINCREMENT, Fecha TEXT, Cloro TEXT, Ph TEXT, Medidas TEXT, PuntoRevisado TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclPurgaMensual (Id INTEGER PRIMARY KEY AUTOINCREMENT, Fecha TEXT, Observaciones TEXT, Medidas TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclDepositosAfch (Id INTEGER PRIMARY KEY AUTOINCREMENT, Semana TEXT, Fecha TEXT, Temperatura TEXT, Deposito TEXT, Medidas TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclAcumuladorRetorno (Id INTEGER PRIMARY KEY AUTOINCREMENT, Fecha TEXT, Acumulador TEXT, Retorno TEXT, Medidas TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
                CREATE TABLE IF NOT EXISTS PpclIncendios (Id INTEGER PRIMARY KEY AUTOINCREMENT, Fecha TEXT, Temperatura TEXT, Cloro TEXT, Ph TEXT, Medidas TEXT, Estado TEXT DEFAULT 'OK', Firma TEXT, Mes TEXT);
            ");

            // ============================================================
            // MIGRACIONES AUTOMÁTICAS en residencia_ppcl.db
            // ============================================================
            try
            {
                // Añadir PuntoRevisado a PpclCloroPh si falta
                var cols = db.Query<string>("SELECT name FROM pragma_table_info('PpclCloroPh')").ToList();
                if (!cols.Contains("PuntoRevisado"))
                {
                    db.Execute("ALTER TABLE PpclCloroPh ADD COLUMN PuntoRevisado TEXT");
                    RotatingFileLogger.Instance.Info("[PPCL-DB] Columna PuntoRevisado añadida a PpclCloroPh");
                }

                // Añadir TurbidezFria/Cal a PpclTurbidez si falta
                var colsTurb = db.Query<string>("SELECT name FROM pragma_table_info('PpclTurbidez')").ToList();
                if (!colsTurb.Contains("TurbidezFria"))
                {
                    db.Execute("ALTER TABLE PpclTurbidez ADD COLUMN TurbidezFria TEXT");
                    RotatingFileLogger.Instance.Info("[PPCL-DB] Columna TurbidezFria añadida a PpclTurbidez");
                }
                if (!colsTurb.Contains("TurbidezCal"))
                {
                    db.Execute("ALTER TABLE PpclTurbidez ADD COLUMN TurbidezCal TEXT");
                    RotatingFileLogger.Instance.Info("[PPCL-DB] Columna TurbidezCal añadida a PpclTurbidez");
                }

                // ============================================================
                // MIGRACIÓN · Añadir Estado a las 8 tablas si falta
                // ============================================================
                var tablasEstado = new[]
                {
                    "PpclAperturaSemanal",
                    "PpclPurgaAcumulador",
                    "PpclTurbidez",
                    "PpclCloroPh",
                    "PpclPurgaMensual",
                    "PpclDepositosAfch",
                    "PpclAcumuladorRetorno",
                    "PpclIncendios"
                };
                foreach (var tabla in tablasEstado)
                {
                    try
                    {
                        var colsEstado = db.Query<string>(
                            $"SELECT name FROM pragma_table_info('{tabla}')").ToList();
                        if (!colsEstado.Contains("Estado"))
                        {
                            db.Execute($"ALTER TABLE {tabla} ADD COLUMN Estado TEXT DEFAULT 'OK'");
                            RotatingFileLogger.Instance.Info(
                                $"[PPCL-DB] Columna Estado añadida a {tabla}");
                        }
                    }
                    catch (Exception exT)
                    {
                        RotatingFileLogger.Instance.Error(
                            $"[PPCL-DB] Error migrando Estado en {tabla}: {exT.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[PPCL-DB] Error en migraciones: {ex.Message}");
            }
        }

        // ===== PUNTOS TERMINALES =====
        public List<PpclPuntoTerminal> GetPpclPuntosTerminales(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclPuntoTerminal>(
                @"SELECT Id, PuntoMuestreoId, Fecha, TFria, TCal, Cloro, Estado, Observaciones, Firma, Mes
                  FROM PpclPuntosTerminales WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        public void GuardarPuntosTerminales(List<PpclPuntoTerminal> puntos, string mes)
        {
            using var db = GetConnection();
            db.Execute("DELETE FROM PpclPuntosTerminales WHERE Mes = @mes", new { mes });
            foreach (var p in puntos)
            {
                p.Mes = mes;
                db.Execute(@"INSERT INTO PpclPuntosTerminales 
                    (PuntoMuestreoId, Fecha, TFria, TCal, Cloro, Estado, Observaciones, Firma, Mes)
                    VALUES (@PuntoMuestreoId, @Fecha, @TFria, @TCal, @Cloro, @Estado, @Observaciones, @Firma, @Mes)", p);
            }
        }

        public void BorrarPuntoTerminal(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute("DELETE FROM PpclPuntosTerminales WHERE Id = @id", new { id });
        }

        // ===== APERTURA SEMANAL =====
        public List<PpclAperturaSemanal> GetAperturaSemanal(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclAperturaSemanal>("SELECT * FROM PpclAperturaSemanal WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        private void InsertarAperturaSemanal(PpclAperturaSemanal item)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PpclAperturaSemanal (Semana, Fecha, Observaciones, Medidas, PuntosAbiertos, Estado, Firma, Mes) VALUES (@Semana, @Fecha, @Observaciones, @Medidas, @PuntosAbiertos, @Estado, @Firma, @Mes)", item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarAperturaSemanal(PpclAperturaSemanal item)
        {
            using var db = GetConnection();
            db.Execute("UPDATE PpclAperturaSemanal SET Fecha=@Fecha, Observaciones=@Observaciones, Medidas=@Medidas, PuntosAbiertos=@PuntosAbiertos, Estado=@Estado, Firma=@Firma WHERE Id=@Id", item);
        }

        public void GuardarAperturaSemanal(List<PpclAperturaSemanal> items, string mes)
        {
            if (items == null || items.Count == 0) return;
            var existentes = GetAperturaSemanal(mes);
            foreach (var item in items)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Semana == item.Semana && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarAperturaSemanal(item);
                }
                else
                {
                    InsertarAperturaSemanal(item);
                }
            }
        }

        // ===== PURGA ACUMULADOR =====
        public List<PpclPurgaAcumulador> GetPurgaAcumulador(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclPurgaAcumulador>("SELECT * FROM PpclPurgaAcumulador WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        private void InsertarPurgaAcumulador(PpclPurgaAcumulador item)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PpclPurgaAcumulador (Semana, Fecha, Observaciones, Medidas, Estado, Firma, Mes) VALUES (@Semana, @Fecha, @Observaciones, @Medidas, @Estado, @Firma, @Mes)", item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarPurgaAcumulador(PpclPurgaAcumulador item)
        {
            using var db = GetConnection();
            db.Execute("UPDATE PpclPurgaAcumulador SET Fecha=@Fecha, Observaciones=@Observaciones, Medidas=@Medidas, Estado=@Estado, Firma=@Firma WHERE Id=@Id", item);
        }

        public void GuardarPurgaAcumulador(List<PpclPurgaAcumulador> items, string mes)
        {
            if (items == null || items.Count == 0) return;
            var existentes = GetPurgaAcumulador(mes);
            foreach (var item in items)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Semana == item.Semana && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarPurgaAcumulador(item);
                }
                else
                {
                    InsertarPurgaAcumulador(item);
                }
            }
        }

        // ===== TURBIDEZ =====
        public List<PpclTurbidez> GetTurbidez(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclTurbidez>("SELECT * FROM PpclTurbidez WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        private void InsertarTurbidez(PpclTurbidez item)
        {
            using var db = GetConnection();
            db.Execute(@"INSERT INTO PpclTurbidez 
                (Semana, Fecha, TurbidezFria, TurbidezCal, Medidas, PuntoRevisado, Estado, Firma, Mes) 
                VALUES (@Semana, @Fecha, @TurbidezFria, @TurbidezCal, @Medidas, @PuntoRevisado, @Estado, @Firma, @Mes)",
                         item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarTurbidez(PpclTurbidez item)
        {
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclTurbidez 
                SET Fecha=@Fecha, TurbidezFria=@TurbidezFria, TurbidezCal=@TurbidezCal, 
                    Medidas=@Medidas, PuntoRevisado=@PuntoRevisado, Estado=@Estado, Firma=@Firma 
                WHERE Id=@Id",
                         item);
        }

        public void GuardarTurbidez(List<PpclTurbidez> items, string mes)
        {
            if (items == null || items.Count == 0) return;
            var existentes = GetTurbidez(mes);
            foreach (var item in items)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Semana == item.Semana && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarTurbidez(item);
                }
                else
                {
                    InsertarTurbidez(item);
                }
            }
        }

        // ===== CLORO PH =====
        public List<PpclCloroPh> GetCloroPh(string mes)
        {
            using var db = GetConnection();
            var lista = db.Query<PpclCloroPh>(
                "SELECT * FROM PpclCloroPh WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();

            // 🆕 Filtrar filas vacías (basura de versiones antiguas)
            return lista.Where(x =>
                !string.IsNullOrWhiteSpace(x.Fecha) ||
                !string.IsNullOrWhiteSpace(x.Cloro) ||
                !string.IsNullOrWhiteSpace(x.Ph) ||
                !string.IsNullOrWhiteSpace(x.PuntoRevisado) ||
                !string.IsNullOrWhiteSpace(x.Medidas) ||
                !string.IsNullOrWhiteSpace(x.Firma) ||
                x.Estado == "INC"
            ).ToList();
        }

        private void InsertarCloroPh(PpclCloroPh item)
        {
            using var db = GetConnection();
            db.Execute(@"INSERT INTO PpclCloroPh 
                (Fecha, Cloro, Ph, PuntoRevisado, Medidas, Estado, Firma, Mes) 
                VALUES (@Fecha, @Cloro, @Ph, @PuntoRevisado, @Medidas, @Estado, @Firma, @Mes)",
                         item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarCloroPh(PpclCloroPh item)
        {
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclCloroPh 
                SET Fecha=@Fecha, Cloro=@Cloro, Ph=@Ph, PuntoRevisado=@PuntoRevisado, 
                    Medidas=@Medidas, Estado=@Estado, Firma=@Firma 
                WHERE Id=@Id",
                         item);
        }

        public void GuardarCloroPh(List<PpclCloroPh> items, string mes)
        {
            if (items == null || items.Count == 0) return;

            var validos = items.Where(i =>
                !string.IsNullOrWhiteSpace(i.Fecha) ||
                !string.IsNullOrWhiteSpace(i.Cloro) ||
                !string.IsNullOrWhiteSpace(i.Ph) ||
                !string.IsNullOrWhiteSpace(i.PuntoRevisado) ||
                !string.IsNullOrWhiteSpace(i.Medidas) ||
                !string.IsNullOrWhiteSpace(i.Firma) ||
                i.Estado == "INC"
            ).ToList();

            if (validos.Count == 0) return;

            var existentes = GetCloroPh(mes);
            foreach (var item in validos)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Fecha == item.Fecha && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarCloroPh(item);
                }
                else
                {
                    InsertarCloroPh(item);
                }
            }
        }

        public void BorrarCloroPh(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute("DELETE FROM PpclCloroPh WHERE Id = @id", new { id });
        }

        // ===== PURGA MENSUAL =====
        public List<PpclPurgaMensual> GetPurgaMensual(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclPurgaMensual>("SELECT * FROM PpclPurgaMensual WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        private void InsertarPurgaMensual(PpclPurgaMensual item)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PpclPurgaMensual (Fecha, Observaciones, Medidas, Estado, Firma, Mes) VALUES (@Fecha, @Observaciones, @Medidas, @Estado, @Firma, @Mes)", item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarPurgaMensual(PpclPurgaMensual item)
        {
            using var db = GetConnection();
            db.Execute("UPDATE PpclPurgaMensual SET Fecha=@Fecha, Observaciones=@Observaciones, Medidas=@Medidas, Estado=@Estado, Firma=@Firma WHERE Id=@Id", item);
        }

        public void GuardarPurgaMensual(List<PpclPurgaMensual> items, string mes)
        {
            if (items == null || items.Count == 0) return;
            var existentes = GetPurgaMensual(mes);
            foreach (var item in items)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Fecha == item.Fecha && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarPurgaMensual(item);
                }
                else
                {
                    InsertarPurgaMensual(item);
                }
            }
        }

        // ===== DEPÓSITOS AFCH =====
        public List<PpclDepositoAfch> GetDepositosAfch(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclDepositoAfch>("SELECT * FROM PpclDepositosAfch WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        private void InsertarDepositoAfch(PpclDepositoAfch item)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PpclDepositosAfch (Semana, Fecha, Temperatura, Deposito, Medidas, Estado, Firma, Mes) VALUES (@Semana, @Fecha, @Temperatura, @Deposito, @Medidas, @Estado, @Firma, @Mes)", item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarDepositoAfch(PpclDepositoAfch item)
        {
            using var db = GetConnection();
            db.Execute("UPDATE PpclDepositosAfch SET Fecha=@Fecha, Temperatura=@Temperatura, Deposito=@Deposito, Medidas=@Medidas, Estado=@Estado, Firma=@Firma WHERE Id=@Id", item);
        }

        public void GuardarDepositosAfch(List<PpclDepositoAfch> items, string mes)
        {
            if (items == null || items.Count == 0) return;
            var existentes = GetDepositosAfch(mes);
            foreach (var item in items)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Semana == item.Semana && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarDepositoAfch(item);
                }
                else
                {
                    InsertarDepositoAfch(item);
                }
            }
        }

        // ===== ACUMULADOR RETORNO =====
        public List<PpclAcumuladorRetorno> GetAcumuladorRetorno(string mes)
        {
            using var db = GetConnection();
            var lista = db.Query<PpclAcumuladorRetorno>(
                "SELECT * FROM PpclAcumuladorRetorno WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();

            return lista.Where(x =>
                !string.IsNullOrWhiteSpace(x.Fecha) ||
                !string.IsNullOrWhiteSpace(x.Acumulador) ||
                !string.IsNullOrWhiteSpace(x.Retorno) ||
                !string.IsNullOrWhiteSpace(x.Medidas) ||
                !string.IsNullOrWhiteSpace(x.Firma) ||
                x.Estado == "INC"
            ).ToList();
        }

        private void InsertarAcumuladorRetorno(PpclAcumuladorRetorno item)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PpclAcumuladorRetorno (Fecha, Acumulador, Retorno, Medidas, Estado, Firma, Mes) VALUES (@Fecha, @Acumulador, @Retorno, @Medidas, @Estado, @Firma, @Mes)", item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarAcumuladorRetorno(PpclAcumuladorRetorno item)
        {
            using var db = GetConnection();
            db.Execute("UPDATE PpclAcumuladorRetorno SET Fecha=@Fecha, Acumulador=@Acumulador, Retorno=@Retorno, Medidas=@Medidas, Estado=@Estado, Firma=@Firma WHERE Id=@Id", item);
        }

        public void GuardarAcumuladorRetorno(List<PpclAcumuladorRetorno> items, string mes)
        {
            if (items == null || items.Count == 0) return;

            var validos = items.Where(i =>
                !string.IsNullOrWhiteSpace(i.Fecha) ||
                !string.IsNullOrWhiteSpace(i.Acumulador) ||
                !string.IsNullOrWhiteSpace(i.Retorno) ||
                !string.IsNullOrWhiteSpace(i.Medidas) ||
                !string.IsNullOrWhiteSpace(i.Firma) ||
                i.Estado == "INC"
            ).ToList();

            if (validos.Count == 0) return;

            var existentes = GetAcumuladorRetorno(mes);
            foreach (var item in validos)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Fecha == item.Fecha && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarAcumuladorRetorno(item);
                }
                else
                {
                    InsertarAcumuladorRetorno(item);
                }
            }
        }

        public void BorrarAcumuladorRetorno(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute("DELETE FROM PpclAcumuladorRetorno WHERE Id = @id", new { id });
        }

        // ===== INCENDIOS =====
        public List<PpclIncendios> GetIncendios(string mes)
        {
            using var db = GetConnection();
            return db.Query<PpclIncendios>("SELECT * FROM PpclIncendios WHERE Mes = @mes ORDER BY Id", new { mes }).ToList();
        }

        private void InsertarIncendio(PpclIncendios item)
        {
            using var db = GetConnection();
            db.Execute("INSERT INTO PpclIncendios (Fecha, Temperatura, Cloro, Ph, Medidas, Estado, Firma, Mes) VALUES (@Fecha, @Temperatura, @Cloro, @Ph, @Medidas, @Estado, @Firma, @Mes)", item);
            item.Id = db.ExecuteScalar<int>("SELECT last_insert_rowid();");
        }

        private void ActualizarIncendio(PpclIncendios item)
        {
            using var db = GetConnection();
            db.Execute("UPDATE PpclIncendios SET Fecha=@Fecha, Temperatura=@Temperatura, Cloro=@Cloro, Ph=@Ph, Medidas=@Medidas, Estado=@Estado, Firma=@Firma WHERE Id=@Id", item);
        }

        public void GuardarIncendios(List<PpclIncendios> items, string mes)
        {
            if (items == null || items.Count == 0) return;
            var existentes = GetIncendios(mes);
            foreach (var item in items)
            {
                item.Mes = mes;
                var existente = existentes.FirstOrDefault(e => e.Fecha == item.Fecha && e.Mes == mes);
                if (existente != null)
                {
                    item.Id = existente.Id;
                    ActualizarIncendio(item);
                }
                else
                {
                    InsertarIncendio(item);
                }
            }
        }

        // ===== BORRAR FILAS (tablas 6 y 9) =====
        public void BorrarPurgaMensual(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute("DELETE FROM PpclPurgaMensual WHERE Id = @id", new { id });
        }

        public void BorrarIncendio(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute("DELETE FROM PpclIncendios WHERE Id = @id", new { id });
        }

        // ===== BORRAR DATOS DE FILAS FIJAS (vaciar campos) =====
        public void VaciarPuntoTerminal(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclPuntosTerminales SET 
                Fecha='', TFria='', TCal='', Cloro='', Estado='OK', 
                Observaciones='', Firma='' 
                WHERE Id=@id", new { id });
        }

        public void VaciarAperturaSemanal(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclAperturaSemanal SET 
                Fecha='', Observaciones='', Medidas='', PuntosAbiertos='', Estado='OK', Firma='' 
                WHERE Id=@id", new { id });
        }

        public void VaciarPurgaAcumulador(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclPurgaAcumulador SET 
                Fecha='', Observaciones='', Medidas='', Estado='OK', Firma='' 
                WHERE Id=@id", new { id });
        }

        public void VaciarTurbidez(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclTurbidez SET 
                Fecha='', TurbidezFria='', TurbidezCal='', PuntoRevisado='', 
                Medidas='', Estado='OK', Firma='' 
                WHERE Id=@id", new { id });
        }

        public void VaciarCloroPh(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclCloroPh SET 
                Fecha='', Cloro='', Ph='', PuntoRevisado='', Medidas='', Estado='OK', Firma='' 
                WHERE Id=@id", new { id });
        }

        public void VaciarDepositoAfch(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclDepositosAfch SET 
                Fecha='', Temperatura='', Deposito='', Medidas='', Estado='OK', Firma='' 
                WHERE Id=@id", new { id });
        }

        public void VaciarAcumuladorRetorno(int id)
        {
            if (id <= 0) return;
            using var db = GetConnection();
            db.Execute(@"UPDATE PpclAcumuladorRetorno SET 
                Fecha='', Acumulador='', Retorno='', Medidas='', Estado='OK', Firma='' 
                WHERE Id=@id", new { id });
        }

        // ===== EXPORTAR TODO =====
        public object ExportarTodo(string mes)
        {
            return new
            {
                Mes = mes,
                PuntosTerminales = GetPpclPuntosTerminales(mes),
                AperturaSemanal = GetAperturaSemanal(mes),
                PurgaAcumulador = GetPurgaAcumulador(mes),
                Turbidez = GetTurbidez(mes),
                CloroPh = GetCloroPh(mes),
                PurgaMensual = GetPurgaMensual(mes),
                DepositosAfch = GetDepositosAfch(mes),
                AcumuladorRetorno = GetAcumuladorRetorno(mes),
                Incendios = GetIncendios(mes)
            };
        }
    }
}