using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace ResidenciaMantenimiento.Services
{
    /// <summary>
    /// Proporciona un CoreWebView2Environment compartido, con UserDataFolder
    /// en %LOCALAPPDATA% para evitar el error "Edge no puede leer ni escribir
    /// en el directorio de datos" cuando la app está instalada en Program Files.
    /// </summary>
    public static class WebView2Helper
    {
        private static CoreWebView2Environment? _sharedEnvironment;
        private static readonly object _lock = new object();

        public static async Task<CoreWebView2Environment> GetEnvironmentAsync()
        {
            if (_sharedEnvironment != null) return _sharedEnvironment;

            lock (_lock)
            {
                if (_sharedEnvironment != null) return _sharedEnvironment;
            }

            // Carpeta con permisos de escritura para el usuario actual
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ResidenciaMantenimiento",
                "WebView2"
            );

            Directory.CreateDirectory(userDataFolder);

            var env = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: userDataFolder,
                options: null
            );

            lock (_lock)
            {
                _sharedEnvironment = env;
            }

            return env;
        }
    }
}