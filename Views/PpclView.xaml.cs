using Microsoft.Win32;
using ResidenciaMantenimiento.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;


namespace ResidenciaMantenimiento.Views
{
    public partial class PpclView : UserControl
    {
        private InformesPpclService _informesService;
        private ViewModels.PpclViewModel? ViewModel => DataContext as ViewModels.PpclViewModel;
        public PpclView()
        {
            InitializeComponent();
            _informesService = new InformesPpclService();
        }

        // ========== VISTA PREVIA ==========
        private async void BtnVistaPrevia_Click(object sender, RoutedEventArgs e)
        {
            var vm = ViewModel;
            if (vm == null)
            {
                MessageBox.Show("No hay datos para mostrar.", "Aviso");
                return;
            }

            var mes = vm.MesSeleccionado;
            if (string.IsNullOrWhiteSpace(mes))
            {
                MessageBox.Show("Selecciona un mes.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Window? ventanaProgreso = null;
            try
            {
                // Guardar cambios pendientes sin bloquear
                try { vm.GuardarTodoCommand?.Execute(null); } catch { }

                var tempPdf = Path.Combine(Path.GetTempPath(), $"PPCL_preview_{Guid.NewGuid():N}.pdf");

                ventanaProgreso = CrearVentanaProgreso("Generando vista previa del PPCL...");
                ventanaProgreso.Show();

                // Guardar referencias locales (por si ViewModel cambia)
                var operario = vm.Operario ?? "";
                var firma = vm.FirmaResponsable ?? "";

                // Generar PDF en background (QuestPDF es CPU-bound y bloquea la UI)
                await Task.Run(() =>
                {
                    var servicio = new PpclReportService();
                    servicio.GenerarPdf(tempPdf, mes, operario, firma);
                });

                ventanaProgreso.Close();
                ventanaProgreso = null;

                // Abrir visor
                var visor = new PpclPdfViewerWindow(tempPdf, onGuardarComo: () =>
                {
                    BtnExportar_Click(this, new RoutedEventArgs());
                })
                {
                    Owner = Window.GetWindow(this)
                };
                visor.ShowDialog();
            }
            catch (Exception ex)
            {
                ventanaProgreso?.Close();
                MessageBox.Show($"Error al generar la vista previa:\n\n{ex.Message}\n\n{ex.StackTrace}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        // ========== EXPORTAR ==========
        private void BtnExportar_Click(object sender, RoutedEventArgs e)
        {
            // 🆕 Guardar ViewModel en variable local para que el compilador confíe en él
            var vm = ViewModel;
            if (vm == null)
            {
                MessageBox.Show("No hay datos para exportar.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var mes = vm.MesSeleccionado;
            if (string.IsNullOrWhiteSpace(mes))
            {
                MessageBox.Show("Selecciona un mes antes de exportar.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var saveDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Documento PDF|*.pdf",
                FileName = $"PPCL_{mes}_{DateTime.Now:yyyyMMdd}.pdf"
            };

            if (saveDialog.ShowDialog() != true) return;

            try
            {
                // Ventana de progreso (reutiliza la existente)
                var ventanaProgreso = CrearVentanaProgreso("Generando PDF del PPCL...");
                ventanaProgreso.Show();

                // 🆕 Guardamos también operario/firma en locales, por seguridad
                var operario = vm.Operario ?? "";
                var firma = vm.FirmaResponsable ?? "";

                Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        // Guardar cambios pendientes
                        try { vm.GuardarTodoCommand?.Execute(null); }
                        catch { /* no bloquear por esto */ }

                        // Generar PDF con QuestPDF
                        var servicio = new PpclReportService();
                        servicio.GenerarPdf(
                            saveDialog.FileName,
                            mes,
                            operario,
                            firma);

                        ventanaProgreso.Close();

                        // Ofrecer abrir el PDF
                        var abrir = MessageBox.Show(
                            $"✅ PDF generado correctamente.\n\n{saveDialog.FileName}\n\n¿Quieres abrirlo ahora?",
                            "Exportar PDF",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Information);

                        if (abrir == MessageBoxResult.Yes)
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = saveDialog.FileName,
                                UseShellExecute = true
                            });
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ventanaProgreso.Close();
                        MessageBox.Show($"Error al generar PDF: {ex.Message}", "Error",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                });
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void BtnExportarExcel_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel is null) return;   // ← protección

            var saveDialog = new SaveFileDialog
            {
                Filter = "Archivo Excel|*.xlsx",
                FileName = $"PPCL_{ViewModel.MesSeleccionado}_{DateTime.Now:yyyyMMdd}.xlsx"
            };
            if (saveDialog.ShowDialog() == true)
            {
                _informesService.ExportarExcel(saveDialog.FileName, ViewModel.MesSeleccionado);
                MessageBox.Show("Archivo Excel generado correctamente.", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // ============================================================
        // 📥 IMPORTAR PPCL · lee ppcl_pendientes\ e impacta en la BD
        // ============================================================
        private void BtnImportarPpcl_Click(object sender, RoutedEventArgs e)
        {
            // 🆕 Guardar ViewModel en variable local para que el compilador confíe en él
            var vm = ViewModel;
            if (vm == null)
            {
                MessageBox.Show("No hay datos para importar.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // 1. Comprobar pendientes
                var carpeta = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Residencia", "ppcl_pendientes");
                System.IO.Directory.CreateDirectory(carpeta);

                var archivos = System.IO.Directory.GetFiles(carpeta, "*.txt");
                if (archivos.Length == 0)
                {
                    MessageBox.Show(
                        "No hay archivos PPCL pendientes en:\n" +
                        @"C:\ProgramData\Residencia\ppcl_pendientes\",
                        "📥 Importar PPCL", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // 2. Preview del primer archivo (el más antiguo)
                var primerArchivo = archivos
                    .OrderBy(f => System.IO.File.GetLastWriteTime(f))
                    .First();

                var previewSvc = new PpclPreviewService();
                var preview = previewSvc.ConstruirDesdeTxt(
                    primerArchivo, System.IO.Path.GetFileName(primerArchivo));

                if (archivos.Length > 1)
                    preview.Subtitulo += $"  ·  (+{archivos.Length - 1} archivo(s) más que también se importarán)";

                var ventana = new PpclPreviewWindow(preview, $"📥 Confirmar e importar ({archivos.Length})")
                {
                    Owner = Window.GetWindow(this)
                };
                ventana.ShowDialog();

                if (!ventana.Confirmado)
                    return;

                // 🆕 Si el usuario editó operario/firma en el preview, actualizar el ViewModel
                if (!string.IsNullOrWhiteSpace(ventana.OperarioEditado))
                    vm.Operario = ventana.OperarioEditado;
                if (!string.IsNullOrWhiteSpace(ventana.FirmaEditada))
                    vm.FirmaResponsable = ventana.FirmaEditada;

                // 3. Importar de verdad
                var servicio = new PpclImportService();
                var res = servicio.ImportarTodos();

                var sb = new System.Text.StringBuilder();
                sb.AppendLine(res.Resumen);
                sb.AppendLine();

                if (res.Detalles.Count > 0)
                {
                    sb.AppendLine("✅ Importados:");
                    foreach (var d in res.Detalles) sb.AppendLine("  · " + d);
                    sb.AppendLine();
                }

                if (res.Errores.Count > 0)
                {
                    sb.AppendLine("⚠️ Incidencias:");
                    foreach (var err in res.Errores) sb.AppendLine("  · " + err);
                    sb.AppendLine();
                }

                sb.AppendLine("👉 Pulsa '🔄 Recargar desde BD' para ver los datos en pantalla.");

                MessageBox.Show(sb.ToString(),
                    "📥 Importar PPCL", MessageBoxButton.OK,
                    res.Errores.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show("Error al importar PPCL:\n" + ex.Message,
                    "❌ Importar PPCL", MessageBoxButton.OK, MessageBoxImage.Error);
                RotatingFileLogger.Instance.Error($"[PPCL-IMPORT-UI] {ex.Message}");
            }
        }
        // ============================================================
        // 📤 EXPORTAR AL MÓVIL · genera un .txt en ppcl_para_movil\
        // ============================================================
        private void BtnExportarMovil_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null)
            {
                MessageBox.Show("No hay datos para exportar.",
                    "📤 Exportar al móvil", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var mes = ViewModel.MesSeleccionado;
            if (string.IsNullOrWhiteSpace(mes))
            {
                MessageBox.Show("Selecciona un mes antes de exportar.",
                    "📤 Exportar al móvil", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // 1. Guardar cambios pendientes
                try { ViewModel.GuardarTodoCommand?.Execute(null); }
                catch (System.Exception exGuardar)
                {
                    RotatingFileLogger.Instance.Error(
                        $"[PPCL-EXPORT-UI] No se pudo guardar antes de exportar: {exGuardar.Message}");
                }

                // 2. Construir preview
                var previewSvc = new PpclPreviewService();
                var preview = previewSvc.ConstruirDesdeBD(
                    mes, ViewModel.Operario ?? "", ViewModel.FirmaResponsable ?? "");

                // 3. Mostrar ventana
                var ventana = new PpclPreviewWindow(preview, "📤 Confirmar y exportar")
                {
                    Owner = Window.GetWindow(this)
                };
                ventana.ShowDialog();

                if (!ventana.Confirmado)
                    return;

                // 🆕 Si el usuario editó operario/firma en el preview, actualizar el ViewModel
                if (!string.IsNullOrWhiteSpace(ventana.OperarioEditado))
                    ViewModel.Operario = ventana.OperarioEditado;
                if (!string.IsNullOrWhiteSpace(ventana.FirmaEditada))
                    ViewModel.FirmaResponsable = ventana.FirmaEditada;

                // 4. Exportar de verdad
                var servicio = new PpclExportService();
                var res = servicio.ExportarMes(
                    mes, ViewModel.Operario ?? "", ViewModel.FirmaResponsable ?? "");

                if (!res.Ok)
                {
                    MessageBox.Show(
                        "❌ Error al exportar:\n" + (res.Error ?? "desconocido"),
                        "📤 Exportar al móvil", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("✅ Exportado al móvil correctamente.");
                sb.AppendLine();
                sb.AppendLine($"📅 Mes:     {res.Mes}");
                sb.AppendLine($"📄 Archivo: {res.NombreArchivo}");
                sb.AppendLine($"📏 Tamaño:  {res.Bytes} bytes");
                if (res.ArchivosBorrados > 0)
                    sb.AppendLine($"🗑️ Borrados {res.ArchivosBorrados} archivo(s) previo(s) del mismo mes");
                sb.AppendLine();
                sb.AppendLine("📊 Filas exportadas:");
                foreach (var d in res.Detalles) sb.AppendLine("  · " + d);
                sb.AppendLine();
                sb.AppendLine("Ruta:");
                sb.AppendLine(res.RutaCompleta);

                MessageBox.Show(sb.ToString(),
                    "📤 Exportar al móvil", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show("Error al exportar al móvil:\n" + ex.Message,
                    "❌ Exportar al móvil", MessageBoxButton.OK, MessageBoxImage.Error);
                RotatingFileLogger.Instance.Error($"[PPCL-EXPORT-UI] {ex.Message}");
            }
        }

        // ========== VENTANA DE PROGRESO REUTILIZABLE ==========
        private Window CrearVentanaProgreso(string mensaje)
        {
            var ventana = new Window
            {
                Title = "Procesando...",
                Width = 380,
                Height = 130,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow,
                Background = Brushes.White,
                Content = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = Brushes.White,
                    Padding = new Thickness(20),
                    Child = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock
                            {
                                Text = mensaje,
                                FontSize = 13,
                                FontWeight = FontWeights.Medium,
                                TextWrapping = TextWrapping.Wrap,
                                Margin = new Thickness(0, 0, 0, 15),
                                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59))
                            },
                            new ProgressBar
                            {
                                IsIndeterminate = true,
                                Height = 8,
                                Foreground = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                                Background = new SolidColorBrush(Color.FromRgb(226, 232, 240))
                            }
                        }
                    }
                }
            };
            return ventana;
        }

        private void SoloNumeros_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            e.Handled = !System.Text.RegularExpressions.Regex.IsMatch(e.Text, @"^[0-9.,]+$");
        }

        // ═══════════════════════════════════════════════════════
        //  🆕 Marcar cambios sin guardar al editar una celda
        // ═══════════════════════════════════════════════════════
        private void PpclGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (DataContext is ViewModels.PpclViewModel vm)
            {
                vm.HayCambiosSinGuardar = true;
            }
        }



        // Eventos de navegación
        private void IrAPuntosTerminales(object sender, RoutedEventArgs e) => TabPuntosTerminales.IsSelected = true;
        private void IrAAperturaSemanal(object sender, RoutedEventArgs e) => TabAperturaSemanal.IsSelected = true;
        private void IrAPurgaAcumulador(object sender, RoutedEventArgs e) => TabPurgaAcumulador.IsSelected = true;
        private void IrATurbidez(object sender, RoutedEventArgs e) => TabTurbidez.IsSelected = true;
        private void IrACloroPh(object sender, RoutedEventArgs e) => TabCloroPh.IsSelected = true;
        private void IrAPurgaMensual(object sender, RoutedEventArgs e) => TabPurgaMensual.IsSelected = true;
        private void IrADepositosAfch(object sender, RoutedEventArgs e) => TabDepositosAfch.IsSelected = true;
        private void IrAAcumuladorRetorno(object sender, RoutedEventArgs e) => TabAcumuladorRetorno.IsSelected = true;
        private void IrAIncendios(object sender, RoutedEventArgs e) => TabIncendios.IsSelected = true;
        private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

        
    }
}