using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using System.IO;
using System.Net.Http;
using Avalonia.Media.Imaging;
using Avalonia.Threading;


namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    public DateTime Today => DateTime.Today;
    private readonly IAppointmentService _service;
    private readonly IWeatherService _weatherService;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty]
    private DateTime _currentDateTime = DateTime.Now;

    private readonly DispatcherTimer _clockTimer;
    
    private readonly IMenuService _menuService;
    [ObservableProperty] private MenuItem? _todayMenu;
    
    private readonly Action<ViewModelBase> _navigateTo;
    public ObservableCollection<AppointmentItem> DayTreatments { get; } = new();
    public string UserName => UserSession.FullName;

    private readonly DispatcherTimer _weatherTimer;

    [ObservableProperty] private string _temperature = "--C";
    [ObservableProperty] private string _temperatureTomorrow = "--C";
    [ObservableProperty] private string _temperatureInTwoDays = "--C";
    [ObservableProperty] private string _weatherDescription = "Pobieranie.";

    public DashboardViewModel(IAppointmentService service, IWeatherService weatherService, IMenuService menuService, ITreatmentService treatmentService,IGenSchedule genScheduleService, IGenPdfSchedule pdfService,
        Action<ViewModelBase> navigateTo)
    {
        _service = service;
        _weatherService = weatherService;
        _navigateTo = navigateTo;
        _menuService = menuService;
        _pdfService = pdfService;

        _treatmentService = treatmentService;
        _genScheduleService = genScheduleService;
        _ = LoadTreatmentsForToday(Today);
        _ = LoadWeatherAsync();
        _ = LoadMenu();

        _weatherTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        _weatherTimer.Tick += (_, _) => _ = LoadWeatherAsync();
        _weatherTimer.Start();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => CurrentDateTime = DateTime.Now;
        _clockTimer.Start();
    }

    private async Task LoadTreatmentsForToday(DateTime today)
    {
        var items = await _service.GetForDayAsync(today);
        DayTreatments.Clear();
        if (!UserSession.IsEmployee)
        {
            items = items
                .Where(a => a.PatientId == UserSession.UserId)
                .ToList();
        }
        else if (!UserSession.IsAdmin)
        {
            items = items
                .Where(a => a.EmployeeId == UserSession.UserId)
                .ToList();
        }

        foreach (var t in items.OrderBy(t => t.TimeFrom))
        {
            DayTreatments.Add(t);
        }

        IsEmpty = DayTreatments.Count == 0;
    }
    [ObservableProperty] private Bitmap? _weatherIcon;
    [ObservableProperty] private Bitmap? _weatherIconTomorrow;
    [ObservableProperty] private Bitmap? _weatherIconInTwoDays;
    [ObservableProperty] private string _weatherDetails = "";
    [ObservableProperty] private string _weatherTomorrowDetails = "";
    [ObservableProperty] private string _weatherInTwoDaysDetails = "";
    private ITreatmentService _treatmentService;
    private IGenSchedule _genScheduleService;
    private readonly IGenPdfSchedule _pdfService;

    private async Task LoadWeatherAsync()
    {
        try
        {
            var weather = await _weatherService.GetWeather();

            if (weather?.Current?.Condition != null)
            {
                Temperature = $"{weather.Current.TempC}";
                WeatherDescription = weather.Current.Condition.Text;

                // ikonka 
                var iconUrl = weather.Current.Condition.IconUrl;
                if (!string.IsNullOrWhiteSpace(iconUrl))
                {
                    using var httpClient = new HttpClient();

                    async Task<Bitmap?> Icon(string? url)
                    {
                        if (string.IsNullOrWhiteSpace(url)) return null;
                        var bytes = await httpClient.GetByteArrayAsync(url.StartsWith("http") ? url : $"https:{url}");
                        return new Bitmap(new MemoryStream(bytes));
                    }

                    var days = weather.Forecast?.Days;

                    WeatherIcon = await Icon(weather.Current.Condition.IconUrl);
                    WeatherIconTomorrow = await Icon(days?.ElementAtOrDefault(1)?.Day?.Condition?.IconUrl);
                    WeatherIconInTwoDays = await Icon(days?.ElementAtOrDefault(2)?.Day?.Condition?.IconUrl);
                }

                var forecastDays = weather.Forecast?.Days;
                
                if (forecastDays != null)
                {
                    var todayForecast = forecastDays.FirstOrDefault()?.Day;
                    if (todayForecast != null)
                    {
                        WeatherDetails = $"Min: {todayForecast.MinTempC}°C | Max: {todayForecast.MaxTempC}°C | 🌧 Opady: {todayForecast.DailyChanceOfRain}%";
                    }

                    if (forecastDays.Count > 1 && forecastDays[1]?.Day != null)
                    {
                        TemperatureTomorrow = $"{forecastDays[1].Day.MaxTempC}";
                        WeatherTomorrowDetails = $"Min: {forecastDays[1].Day.MinTempC}°C | Max: {forecastDays[1].Day.MaxTempC}°C | 🌧 Opady: {forecastDays[1].Day.DailyChanceOfRain}%";
                    }
                    if (forecastDays.Count > 2 && forecastDays[2]?.Day != null)
                    {
                        TemperatureInTwoDays = $"{forecastDays[2].Day.MaxTempC}";
                        WeatherInTwoDaysDetails = $"Min: {forecastDays[2].Day.MinTempC}°C | Max: {forecastDays[2].Day.MaxTempC}°C | 🌧 Opady: {forecastDays[2].Day.DailyChanceOfRain}%";
                    }
                }
            }
            else
            {
                WeatherDescription = "Brak sekcji 'current' w danych z serwera";
                Temperature = "--";
                TemperatureTomorrow = "--";
                TemperatureInTwoDays = "--";
                WeatherDetails = "";
            }
        }
        catch (Exception ex)
        {
            WeatherDescription = $"Błąd: {ex.Message}";
            Console.WriteLine($"[DashboardViewModel] Błąd pobierania pogody: {ex}");
        }
    }

    private async Task LoadMenu()
    {
        try
        {
            var menu = await _menuService.GetMenu();
        
            if (menu != null)
            {
                using var httpClient = new HttpClient();
            
                var breakfastImageTask = DownloadImage(httpClient, menu.Breakfast.ImageUrl);
                var lunchImageTask = DownloadImage(httpClient, menu.Lunch.ImageUrl);
                var dinnerImageTask = DownloadImage(httpClient, menu.Dinner.ImageUrl);

                await Task.WhenAll(breakfastImageTask, lunchImageTask, dinnerImageTask);

                menu.Breakfast.Image = await breakfastImageTask;
                menu.Lunch.Image = await lunchImageTask;
                menu.Dinner.Image = await dinnerImageTask;
            }

            TodayMenu = menu;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DashboardViewModel] Błąd pobierania jadłospisu: {ex}");
        }
    }

    private async Task<Bitmap?> DownloadImage(HttpClient client, string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
    
        try
        {
            var bytes = await client.GetByteArrayAsync(url);
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        }
        catch
        {
            return null; 
        }
    }




    [RelayCommand]
    private void NavigateToCalendar()
    {
        _navigateTo(new CalendarViewModel(
            _service,
            _treatmentService,
            _genScheduleService,
            _pdfService,
            _navigateTo
        ));
    }
}