using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ResidenciaMantenimiento.Controls
{
    public partial class NumericUpDownControl : UserControl
    {
        // ========== PROPIEDADES DE DEPENDENCIA ==========

        public decimal Value
        {
            get => (decimal)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(decimal), typeof(NumericUpDownControl),
                new FrameworkPropertyMetadata(0m, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnValueChanged));

        public decimal Increment
        {
            get => (decimal)GetValue(IncrementProperty);
            set => SetValue(IncrementProperty, value);
        }

        public static readonly DependencyProperty IncrementProperty =
            DependencyProperty.Register("Increment", typeof(decimal), typeof(NumericUpDownControl),
                new PropertyMetadata(0.1m));

        public decimal MinValue
        {
            get => (decimal)GetValue(MinValueProperty);
            set => SetValue(MinValueProperty, value);
        }

        public static readonly DependencyProperty MinValueProperty =
            DependencyProperty.Register("MinValue", typeof(decimal), typeof(NumericUpDownControl),
                new PropertyMetadata(0m));

        public decimal MaxValue
        {
            get => (decimal)GetValue(MaxValueProperty);
            set => SetValue(MaxValueProperty, value);
        }

        public static readonly DependencyProperty MaxValueProperty =
            DependencyProperty.Register("MaxValue", typeof(decimal), typeof(NumericUpDownControl),
                new PropertyMetadata(100m));

        public int DecimalPlaces
        {
            get => (int)GetValue(DecimalPlacesProperty);
            set => SetValue(DecimalPlacesProperty, value);
        }

        public static readonly DependencyProperty DecimalPlacesProperty =
            DependencyProperty.Register("DecimalPlaces", typeof(int), typeof(NumericUpDownControl),
                new PropertyMetadata(2));

        // Color de fondo para validación
        public string BackgroundColor
        {
            get => (string)GetValue(BackgroundColorProperty);
            set => SetValue(BackgroundColorProperty, value);
        }

        public static readonly DependencyProperty BackgroundColorProperty =
            DependencyProperty.Register("BackgroundColor", typeof(string), typeof(NumericUpDownControl),
                new PropertyMetadata("#FFFFFF"));

        // ========== CONSTRUCTOR ==========
        public NumericUpDownControl()
        {
            InitializeComponent();
            this.DataContext = this;
        }

        // ========== EVENTOS ==========
        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (NumericUpDownControl)d;
            control.txtValor.Text = ((decimal)e.NewValue).ToString($"F{control.DecimalPlaces}");
        }

        private void BtnUp_Click(object sender, RoutedEventArgs e)
        {
            if (Value + Increment <= MaxValue)
                Value += Increment;
            else
                Value = MaxValue;
        }

        private void BtnDown_Click(object sender, RoutedEventArgs e)
        {
            if (Value - Increment >= MinValue)
                Value -= Increment;
            else
                Value = MinValue;
        }

        // Validar que solo se introduzcan números y decimales
        private void TxtValor_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            var textBox = (TextBox)sender;
            string newText = textBox.Text.Insert(textBox.CaretIndex, e.Text);

            // Permitir solo números, punto decimal y signo negativo
            Regex regex = new Regex(@"^[0-9]*(?:\.[0-9]*)?$");
            e.Handled = !regex.IsMatch(newText);
        }

        // Al perder el foco, formatear correctamente
        private void TxtValor_LostFocus(object sender, RoutedEventArgs e)
        {
            if (decimal.TryParse(txtValor.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal result))
            {
                if (result < MinValue) result = MinValue;
                if (result > MaxValue) result = MaxValue;
                Value = result;
            }
            else
            {
                // Si no es válido, restaurar el valor anterior
                txtValor.Text = Value.ToString($"F{DecimalPlaces}");
            }
        }
    }
}