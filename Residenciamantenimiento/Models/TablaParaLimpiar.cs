using CommunityToolkit.Mvvm.ComponentModel;

namespace ResidenciaMantenimiento.Models
{
    public partial class TablaParaLimpiar : ObservableObject
    {
        [ObservableProperty] private bool _seleccionada;
        [ObservableProperty] private string _nombreHumano = string.Empty;
        [ObservableProperty] private string _nombreTabla = string.Empty;
        [ObservableProperty] private string _baseDatos = "pro";  // "pro" o "ppcl"
        [ObservableProperty] private int _numeroFilas;
        [ObservableProperty] private bool _esPeligrosa;
    }
}