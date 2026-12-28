using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;
using System.Windows;

namespace ResidenciaMantenimiento.Services
{
    public class ExportService
    {
        public static void ExportToCsv<T>(IEnumerable<T> data, string fileNamePrefix)
        {
            try
            {
                var saveFileDialog = new SaveFileDialog
                {
                    FileName = $"{fileNamePrefix}_{DateTime.Now:yyyyMMdd}.csv",
                    DefaultExt = ".csv",
                    Filter = "CSV files (*.csv)|*.csv"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    var sb = new StringBuilder();
                    var properties = typeof(T).GetProperties();

                    // Header
                    var header = new List<string>();
                    foreach (var prop in properties)
                    {
                        header.Add(prop.Name);
                    }
                    sb.AppendLine(string.Join(";", header));

                    // Data
                    foreach (var item in data)
                    {
                        var row = new List<string>();
                        foreach (var prop in properties)
                        {
                            var value = prop.GetValue(item)?.ToString() ?? "";
                            // Escapar punto y coma para no romper el CSV
                            row.Add(value.Replace(";", ","));
                        }
                        sb.AppendLine(string.Join(";", row));
                    }

                    File.WriteAllText(saveFileDialog.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show("Datos exportados correctamente", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al exportar: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}