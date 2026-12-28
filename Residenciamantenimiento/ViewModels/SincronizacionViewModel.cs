using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QRCoder;
using ResidenciaMantenimiento.Services;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace ResidenciaMantenimiento.ViewModels
{
    public partial class SincronizacionViewModel : ObservableObject
    {
        [ObservableProperty] private string _ipLocal = "Desconocida";
        [ObservableProperty] private string _puerto = "9888";
        [ObservableProperty] private string _estadoServidor = "❌ SERVIDOR DETENIDO";
        [ObservableProperty] private bool _isServerRunning = false;
        [ObservableProperty] private string _urlCompleta = "http://?.?.?.?:9888/api/datos";
        [ObservableProperty] private BitmapSource? _qrImageSource;

        private readonly SyncServerService? _syncService;

        public SincronizacionViewModel()
        {
            _syncService = App.SyncServer;
            CargarIpLocal();
            ActualizarEstado();
        }

        private void CargarIpLocal()
        {
            try { IpLocal = SyncServerService.GetLocalIP(); }
            catch { IpLocal = "127.0.0.1"; }

            // La API sigue apuntando a /api/datos para los hilos de fondo
            UrlCompleta = $"http://{IpLocal}:9888/api/datos";

            // CAMBIO: Metemos en el QR SOLAMENTE la IP y el puerto. 
            // Esto evita enlaces rotos en los lectores de QR de los móviles.
            GenerarQR($"{IpLocal}:9888");
        }

        private void GenerarQR(string url)
        {
            try {
                using var qrGenerator = new QRCodeGenerator();
                using var qrData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
                using var qrCode = new BitmapByteQRCode(qrData);
                byte[] bytes = qrCode.GetGraphic(6, new byte[] {0,0,0}, new byte[] {255,255,255});
                using var ms = new MemoryStream(bytes);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = ms;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                QrImageSource = bitmap;
            } catch { QrImageSource = null; }
        }

        private void ActualizarEstado()
        {
            if (_syncService != null)
            {
                IsServerRunning = _syncService.IsRunning;
                EstadoServidor = IsServerRunning ? "✅ SERVIDOR ACTIVO" : "❌ SERVIDOR DETENIDO";
            }
        }

        [RelayCommand]
        private async Task StartServer()
        {
            if (_syncService == null) return;
            _syncService.Start();
            // Esperar hasta que el servidor esté realmente escuchando (máx. 5 seg)
            for (int i = 0; i < 50; i++)
            {
                await Task.Delay(100);
                if (_syncService.IsRunning) break;
            }
            ActualizarEstado();
            CargarIpLocal(); // refrescar IP después de reiniciar
        }

        [RelayCommand]
        private void StopServer()
        {
            if (_syncService != null)
            {
                _syncService.Stop();
                // Pequeña espera para asegurar que se detenga
                System.Threading.Thread.Sleep(200);
                ActualizarEstado();
            }
        }

      

        [RelayCommand]
        private void CopiarIP()
        {
            try { System.Windows.Clipboard.SetText(IpLocal); } catch { }
        }

        [RelayCommand]
        private void CopiarURL()
        {
            try { System.Windows.Clipboard.SetText(UrlCompleta); } catch { }
        }
    }
}
