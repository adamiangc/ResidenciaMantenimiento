using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dapper;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Data;


namespace ResidenciaMantenimiento.ViewModels
{
    public partial class LimpiarTablasViewModel : ObservableObject
    {
        private readonly LimpiarTablasWindow _ventana;

        private bool _actualizandoDependencias = false;

        private static readonly Dictionary<string, string[]> DependenciasTablas = new()
        {
            ["Mantenimientos"] = new[] { "RepuestosUsados" },
            ["Repuestos"] = new[] { "RepuestosUsados" },
            ["Ubicaciones"] = new[] { "Mantenimientos", "RepuestosUsados", "Recordatorios", "PuntosMuestreo" },
            ["TiposUbicacion"] = new[] { "Ubicaciones", "Mantenimientos", "RepuestosUsados", "Recordatorios", "PuntosMuestreo" },
            ["Notas"] = new[] { "NotasHistorial" },
            ["PpclPuntosTerminales"] = new[] { "PpclAperturaSemanal", "PpclTurbidez", "PpclCloroPh" }
        };


        [ObservableProperty] private ObservableCollection<TablaParaLimpiar> _tablas = new();
        [ObservableProperty] private string _resumenSeleccion = "0 tablas seleccionadas";
        [ObservableProperty] private string _mensajeEstado = string.Empty;

        public LimpiarTablasViewModel(LimpiarTablasWindow ventana)
        {
            _ventana = ventana;
            CargarTablas();
        }

        private void CargarTablas()
        {
            var lista = new List<TablaParaLimpiar>();

            // ═══════════ TABLAS DE residencia_pro.db ═══════════
            lista.Add(new TablaParaLimpiar { NombreHumano = "Mantenimientos", NombreTabla = "Mantenimientos", BaseDatos = "pro", EsPeligrosa = true });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Repuestos usados", NombreTabla = "RepuestosUsados", BaseDatos = "pro", EsPeligrosa = true });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Repuestos", NombreTabla = "Repuestos", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Productos / Códigos", NombreTabla = "Productos", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Ubicaciones", NombreTabla = "Ubicaciones", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Tipos de ubicación", NombreTabla = "TiposUbicacion", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Recordatorios", NombreTabla = "Recordatorios", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Notas", NombreTabla = "Notas", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Historial de notas", NombreTabla = "NotasHistorial", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Contactos", NombreTabla = "Contactos", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Puntos de muestreo", NombreTabla = "PuntosMuestreo", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Usuarios", NombreTabla = "Usuarios", BaseDatos = "pro", EsPeligrosa = true });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Historial / Auditoría", NombreTabla = "Historial", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Configuración", NombreTabla = "Configuracion", BaseDatos = "pro" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "Registros borrados (tombstones)", NombreTabla = "Borrados", BaseDatos = "pro" });

            // ═══════════ TABLAS DE residencia_ppcl.db ═══════════
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Puntos terminales", NombreTabla = "PpclPuntosTerminales", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Apertura semanal", NombreTabla = "PpclAperturaSemanal", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Purga acumulador", NombreTabla = "PpclPurgaAcumulador", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Turbidez", NombreTabla = "PpclTurbidez", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Cloro y pH", NombreTabla = "PpclCloroPh", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Purga mensual", NombreTabla = "PpclPurgaMensual", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Depósitos AFCH", NombreTabla = "PpclDepositosAfch", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Acumulador y retorno", NombreTabla = "PpclAcumuladorRetorno", BaseDatos = "ppcl" });
            lista.Add(new TablaParaLimpiar { NombreHumano = "PPCL · Incendios", NombreTabla = "PpclIncendios", BaseDatos = "ppcl" });

            // ═══════════ CONTAR FILAS REALES ═══════════
            using var dbPro = App.Database.GetConnection();
            using var dbPpcl = App.PpclDatabase.GetConnection();

            foreach (var t in lista)
            {
                try
                {
                    var conn = t.BaseDatos == "pro" ? dbPro : dbPpcl;
                    t.NumeroFilas = conn.ExecuteScalar<int>($"SELECT COUNT(*) FROM {t.NombreTabla}");
                }
                catch
                {
                    t.NumeroFilas = -1;
                }
            }

            Tablas = new ObservableCollection<TablaParaLimpiar>(lista);

            foreach (var t in Tablas)
            {
                t.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName != nameof(TablaParaLimpiar.Seleccionada)) return;

                    if (!_actualizandoDependencias && t.Seleccionada)
                        MarcarDependencias(t);

