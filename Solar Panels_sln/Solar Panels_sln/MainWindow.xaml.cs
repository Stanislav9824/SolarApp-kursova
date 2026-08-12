using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SolarApp
{
    // Клас для структури JSON (повинен збігатися з іменами в JSON файлі)
    public class PanelConfig
    {
        public string City { get; set; }
        public double Lat { get; set; }
        public double Lon { get; set; }
        public double CanvasX { get; set; }
        public double CanvasY { get; set; }
        public float Tilt { get; set; }
    }

    public partial class MainWindow : Window
    {
        private List<Button> _allButtons = new List<Button>();
        private Button _selectedButton;
        private float _globalDiff;
        private bool _isWaitingForClick = false;
        private PanelConfig _pendingPanel;

        public MainWindow()
        {
            InitializeComponent();
            LoadPanels();
        }

        private void LoadPanels()
        {
            string directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources");
            string filePath = Path.Combine(directoryPath, "panels.json");

            if (!Directory.Exists(directoryPath)) Directory.CreateDirectory(directoryPath);

            if (!File.Exists(filePath))
            {
                // Дефолтні дані, якщо файлу немає
                var defaultPanels = new[]
                {
                    new { City = "Львів", Lat = 49.84, Lon = 24.03, CanvasX = 89.0, CanvasY = 224.0, Tilt = 40.0f },
                    new { City = "Київ", Lat = 50.45, Lon = 30.52, CanvasX = 365.0, CanvasY = 203.0, Tilt = 20.0f },
                    new { City = "Запоріжжя", Lat = 47.83, Lon = 35.13, CanvasX = 593.0, CanvasY = 351.0, Tilt = 10.0f },
                    new { City = "Харків", Lat = 49.99, Lon = 36.23, CanvasX = 634.0, CanvasY = 213.0, Tilt = 35.0f },
                    new { City = "Одеса", Lat = 46.48, Lon = 30.72, CanvasX = 382.0, CanvasY = 443.0, Tilt = 15.0f }
                };

                string defaultJson = JsonSerializer.Serialize(defaultPanels, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                });
                File.WriteAllText(filePath, defaultJson);
            }

            try
            {
                string json = File.ReadAllText(filePath);
                var savedPanels = JsonSerializer.Deserialize<List<PanelConfig>>(json);

                if (savedPanels != null)
                {
                    foreach (var p in savedPanels)
                    {
                        CreatePanelButton(p.CanvasX, p.CanvasY, p.City, (float)p.Lat, (float)p.Lon, p.Tilt);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка завантаження JSON: " + ex.Message);
            }
        }

        // Додав lat та lon у параметри, щоб вони потрапляли в Tag
        private void CreatePanelButton(double x, double y, string city, float lat, float lon, float tilt)
        {
            var btn = new Button
            {
                Width = 70,
                Height = 50,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Content = new Image
                {
                    Source = new BitmapImage(new Uri("pack://application:,,,/Resources/solar_panel.png")),
                    Width = 70
                }
            };

            Canvas.SetLeft(btn, x);
            Canvas.SetTop(btn, y);

            var rng = new Random();
            btn.Tag = new Dictionary<string, object>
            {
                { "City", city },
                { "Lat", lat },
                { "Lon", lon },
                { "Tilt", tilt },
                { "DesiredTilt", (float)rng.Next(15, 45) },
                { "LocalTemperature", 20f },
                { "LocalCloudness", (byte)0 },
                { "Efficiency", 0f },
                { "StartEfficiency", -1f },
                { "WasEdited", false }
            };

            btn.Click += SolarPanel_Click;
            MapCanvas.Children.Add(btn);
            _allButtons.Add(btn);
        }

        private void SaveCurrentPanels()
        {
            try
            {
                var configs = _allButtons.Select(btn => {
                    var d = (Dictionary<string, object>)btn.Tag;
                    return new PanelConfig
                    {
                        City = d["City"].ToString(),
                        Lat = Convert.ToDouble(d["Lat"], CultureInfo.InvariantCulture),
                        Lon = Convert.ToDouble(d["Lon"], CultureInfo.InvariantCulture),
                        CanvasX = Canvas.GetLeft(btn),
                        CanvasY = Canvas.GetTop(btn),
                        Tilt = (float)d["Tilt"]
                    };
                }).ToList();

                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources");
                string path = Path.Combine(dir, "panels.json");

                var options = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
                File.WriteAllText(path, JsonSerializer.Serialize(configs, options));
            }
            catch (Exception ex) { MessageBox.Show("Помилка збереження: " + ex.Message); }
        }

        private async void SolarPanel_Click(object sender, RoutedEventArgs e)
        {
            _selectedButton = sender as Button;
            var data = (Dictionary<string, object>)_selectedButton.Tag;

            SelectionHintText.Visibility = Visibility.Collapsed;
            TiltControlGroup.Visibility = Visibility.Visible;
            TiltBox.Text = data["Tilt"].ToString();
            ResultText.Text = $"Отримуємо погоду для {data["City"]}...";

            await Task.Run(() => FetchWeatherAndCalculate(data));

            UpdateInfoDisplay(data);
            UpdateGlobalStats();
        }

        private void DeletePanel_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedButton == null) return;

            var data = (Dictionary<string, object>)_selectedButton.Tag;
            string city = data["City"].ToString();

            var result = MessageBox.Show($"Ви дійсно хочете видалити сонячну панель у м. {city}?",
                                         "Підтвердження видалення",
                                         MessageBoxButton.YesNo,
                                         MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                MapCanvas.Children.Remove(_selectedButton);
                _allButtons.Remove(_selectedButton);
                TiltControlGroup.Visibility = Visibility.Collapsed;
                SelectionHintText.Visibility = Visibility.Visible;
                SelectionHintText.Text = "💡 Панель видалено";
                _selectedButton = null;

                UpdateGlobalStats();
                SaveCurrentPanels();
            }
        }

        private void AddSolarPanelButton_Click(object sender, RoutedEventArgs e)
        {
            AddPanelWindow dialog = new AddPanelWindow { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                _pendingPanel = new PanelConfig
                {
                    City = dialog.CityName,
                    Lat = dialog.Latitude,
                    Lon = dialog.Longitude,
                    Tilt = 0
                };
                _isWaitingForClick = true;
                SelectionHintText.Text = "🎯 Клікніть на карту, щоб поставити панель";
                SelectionHintText.Foreground = Brushes.LimeGreen;
                SelectionHintText.Visibility = Visibility.Visible;
                TiltControlGroup.Visibility = Visibility.Collapsed;
            }
        }

        private void MapCanvas_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!_isWaitingForClick || _pendingPanel == null) return;

            var pos = e.GetPosition(MapCanvas);
            double x = pos.X - 35;
            double y = pos.Y - 25;

            CreatePanelButton(x, y, _pendingPanel.City, (float)_pendingPanel.Lat, (float)_pendingPanel.Lon, _pendingPanel.Tilt);
            SaveCurrentPanels();

            _isWaitingForClick = false;
            SelectionHintText.Text = "✅ Панель додано!";
            SelectionHintText.Foreground = Brushes.Orange;
            _pendingPanel = null;
        }

        private void FetchWeatherAndCalculate(Dictionary<string, object> data)
        {
            try
            {
                float lat = Convert.ToSingle(data["Lat"], CultureInfo.InvariantCulture);
                float lon = Convert.ToSingle(data["Lon"], CultureInfo.InvariantCulture);

                string url = $"https://api.open-meteo.com/v1/forecast?latitude={lat.ToString(CultureInfo.InvariantCulture)}&longitude={lon.ToString(CultureInfo.InvariantCulture)}&current_weather=true&hourly=cloudcover";

                using (HttpClient client = new HttpClient())
                {
                    var response = client.GetStringAsync(url).Result;
                    using (JsonDocument doc = JsonDocument.Parse(response))
                    {
                        var root = doc.RootElement;
                        float temp = (float)root.GetProperty("current_weather").GetProperty("temperature").GetDouble();
                        byte clouds = (byte)root.GetProperty("hourly").GetProperty("cloudcover")[0].GetInt32();

                        data["LocalTemperature"] = temp;
                        data["LocalCloudness"] = clouds;

                        float currentEff = CalculateEfficiency(temp, clouds, (float)data["Tilt"], (float)data["DesiredTilt"]);
                        data["Efficiency"] = currentEff;
                        if ((float)data["StartEfficiency"] < 0) data["StartEfficiency"] = currentEff;
                    }
                }
            }
            catch { Dispatcher.Invoke(() => ResultText.Text = "Помилка API погоди!"); }
        }

        private float CalculateEfficiency(float temp, byte clouds, float tilt, float desiredTilt)
        {
            float baseEff = 100f;
            baseEff -= Math.Abs(25 - temp) * 0.5f;
            baseEff -= clouds * 0.5f;
            baseEff -= Math.Abs(desiredTilt - tilt) * 2.0f;
            return Math.Max(0, baseEff);
        }

        private void UpdateInfoDisplay(Dictionary<string, object> data)
        {
            Dispatcher.Invoke(() => {
                float current = (float)data["Efficiency"];
                float start = (float)data["StartEfficiency"];
                float localDiff = current - start;

                ResultText.Text = $"📍 Місто: {data["City"]}\n🌡 Темп: {data["LocalTemperature"]}°C\n☁️ Хмарність: {data["LocalCloudness"]}%\n📐 Нахил: {data["Tilt"]}°\n⚡ Ефективність: {current:F2}%";

                if (!(bool)data["WasEdited"])
                {
                    ImprovementText.Text = "💡 Спробуйте змінити кут!";
                    ImprovementText.Foreground = Brushes.Orange;
                }
                else
                {
                    ImprovementText.Text = localDiff >= 0 ? $"📈 Покращено на: +{localDiff:F2}%" : $"📉 Впало на: {localDiff:F2}%";
                    ImprovementText.Foreground = localDiff >= 0 ? Brushes.LimeGreen : Brushes.Tomato;
                }
            });
        }

        private void UpdateGlobalStats()
        {
            var active = _allButtons.Select(b => (Dictionary<string, object>)b.Tag).Where(d => (float)d["StartEfficiency"] >= 0).ToList();
            if (active.Count == 0) return;

            float avgCurrent = active.Average(d => (float)d["Efficiency"]);
            float avgStart = active.Average(d => (float)d["StartEfficiency"]);
            _globalDiff = avgCurrent - avgStart;

            GlobalEffText.Text = $"Середня ефективність: {avgCurrent:F2}%";
            GlobalImprovementText.Text = _globalDiff >= 0 ? $"Покращення: +{_globalDiff:F2}%" : $"Деградація: {_globalDiff:F2}%";
            GlobalImprovementText.Foreground = _globalDiff >= 0 ? Brushes.LimeGreen : Brushes.Tomato;
        }

        private void SetTilt_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedButton == null || !float.TryParse(TiltBox.Text, out float newTilt)) return;

            var data = (Dictionary<string, object>)_selectedButton.Tag;
            data["Tilt"] = newTilt;
            data["WasEdited"] = true;
            data["Efficiency"] = CalculateEfficiency((float)data["LocalTemperature"], (byte)data["LocalCloudness"], newTilt, (float)data["DesiredTilt"]);

            UpdateInfoDisplay(data);
            UpdateGlobalStats();
            SaveCurrentPanels();
        }

        private void Finish_Click(object sender, RoutedEventArgs e)
        {
            if (_globalDiff <= 0)
            {
                MessageBox.Show("Потрібно покращити ефективність системи!");
                return;
            }
            MessageBox.Show($"Чудова робота! Результат: +{_globalDiff:F2}%");
            Application.Current.Shutdown();
        }
    }
}