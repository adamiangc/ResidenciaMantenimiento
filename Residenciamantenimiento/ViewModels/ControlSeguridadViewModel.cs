using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using ResidenciaMantenimiento.Models;
using ResidenciaMantenimiento.Services;
using ResidenciaMantenimiento.Views;
using System;
using System.Collections.ObjectModel;
using System.Windows;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class ControlSeguridadViewModel : ObservableObject
    {
        private readonly DatabaseService _db = App.Database!;

        public ObservableCollection<ControlSeguridadItem> Registros { get; }
            = new ObservableCollection<ControlSeguridadItem>();

        public ControlSeguridadViewModel()
        {
            CargarRegistros();
        }

        private void CargarRegistros()
        {
            Registros.Clear();
            foreach (var item in _db.GetControlSeguridad())
                Registros.Add(item);
        }

        [RelayCommand]
        private void AbrirComprobacion()
        {
            var ventana = new AgregarControlSeguridadWindow
            {
                Owner = Application.Current.MainWindow
            };

            if (ventana.ShowDialog() == true && ventana.Resultado != null)
            {
                var nuevo = ventana.Resultado;
                nuevo.FechaRevision = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                nuevo.Usuario = SessionService.UsuarioActual?.Username ?? "Invitado";

                _db.GuardarControlSeguridad(nuevo);
                CargarRegistros();
            }
        }

        [RelayCommand]
        private void EditarRegistro(ControlSeguridadItem? item)
        {
            if (item == null) return;

            var ventana = new AgregarControlSeguridadWindow(item) // constructor con item
            {
                Owner = Application.Current.MainWindow
            };

            if (ventana.ShowDialog() == true && ventana.Resultado != null)
            {
                var editado = ventana.Resultado;
                editado.Id = item.Id;
                editado.FechaRevision = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                editado.Usuario = SessionService.UsuarioActual?.Username ?? "Invitado";

                _db.GuardarControlSeguridad(editado);
                CargarRegistros();
            }
        }

        [RelayCommand]
        private void EliminarRegistro(ControlSeguridadItem? item)
        {
            if (item == null) return;

            var r = MessageBox.Show(
                $"¿Eliminar la comprobación de la habitación {item.Habitacion}?",
                "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (r != MessageBoxResult.Yes) return;

            _db.EliminarControlSeguridad(item.Id);
            Registros.Remove(item);
        }

        [RelayCommand]
        private void Imprimir()
        {
            if (Registros.Count == 0)
            {
                MessageBox.Show("No hay comprobaciones para imprimir.",
                    "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 1. Generar el PDF en un archivo temporal
            var tempPath = Path.Combine(
                Path.GetTempPath(),
                $"ControlSeguridad_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");

            var svc = new InformesPdfService();
            svc.GenerarPdfControlSeguridad(tempPath);

            if (!File.Exists(tempPath))
            {
                MessageBox.Show("No se pudo generar el PDF.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // 2. Abrir la vista previa existente (ella borra el temporal al cerrarse)
            var preview = new VistaPreviaPdfWindow(
                tempPath,
                titulo: "Control de Seguridad",
                nombreSugerido: $"ControlSeguridad_{DateTime.Now:yyyyMMdd_HHmm}.pdf")
            {
                Owner = Application.Current.MainWindow
            };
            preview.ShowDialog();
        }
    }
}