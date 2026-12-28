using ResidenciaMantenimiento.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ResidenciaMantenimiento.Views
{
    public partial class NotasView : UserControl
    {
        public NotasView()
        {
            InitializeComponent();
            Loaded += NotasView_Loaded;
        }

        private void NotasView_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is not NotasViewModel vm) return;
            if (vm.NotaSeleccionada == null) return;

            // Diferimos el scroll para que el ItemsControl ya haya generado sus tarjetas
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    // Buscar el contenedor visual de la nota seleccionada
                    var container = NotasItemsControl.ItemContainerGenerator
                        .ContainerFromItem(vm.NotaSeleccionada) as FrameworkElement;

                    if (container != null)
                    {
                        container.BringIntoView();
                    }
                    else
                    {
                        // Fallback: si el contenedor aún no existe, forzar scroll
                        // al primer elemento (raro, pero evita crash)
                        System.Diagnostics.Debug.WriteLine(
                            "[NOTAS] Contenedor no encontrado para la nota seleccionada");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[NOTAS] Error en scroll automático: {ex.Message}");
                }
            }), DispatcherPriority.Loaded);
        }
    }
}