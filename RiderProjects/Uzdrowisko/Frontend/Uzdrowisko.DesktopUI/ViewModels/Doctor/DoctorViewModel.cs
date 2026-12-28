using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;
namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class DoctorViewModel : ViewModelBase
{
    private readonly IPatientService _patientService;
    private readonly IEmployeeService _employeeService;
    private readonly Action<ViewModelBase> _navigateTo;
    private readonly IGenSchedule _genScheduleService;
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    private readonly IStayService _stayService;
    private readonly IPrescribedTreatmentService _prescribedTreatmentService;
    public ObservableCollection<DayItem> WeekDays { get; } = new();

    [ObservableProperty] private DateTime _weekStart = GetMonday(DateTime.Today);
    [ObservableProperty] private DateTime _selectedDay = DateTime.Today;
    [ObservableProperty] private string _weekRangeText = "";
    [ObservableProperty] private bool _isEmpty;
    private CancellationTokenSource _cts;
    private bool IsLoading;
    private readonly IGenPdfSchedule _pdfService;
    public ObservableCollection<AppointmentItem> DayTreatments { get; } = new();

    public DoctorViewModel(
        IPatientService patientService, 
        IEmployeeService employeeService, 
        IGenSchedule genScheduleService,
        ITreatmentService treatmentService,
        Action<ViewModelBase> navigateTo,
        IAppointmentService appointmentService,
        IStayService stayService,
        IPrescribedTreatmentService prescribedTreatmentService,
        IGenPdfSchedule pdfService)
    {
        _patientService = patientService;
        _employeeService = employeeService;
        _genScheduleService = genScheduleService;
        _treatmentService = treatmentService;
        _navigateTo = navigateTo;
        _appointmentService = appointmentService;
        _stayService = stayService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _pdfService = pdfService;
        BuildWeek();
        _ = LoadAsync(SelectedDay);
    }
    
    [RelayCommand] 
    private void OpenPatientView()
    {
        _navigateTo(new PatientViewModel(
            _patientService,

            () => _navigateTo(this),

            () => _navigateTo(new RegisterViewModel(
                _patientService,
                _stayService,
                () => OpenPatientView()
            )),

            (selectedPatient) => _navigateTo(new UpdateUserViewModel(
                selectedPatient,
                _patientService,
                _stayService,
                () => OpenPatientView()
            )),
            (selectedPatient) => _navigateTo(new GenerateScheduleViewModel(
                _treatmentService,
                _prescribedTreatmentService,
                _genScheduleService,
                selectedPatient,
                () => OpenPatientView()
            )),
            (selectedPatient) => _navigateTo(new PatientTreatmentsViewModel(
                _appointmentService,
                _treatmentService,
                _genScheduleService,
                _stayService,
                _navigateTo,
                _prescribedTreatmentService, 
                _pdfService,
                selectedPatient,
                () => OpenPatientView())
        )));
    }
    private static DateTime GetMonday(DateTime d)
    {
        int diff = ((int)d.DayOfWeek + 6) % 7;
        return d.Date.AddDays(-diff);
    }

    private void BuildWeek()
    {
        WeekDays.Clear();
        for (int i = 0; i < 7; i++)
        {
            var date = WeekStart.AddDays(i);
            WeekDays.Add(new DayItem { Date = date, IsSelected = date.Date == SelectedDay.Date });
        }

        var end = WeekStart.AddDays(6);
        var pl = new CultureInfo("pl-PL");
        WeekRangeText = $"{WeekStart.Day} – {end.Day} {end.ToString("MMMM yyyy", pl)}";
    }

    partial void OnWeekStartChanged(DateTime value) => BuildWeek();
    public async Task LoadAsync(DateTime? day)
    {
        if (day is null) return;

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var items = await _appointmentService.GetForDayAsync(day.Value, ct);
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
        catch (OperationCanceledException) { }
        finally
        {
            if (!ct.IsCancellationRequested) IsLoading = false;
        }
    }

    

    partial void OnSelectedDayChanged(DateTime day)
    {
        foreach (var d in WeekDays)
            d.IsSelected = d.Date.Date == day.Date;

        _ = LoadAsync(day);
    }

    [RelayCommand] private void PreviousWeek()
    {
        WeekStart = WeekStart.AddDays(-7);
        SelectedDay = WeekStart;
    }

    [RelayCommand] private void NextWeek()
    {
        WeekStart = WeekStart.AddDays(7);
        SelectedDay = WeekStart;
    }

    [RelayCommand] private void SelectDay(DayItem day) => SelectedDay = day.Date;

    [RelayCommand] private void GoToToday()
    {
        WeekStart = GetMonday(DateTime.Today);
        SelectedDay = DateTime.Today;
    }

    public string StatusMessage { get; set; }
}