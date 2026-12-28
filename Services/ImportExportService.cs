using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using ResidenciaMantenimiento.Models;

namespace ResidenciaMantenimiento.Services
{
    public class ImportExportService
    {
        private readonly DatabaseService _dbService;

        public ImportExportService()
        {
            _dbService = new DatabaseService();
        }

        // Exportar mantenimientos a JSON
        public void ExportarMantenimientosJSON()
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Filter = "Archivo JSON (*.json)|*.json",
                    DefaultExt = ".json",
                    FileName = $"mantenimientos_export_{DateTime.Now:yyyyMMdd_HHmmss}.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var mantenimientos = _dbService.GetMantenimientosCompletos();
                    
                    var exportContainer = new ExportContainer
                    {
                        FechaExportacion = DateTime.Now,
                        Mantenimientos = mantenimientos.Select(m => new MantenimientoExport
                        {
                            Fecha = m.Fecha != null ? m.Fecha.Value.ToString("yyyy-MM-dd") : string.Empty,
                            Ubicacion = m.NombreUbicacion,
                            Tipo = m.Tipo,
                            Descripcion = m.Descripcion,
                            Tecnico = m.Tecnico,
                            Urgente = m.Urgente ,
                        }).ToList()
                    };

                    var options = new JsonSerializerOptions { WriteIndented = true };
                    var json = JsonSerializer.Serialize(exportContainer, options);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show($"Mantenimientos exportados correctamente:\n{dialog.FileName}", 
                        "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al exportar: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Importar mantenimientos desde JSON
        public void ImportarMantenimientosJSON()
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Filter = "Archivo JSON (*.json)|*.json",
                    Title = "Seleccionar archivo de mantenimientos"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var exportContainer = JsonSerializer.Deserialize<ExportContainer>(json, options);

                    if (exportContainer == null || exportContainer.Mantenimientos.Count == 0)
                    {
                        MessageBox.Show("El archivo no contiene datos válidos", "Error", 
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    int importados = 0;
                    int noImportados = 0;
                    var errores = new List<string>();

                    foreach (var item in exportContainer.Mantenimientos)
                    {
                        try
                        {
                            // Buscar ubicación por nombre
                            var ubicacion = _dbService.GetUbicaciones()
                                .FirstOrDefault(u => u.Nombre == item.Ubicacion);

                            if (ubicacion == null)
                            {
                                noImportados++;
                                errores.Add($"Ubicación no encontrada: {item.Ubicacion}");
                                continue;
                            }

                            var nuevoMantenimiento = new Mantenimiento
                            {
                                Fecha = DateTime.Parse(item.Fecha),
                                UbicacionId = ubicacion.Id,
                                Tipo = item.Tipo,
                                Descripcion = item.Descripcion,
                                Tecnico = item.Tecnico,
                                Urgente = item.Urgente,
                                NombreUbicacion = ubicacion.Nombre
                            };

                            _dbService.AddMantenimiento(nuevoMantenimiento);
                            importados++;
                        }
                        catch (Exception ex)
                        {
                            noImportados++;
                            errores.Add($"Error en registro: {ex.Message}");
                        }
                    }

                    var mensaje = $"Importación completada:\n✅ Importados: {importados}\n❌ No importados: {noImportados}";
                    
                    if (errores.Any() && errores.Count <= 5)
                        mensaje += $"\n\nErrores:\n{string.Join("\n", errores)}";
                    else if (errores.Any())
                        mensaje += $"\n\n{errores.Count} errores ocurridos. Revise el archivo.";

                    MessageBox.Show(mensaje, "Resultado de importación", 
                        MessageBoxButton.OK, importados > 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al importar: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
