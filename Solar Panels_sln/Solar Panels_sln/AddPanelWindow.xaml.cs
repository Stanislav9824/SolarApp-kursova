using System.Windows;

namespace SolarApp
{
    public partial class AddPanelWindow : Window
    {
        public string CityName { get; private set; }
        public double Latitude { get; private set; }
        public double Longitude { get; private set; }

        public AddPanelWindow() => InitializeComponent();

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(CityBox.Text) &&
                float.TryParse(LatBox.Text, out float lat) &&
                float.TryParse(LonBox.Text, out float lon))
            {
                CityName = CityBox.Text;
                Latitude = lat;
                Longitude = lon;
                DialogResult = true;
            }
            else
            {
                MessageBox.Show("Будь ласка, введіть коректну назву та числові координати!");
            }
        }
    }
}