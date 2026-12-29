using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class HomeViewModel : ViewModelBase
{
    private readonly Action _logout;
    private readonly IAppointmentService _appointmentService;
    private readonly ITreatmentService _treatmentService;
    private readonly IPatientService _patientService;
    private readonly IEmployeeService _employeeService;
    private readonly IWeatherService _weatherService;
    private readonly IMenuService  _menuService;
    private readonly IGenSchedule _genScheduleService;
    private readonly IStayService _stayService;
    
    [ObservableProperty]
    private ViewModelBase _currentSubPage;

    private IPrescribedTreatmentService _prescribedTreatmentService;
    private ITransactionsService _transactionsService;
    private readonly IFloodService _floodService;
    private IRoleService _roleService;
    private IRoomService _roomService;
    private readonly IGenPdfSchedule _pdfService;

    public HomeViewModel(Action logout,IWeatherService weatherService,IMenuService menuService, IAppointmentService appointmentService, ITreatmentService treatmentService, IPatientService patientService, IEmployeeService employeeService, IGenSchedule genScheduleService, IStayService stayService, IPrescribedTreatmentService prescribedTreatmentService, ITransactionsService transactionsService, IFloodService floodService,IRoleService roleService, IRoomService roomService, IGenPdfSchedule pdfService)
    {
        _logout = logout;
        _appointmentService = appointmentService;
        _treatmentService = treatmentService;
        _patientService = patientService;
        _employeeService = employeeService;
        _weatherService  = weatherService;
        _menuService = menuService;
        _genScheduleService = genScheduleService;
        _stayService = stayService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _transactionsService = transactionsService;
        _floodService= floodService;
        _roleService = roleService;
        _roomService = roomService;
        _pdfService = pdfService;
        CurrentSubPage = new DashboardViewModel(_appointmentService,_weatherService,_menuService,_treatmentService,_genScheduleService,_pdfService,targetViewModel => CurrentSubPage = targetViewModel);
    }

    public bool IsEmployee => UserSession.IsEmployee && !IsAdmin;
    public bool IsAdmin => UserSession.IsAdmin; // adminem jest Pracownik SPA / Obsługa
    public bool IsPatient => !UserSession.IsEmployee;

    [RelayCommand]
    public void NavigateToDashboard()
    {
        CurrentSubPage = new DashboardViewModel(_appointmentService,_weatherService,_menuService,_treatmentService,_genScheduleService,_pdfService,targetViewModel => CurrentSubPage = targetViewModel);
    }
    [RelayCommand]
    public void NavigateToPasswordChange()
    {
        CurrentSubPage = new ChangePasswordViewModel(_employeeService, _patientService);
    }


    [RelayCommand]
    public void NavigateToCalendar()
    {
        CurrentSubPage = new CalendarViewModel(_appointmentService,_treatmentService,_genScheduleService,_pdfService,targetViewModel => CurrentSubPage = targetViewModel);
    }

    [RelayCommand]
    public void NavigateToPrivateAppointments()
    {
        CurrentSubPage = new PrivateAppointmentsViewModel(_treatmentService,_appointmentService,_genScheduleService,_prescribedTreatmentService,_transactionsService,targetViewModel => CurrentSubPage = targetViewModel
        );
    }

    
    [RelayCommand]
    private void NavigateToAdmin()
    {
        CurrentSubPage = new AdminViewModel(
            _patientService, 
            _employeeService, 
            _treatmentService,
            _stayService,
            _transactionsService,
            _appointmentService,
            _genScheduleService,
            _prescribedTreatmentService,
            _floodService,
            _roleService,
            _roomService,
            _pdfService,
            targetViewModel => CurrentSubPage = targetViewModel
        );
    }

    [RelayCommand]
    public void NavigateToDoctor()
    {
        CurrentSubPage = new DoctorViewModel(
            _patientService, 
            _employeeService, 
            _genScheduleService,
            _treatmentService,
            targetViewModel => CurrentSubPage = targetViewModel ,
            _appointmentService,
            _stayService,
            _prescribedTreatmentService,
            _pdfService);
    }
    [RelayCommand]
    public void Logout()
    {
        _logout?.Invoke();
    }
}
