using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ResidenciaMantenimiento.Services
{
    public class LoggerService : INotifyPropertyChanged
    {
        private static LoggerService? _instance;
        public static LoggerService Instance => _instance ??= new LoggerService();

        public ObservableCollection<string> Mensajes { get; } = new ObservableCollection<string>();

        public void Log(string mensaje)
        {
            string entrada = $"[{DateTime.Now:HH:mm:ss}] {mensaje}";
            // Añadir al principio para que lo nuevo aparezca arriba
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                Mensajes.Insert(0, entrada);
                // Limitar a 100 líneas
                while (Mensajes.Count > 100) Mensajes.RemoveAt(Mensajes.Count - 1);
            });
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}