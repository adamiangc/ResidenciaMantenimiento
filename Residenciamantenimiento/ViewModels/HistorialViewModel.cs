using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ResidenciaMantenimiento.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using ResidenciaMantenimiento.Views;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class HistorialViewModel : ObservableObject
    {
        private readonly Services.DatabaseService _db;
        private List<Mantenimiento> _todasLasTareas = new();

        [ObservableProperty] private ObservableCollection<Mantenimiento> _listaHistorial = new();
        [ObservableProperty] private string _textoBusqueda = string.Empty;

        // Inicializamos con un rango "infinito" para que al entrar se vea TODO
        [ObservableProperty] private DateTime? _fechaDesde = null;
        [ObservableProperty] private DateTime? _fechaHasta = null;
        [ObservableProperty]
        private bool _soloFinalizados = true; // Por defecto marcado

        public HistorialViewModel()
        {
            _db = App.Database;
            // Al arrancar, cargamos todo sin restricciones de fecha
            CargarHistorial();
        }

        [RelayCommand]
        public void CargarHistorial()
        {
            // 1. Traemos TODO de la base de datos (sin filtrar por estado aquí)
            var listaBase = _db.GetMantenimientosCompletos();

            if (listaBase == null) return;

            // 2. Lo guardamos en la lista global ordenada por fecha
            _todasLasTareas = listaBase
                                .OrderByDescending(t => t.Fecha)
                                .ToList();

            // 3. Aplicamos el filtro (asegúrate de que FiltrarHistorial maneje fechas nulas)
            FiltrarHistorial();
        }

        // Botón para limpiar filtros y volver a ver todo
        [RelayCommand]
        private void LimpiarFiltros()
        {
            TextoBusqueda = string.Empty;
            FechaDesde = null;
            FechaHasta = null;
            FiltrarHistorial();
        }

        [RelayCommand]
        private void MostrarDetalle(Mantenimiento m)
        {
            if (m == null) return;
            DetalleMantenimientoWindow.ShowDetalle(m);
        }

        partial void OnTextoBusquedaChanged(string value) => FiltrarHistorial();
        partial void OnFechaDesdeChanged(DateTime? value) => FiltrarHistorial();
        partial void OnFechaHastaChanged(DateTime? value) => FiltrarHistorial();

        // Este método se activa solo al cambiar el valor del CheckBox
        partial void OnSoloFinalizadosChanged(bool value)
        {
            FiltrarHistorial();
        }

        private void FiltrarHistorial()
        {
            // 1. Limpieza de seguridad del texto
            var texto = (TextoBusqueda ?? "").ToLower();

            // 2. Aplicar los filtros sobre la lista base
            var filtrados = _todasLasTareas.Where(t =>
                // FILTRO DE TEXTO (Descripción, Técnico o Ubicación)
                (string.IsNullOrEmpty(texto) ||
                 (t.NombreUbicacion?.ToLower().Contains(texto) ?? false) ||
                 (t.Descripcion?.ToLower().Contains(texto) ?? false) ||
                 (t.Tecnico?.ToLower().Contains(texto) ?? false)) &&

                // FILTRO DE FECHAS
                (!FechaDesde.HasValue || (t.Fecha.HasValue && t.Fecha.Value.Date >= FechaDesde.Value.Date)) &&
                (!FechaHasta.HasValue || (t.Fecha.HasValue && t.Fecha.Value.Date <= FechaHasta.Value.Date)) &&

                // FILTRO DEL CHECKBOX: 
                // Si SoloFinalizados es true, el estado DEBE ser "Finalizado".
                // Si SoloFinalizados es false, no aplica restricción (deja pasar todos).
                (!SoloFinalizados || t.Estado == "Finalizado")

            ).ToList();

            // 3. Refrescar la colección visual
            ListaHistorial.Clear();
            foreach (var t in filtrados)
            {
                ListaHistorial.Add(t);
            }
        }

        [RelayCommand]
        private void IrAInforme()
        {
            // 🆕 Si la lista visible está vacía, avisar y no navegar
            if (ListaHistorial == null || ListaHistorial.Count == 0)
            {
                MessageBox.Show(
                    "No hay tareas en el Historial con los filtros actuales.\n\n" +
                    "Ajusta el rango de fechas o desmarca 'Ver solo finalizados' " +
                    "antes de generar el informe.",
                    "Sin datos",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            // 🆕 Si el usuario no puso fechas, dejamos null → el informe trae TODO
            VariablesGlobales.FechaInicioFiltro = FechaDesde;
            VariablesGlobales.FechaFinFiltro = FechaHasta;
            VariablesGlobales.InformePorDefecto = "Listado de Mantenimientos";
            VariablesGlobales.SoloFinalizadosInforme = SoloFinalizados;
            VariablesGlobales.DebeCargarAutomaticamente = true;

            if (Application.Current.MainWindow.DataContext is MainViewModel mainVM)
            {
                mainVM.CurrentView = new InformesViewModel();
            }
        }
    }
}