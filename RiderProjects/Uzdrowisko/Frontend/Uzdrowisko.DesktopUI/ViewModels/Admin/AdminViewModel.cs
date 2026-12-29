using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Flood;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.Views;

namespace Uzdrowisko.DesktopUI.ViewModels;
public partial class DayItem : ObservableObject
{
    public DateTime Date { get; init; }
    public string ShortName => Date.ToString("ddd", new CultureInfo("pl-PL"));
    public string Number => Date.Day.ToString();

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _hasAppointments;
}
public partial class AdminViewModel : ViewModelBase
{
    private readonly IPatientService _patientService;
    private readonly IEmployeeService _employeeService;
    private readonly Action<ViewModelBase> _navigateTo;
    private readonly ITreatmentService  _treatmentService;
    private readonly IStayService _stayService;
    private readonly IRoleService _roleService;
    private ITransactionsService _transactionService;
    private IAppointmentService _appointmentService;
    private IGenSchedule _genScheduleService;
    private IFloodService  _floodService;
    private IPrescribedTreatmentService _prescribedTreatmentService;
    [ObservableProperty] private DateTime? _dateFromFlood;
    [ObservableProperty] private DateTime? _dateToFlood;
    [ObservableProperty] private DateTime? _dateFromAfterFlood;
    [ObservableProperty] private DateTime? _dateToAfterFlood;
    [ObservableProperty] private bool isEmergencyDialogVisible;
    private CancellationTokenSource _cts;
    private bool IsLoading;
    public ObservableCollection<AppointmentItem> DayTreatments { get; } = new();

    [ObservableProperty] private bool isConfirmDialogVisible;
    public ObservableCollection<DayItem> WeekDays { get; } = new();

    [ObservableProperty] private DateTime _weekStart = GetMonday(DateTime.Today);
    [ObservableProperty] private DateTime _selectedDay = DateTime.Today;
    [ObservableProperty] private string _weekRangeText = "";
    [ObservableProperty] private bool _isEmpty;
    private readonly IRoomService _roomService;
    private readonly IGenPdfSchedule _pdfService;

    public AdminViewModel(
        IPatientService patientService, 
        IEmployeeService employeeService,
        ITreatmentService treatmentService,
        IStayService stayService,
        ITransactionsService transactionsService,
        IAppointmentService appointmentService,
        IGenSchedule genScheduleService,
        IPrescribedTreatmentService prescribedTreatmentService,
        IFloodService floodService,
        IRoleService roleService,
        IRoomService roomService,
        IGenPdfSchedule pdfService,
        Action<ViewModelBase> navigateTo)
    {
        _patientService = patientService;
        _employeeService = employeeService;
        _treatmentService = treatmentService;
        _stayService = stayService;
        _transactionService = transactionsService;
        _appointmentService = appointmentService;
        _genScheduleService = genScheduleService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _floodService = floodService;
        _roleService = roleService;
        _navigateTo = navigateTo;
        _roomService = roomService;
        _pdfService = pdfService;
        isConfirmDialogVisible = false;
        isEmergencyDialogVisible = false;
        BuildWeek();
        _ = LoadAsync(SelectedDay);
        


    }

    

    // [RelayCommand] 
    // private void OpenRegister() 
    //     => _navigateTo(new RegisterViewModel(_patientService,() => _navigateTo(this)));
    //
    // [RelayCommand] 
    // private void OpenEmployees() 
    //     => _navigateTo(new RegisterEmployeeViewModel(_employeeService, () => _navigateTo(this)));

    [RelayCommand] 
    private void OpenUserView() 
    {
        _navigateTo?.Invoke(new UserViewModel(
            _patientService, 
            _pdfService,
            () => _navigateTo(this), 
        
            () => _navigateTo(new RegisterViewModel(
                _patientService, 
                _stayService,
                () => OpenUserView() 
            )),
            (selectedPatient) => _navigateTo(new PendingPaymentsViewModel(
                    selectedPatient,
                    _treatmentService,
                    _appointmentService,
                    _genScheduleService,
                    _prescribedTreatmentService,
                    _transactionService,
                    ()=>OpenUserView())),
            (selectedPatient) => _navigateTo(new UpdateUserViewModel(
                selectedPatient,
                _patientService, 
                _stayService,
                () => OpenUserView()
            ))
        ));
    }
    [RelayCommand] 
    private void OpenEmployeeView() 
    {
        _navigateTo(new EmployeeViewModel(
            _employeeService, 
            () => _navigateTo(this), 
        
            () => _navigateTo(new RegisterEmployeeViewModel(
                _employeeService, 
                _roleService,
                () => OpenEmployeeView() 
            )),
            (selectedEmployee) => _navigateTo(new UpdateEmployeeViewModel(
                selectedEmployee,
                _employeeService, 
                _roleService,
                () => OpenEmployeeView()
            ))
        ));
    }

    [RelayCommand]
    private void OpenEditTreatmentsView()
    {
        _navigateTo(new EditTreatmentsViewModel(
            _treatmentService,
            _roleService,
            _navigateTo,

            () => _navigateTo(this)

        ));
    }
    [RelayCommand]
    private void OpenEditRoomsView()
    {
        _navigateTo(new RoomsViewModel(
            _roomService,
            () => _navigateTo(new AddRoomViewModel(
                _roomService,
                _treatmentService,
                () => OpenEditRoomsView() 
            )),
            (selectedRoom) => _navigateTo(new EditRoomViewModel(
                    selectedRoom,
                    _roomService,
                    _treatmentService,
                    () => OpenEditRoomsView()
                )),
            () => _navigateTo(this)

        ));
    }
    [RelayCommand]
    private void CloseConfirmDialog()
    {
        IsEmergencyDialogVisible = false;
        IsConfirmDialogVisible = false;
    }
    [RelayCommand]
    private void OpenConfirmDialog()
    {
        IsEmergencyDialogVisible = false;
        IsConfirmDialogVisible = true;
    }

    [RelayCommand]
    private void CloseEmergencyDialog()
    {
        IsEmergencyDialogVisible = false;
    }
    [RelayCommand]
    private void OpenEmergencyDialog()
    {
        IsEmergencyDialogVisible = true;
    }
    [RelayCommand]
    private async Task EmergencyBooking()
    {
        if (DateFromFlood.HasValue &&
            DateToFlood.HasValue &&
            DateFromAfterFlood.HasValue &&
            DateToAfterFlood.HasValue)
        {
            try
            {
                IsLoading = true;
                var floodDto = new FloodDto
                {
                    DateFromFlood = DateOnly.FromDateTime(DateFromFlood!.Value),
                    DateToFlood = DateOnly.FromDateTime(DateToFlood!.Value),
                    DateFromAfterFlood = DateOnly.FromDateTime(DateFromAfterFlood!.Value),
                    DateToAfterFlood = DateOnly.FromDateTime(DateToAfterFlood!.Value)
                };
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = new CancellationTokenSource();
                var ct = _cts.Token;

                StatusMessage = "Rezerwowanie wybranych terminów...";

                var isSuccess = await _floodService.RescheduleAppointmentsFlood(floodDto, ct);
                // Console.WriteLine(isSuccess);
                if (!isSuccess)
                {
                    StatusMessage = $"Błąd podczas przenoszenia zabiegów.";
                    return;
                }

                CloseConfirmDialog();

            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Operacja została anulowana.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Wystąpił nieoczekiwany błąd: {ex.Message}";
            }
            finally
            {
                IsLoading = false;

            }
        }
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
                    .Where(a => a.Status!="Usuniety")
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