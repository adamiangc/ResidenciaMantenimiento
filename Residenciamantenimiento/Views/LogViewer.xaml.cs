using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class LogViewer : Window
    {
        private readonly string _logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Residencia", "Logs", "residencia.log");

        public LogViewer() => InitializeComponent();

        private void Refresh_Click(object sender, RoutedEventArgs e) => LoadLog();

        private void LoadLog()
        {
            if (!File.Exists(_logPath))
            {
                LogTextBox.Text = "No hay archivo de log.";
                return;
            }

            // Leer solo las últimas 500 líneas para no saturar memoria
            var lines = File.ReadLines(_logPath);
            var sb = new StringBuilder();
            int count = 0;
            foreach (var line in lines.Reverse())
            {
                sb.Insert(0, line + "\n");
                count++;
                if (count >= 500) break;
            }
            LogTextBox.Text = sb.ToString();
        }

        private void ClearLogFile_Click(object sender, RoutedEventArgs e)
        {
            if (File.Exists(_logPath))
            {
                File.WriteAllText(_logPath, "");
                LogTextBox.Text = "";
            }
        }
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            // Asegurar que se cierra sin problemas
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}