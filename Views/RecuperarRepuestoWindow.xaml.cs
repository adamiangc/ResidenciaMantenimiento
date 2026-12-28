using System.Windows;

namespace ResidenciaMantenimiento.Views
{
    public partial class RecuperarRepuestoWindow : Window
    {
        public string CodigoTexto { get; set; } = "";
        public string InfoStockTexto { get; set; } = "";
        public int StockOriginal { get; set; }
        public int? StockNuevo { get; private set; }

        public RecuperarRepuestoWindow(string codigo, int stock, int minimo)
        {
            InitializeComponent();

            CodigoTexto = $"Recuperar repuesto '{codigo}'";
            InfoStockTexto = $"Stock que tenía cuando se borró: {stock}  ·  Mínimo: {minimo}";
            StockOriginal = stock;
            TxtStock.Text = stock.ToString();
        }

        private void BtnMantener_Click(object sender, RoutedEventArgs e)
        {
            StockNuevo = StockOriginal;
            DialogResult = true;
        }

        private void BtnNuevo_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(TxtStock.Text, out int nuevo) || nuevo < 0)
            {
                MessageBox.Show("Introduce un número válido (mayor o igual que 0).",
                    "Stock inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            StockNuevo = nuevo;
            DialogResult = true;
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}