                    ActualizarResumen();
                };
            }
            ActualizarResumen();
         

        }

        private void ActualizarResumen()
        {
            var seleccionadas = Tablas.Count(t => t.Seleccionada);
            var totalFilas = Tablas.Where(t => t.Seleccionada).Sum(t => Math.Max(0, t.NumeroFilas));
            ResumenSeleccion = $"{seleccionadas} tabla(s) seleccionada(s) · {totalFilas} fila(s) a borrar";
        }

        [RelayCommand]
        private void SeleccionarTodo()
        {
            foreach (var t in Tablas) t.Seleccionada = true;
            ActualizarResumen();
        }

        [RelayCommand]
        private void DeseleccionarTodo()
        {
            foreach (var t in Tablas) t.Seleccionada = false;
            ActualizarResumen();
        }

        [RelayCommand]
        private async Task LimpiarSeleccionadas()
        {
            var seleccionadas = Tablas.Where(t => t.Seleccionada).ToList();

            if (seleccionadas.Count == 0)
            {
                MensajeEstado = "⚠️ No has seleccionado ninguna tabla.";
                return;
            }

            var advertenciasHuerfanos = new List<string>();
            foreach (var padre in seleccionadas)
            {
                if (DependenciasTablas.TryGetValue(padre.NombreTabla, out var hijas))
                {
                    var faltantes = Tablas
                        .Where(t => hijas.Contains(t.NombreTabla) && !t.Seleccionada && t.NumeroFilas > 0)
                        .Select(t => t.NombreHumano)
                        .ToList();

                    if (faltantes.Count > 0)
                        advertenciasHuerfanos.Add($"• {padre.NombreHumano} → dejará huérfanos en: {string.Join(", ", faltantes)}");
                }
            }

            if (advertenciasHuerfanos.Count > 0)
            {
                var rDep = MessageBox.Show(
                    "⚠️ ADVERTENCIA DE INTEGRIDAD ⚠️\n\nHas desmarcado tablas dependientes con datos:\n\n" +
                    string.Join("\n", advertenciasHuerfanos) + "\n\n¿Quieres continuar igualmente?",
                    "Dependencias sin seleccionar", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

                if (rDep != MessageBoxResult.Yes) { MensajeEstado = "❌ Cancelado por dependencias."; return; }
            }


            var totalFilas = seleccionadas.Sum(t => Math.Max(0, t.NumeroFilas));
            var nombres = string.Join(", ", seleccionadas.Select(t => t.NombreHumano));

            // ── 1. Diálogo de confirmación ──
            var r1 = MessageBox.Show(
                "⚠️⚠️⚠️  ATENCIÓN  ⚠️⚠️⚠️\n\n" +
                $"Se van a BORRAR {totalFilas} fila(s) de {seleccionadas.Count} tabla(s):\n\n" +
                $"{nombres}\n\n" +
                "⚠️ Esta acción NO se puede deshacer desde la app.\n" +
                "Se hará una copia de seguridad automática antes de borrar.\n\n" +
                "¿Estás SEGURO de que quieres continuar?",
                "🧹 Limpiar tablas seleccionadas",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (r1 != MessageBoxResult.Yes)
            {
                MensajeEstado = "❌ Operación cancelada";
                return;
            }

            // ── 2. Confirmación escrita ──
            var texto = PedirConfirmacionEscrita();
            if (texto == null) return;

            if (texto.Trim().ToUpperInvariant() != "BORRAR")
            {
                MensajeEstado = "❌ Texto incorrecto. Operación cancelada.";
                MessageBox.Show(
                    "El texto no coincide.\n\n" +
                    "Debes escribir exactamente:  BORRAR\n\n" +
                    "Operación cancelada por seguridad.",
                    "Cancelado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            // ── 3. Backup de emergencia ──
            MensajeEstado = "🔄 Haciendo backup de emergencia...";
            var rutaBackup = HacerBackupEmergencia();
            if (string.IsNullOrEmpty(rutaBackup))
            {
                MensajeEstado = "❌ No se pudo hacer el backup. Operación abortada.";
                MessageBox.Show(
                    "No se pudo crear la copia de seguridad de emergencia.\n\n" +
                    "La operación se ha ABORTADO para no perder datos.\n\n" +
                    "Revisa el log para más detalles.",
                    "Error crítico",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            // ── 4. Borrado real ──
            try
            {
                MensajeEstado = "🗑️ Borrando datos...";

                await Task.Run(() =>
                {
                    var pro = seleccionadas.Where(t => t.BaseDatos == "pro").ToList();
                    var ppcl = seleccionadas.Where(t => t.BaseDatos == "ppcl").ToList();

                    if (pro.Count > 0)
                    {
                        using var db = App.Database.GetConnection();
                        EjecutarLimpiezaEnConexion(db, pro);
                    }

                    if (ppcl.Count > 0)
                    {
                        using var db = App.PpclDatabase.GetConnection();
                        EjecutarLimpiezaEnConexion(db, ppcl);
                    }
                });


                // ── 5. Registrar en log ──
                try
                {
                    App.Database.RegistrarLog(
                        "BD_LIMPIEZA_PARCIAL",
                        "Sistema",
                        $"Tablas limpiadas: {nombres}. Backup: {rutaBackup}");
                }
                catch { }

                MensajeEstado = "✅ Limpieza completada";
                MessageBox.Show(
                    $"✅ Se han borrado {totalFilas} fila(s) de {seleccionadas.Count} tabla(s).\n\n" +
                    $"📦 Backup guardado en:\n{rutaBackup}",
                    "Limpieza completada",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                _ventana.DialogResult = true;
                _ventana.Close();
            }
            catch (Exception ex)
            {
                MensajeEstado = $"❌ Error: {ex.Message}";
                MessageBox.Show(
                    $"Error al limpiar las tablas:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string? PedirConfirmacionEscrita()
        {
            var ventana = new Window
            {
                Title = "🔒 Confirmación final",
                Width = 480,
                Height = 280,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = _ventana,
                ResizeMode = ResizeMode.NoResize,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(30, 41, 59))
            };

            var panel = new StackPanel { Margin = new Thickness(25) };

            panel.Children.Add(new TextBlock
            {
                Text = "🔒 CONFIRMACIÓN FINAL",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.White,
                Margin = new Thickness(0, 0, 0, 10)
            });

            panel.Children.Add(new TextBlock
            {
                Text = "Para confirmar el borrado, escribe exactamente:",
                FontSize = 13,
                Foreground = System.Windows.Media.Brushes.LightGray,
                Margin = new Thickness(0, 0, 0, 8)
            });

            panel.Children.Add(new TextBlock
            {
                Text = "BORRAR",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.OrangeRed,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 15)
            });

            var txt = new TextBox
            {
                FontSize = 16,
                Padding = new Thickness(8),
                Height = 40,
                Background = System.Windows.Media.Brushes.White
            };
            panel.Children.Add(txt);

            var panelBotones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };

            var btnCancelar = new Button
            {
                Content = "Cancelar",
                Width = 110,
                Height = 35,
                Margin = new Thickness(0, 0, 10, 0),
                Background = System.Windows.Media.Brushes.Gray,
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0)
            };
            btnCancelar.Click += (s, e) => { ventana.DialogResult = false; ventana.Close(); };

            var btnConfirmar = new Button
            {
                Content = "🗑️ BORRAR",
                Width = 130,
                Height = 35,
                Background = System.Windows.Media.Brushes.DarkRed,
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.Bold
            };
            btnConfirmar.Click += (s, e) => { ventana.DialogResult = true; ventana.Close(); };

            panelBotones.Children.Add(btnCancelar);
            panelBotones.Children.Add(btnConfirmar);
            panel.Children.Add(panelBotones);

            ventana.Content = panel;
            txt.Focus();

            var resultado = ventana.ShowDialog();
            return resultado == true ? txt.Text : null;
        }

        private void MarcarDependencias(TablaParaLimpiar tablaPadre)
        {
            if (!DependenciasTablas.TryGetValue(tablaPadre.NombreTabla, out var hijas)) return;

            _actualizandoDependencias = true;
            try
            {
                var marcadasAuto = new List<string>();
                foreach (var nombreHija in hijas)
                {
                    var tablaHija = Tablas.FirstOrDefault(x => x.NombreTabla == nombreHija);
                    if (tablaHija != null && !tablaHija.Seleccionada)
                    {
                        tablaHija.Seleccionada = true;
                        marcadasAuto.Add(tablaHija.NombreHumano);
                    }
                }

                if (marcadasAuto.Count > 0)
                    MensajeEstado = $"⚠️ Al marcar '{tablaPadre.NombreHumano}', se marcaron sus dependientes: {string.Join(", ", marcadasAuto)}.";
            }
            finally
            {
                _actualizandoDependencias = false;
            }
        }

        private static void EjecutarLimpiezaEnConexion(IDbConnection db, List<TablaParaLimpiar> tablas)
        {
            if (db.State != ConnectionState.Open) db.Open();

            db.Execute("PRAGMA foreign_keys = OFF;");
            using var tx = db.BeginTransaction();
            try
            {
                foreach (var t in tablas)
                {
                    db.Execute($"DELETE FROM [{t.NombreTabla}];", transaction: tx);
                    try { db.Execute("DELETE FROM sqlite_sequence WHERE name = @Nombre;", new { Nombre = t.NombreTabla }, transaction: tx); } catch { }
                }
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }
            finally { db.Execute("PRAGMA foreign_keys = ON;"); }
        }



        private string? HacerBackupEmergencia()
        {
            try
            {
                var carpeta = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "ResidenciaMantenimiento", "BackupsEmergencia");

                if (!Directory.Exists(carpeta)) Directory.CreateDirectory(carpeta);

                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var rutaPro = Path.Combine(carpeta, $"EMERGENCIA_PRO_{timestamp}.db");
                var rutaPpcl = Path.Combine(carpeta, $"EMERGENCIA_PPCL_{timestamp}.db");

                var origenPro = App.Database.GetDatabasePath();
                var origenPpcl = Path.Combine(DatabaseService.GetDataFolder(), "residencia_ppcl.db");

                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

                if (File.Exists(origenPro)) File.Copy(origenPro, rutaPro, true);
                if (File.Exists(origenPpcl)) File.Copy(origenPpcl, rutaPpcl, true);

                RotatingFileLogger.Instance.Info($"[LIMPIEZA] Backup parcial: {carpeta}");
                return carpeta;
            }
            catch (Exception ex)
            {
                RotatingFileLogger.Instance.Error($"[LIMPIEZA] Error backup: {ex.Message}");
                return null;
            }
        }
    }
}