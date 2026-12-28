using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace ResidenciaMantenimiento.Services
{
    public class ServidorWebService
    {
        private HttpListener? _listener;
        private readonly int _puertoWeb = 8080;
        private string _htmlContent = "";

        public ServidorWebService(string rutaHtml)
        {
            if (File.Exists(rutaHtml))
                _htmlContent = File.ReadAllText(rutaHtml, Encoding.UTF8);
        }

        public void Iniciar()
        {
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://+:{_puertoWeb}/");  // <-- EL + ES CLAVE
                _listener.Start();

                Task.Run(() =>
                {
                    while (_listener?.IsListening == true)
                    {
                        try
                        {
                            var context = _listener.GetContext();
                            byte[] buffer = Encoding.UTF8.GetBytes(_htmlContent);
                            context.Response.ContentType = "text/html; charset=utf-8";
                            context.Response.ContentLength64 = buffer.Length;
                            context.Response.OutputStream.Write(buffer, 0, buffer.Length);
                            context.Response.OutputStream.Close();
                            context.Response.Close();
                        }
                        catch { }
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Error servidor web: " + ex.Message);
            }
        }

        public void Detener()
        {
            try { _listener?.Stop(); _listener?.Close(); } catch { }
        }
    }
}