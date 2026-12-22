using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    private ViewModelBase _currentView;

    private readonly IAuthService _authService;
    private readonly IAppointmentService _appointmentService;
    private readonly ITreatmentService _treatmentService;
    private readonly IPatientService _patientService;
    private readonly IEmployeeService _employeeService;
    private readonly IWeatherService _weatherService;
    private readonly IMenuService _menuService;
    private readonly IGenSchedule _genScheduleService;
    private readonly IStayService _stayService;
    private readonly IPrescribedTreatmentService _precribedTreatmentService;
    private readonly IFloodService _floodService;
    private readonly IRoleService _roleService;
    private ITransactionsService _transactionsService;
    private IRoomService _roomService;
    private IGenPdfSchedule _pdfService;

    public MainViewModel(
        IAuthService authService, 
        IAppointmentService appointmentService, 
        ITreatmentService treatmentService,
        IPatientService patientService,
        IEmployeeService employeeService,
        IWeatherService weatherService,
        IMenuService  menuService,
        IGenSchedule genScheduleService,
        IStayService stayService, 
        IPrescribedTreatmentService precribedTreatmentService,
        ITransactionsService transactionsService,
        IFloodService floodService,
        IRoleService roleService,
        IRoomService roomService,
        IGenPdfSchedule pdfService)
    {
        _authService = authService;
        _appointmentService = appointmentService;
        _treatmentService = treatmentService;
        _patientService = patientService;
        _employeeService = employeeService;
        CurrentView = new LoginViewModel(_authService, NavigateToHome);
        _weatherService =  weatherService;
        _menuService = menuService;
        _genScheduleService =  genScheduleService;
        _stayService = stayService;
        _precribedTreatmentService = precribedTreatmentService;
        _transactionsService = transactionsService;
        _floodService = floodService;
        _roleService = roleService;
        _roomService = roomService;
        _pdfService = pdfService;
    }

    [RelayCommand]
    public void NavigateToHome()
    {
        CurrentView = new HomeViewModel(NavigateToLogin,_weatherService,_menuService, _appointmentService, _treatmentService, _patientService,_employeeService,_genScheduleService, _stayService, _precribedTreatmentService,_transactionsService,_floodService,_roleService,_roomService,_pdfService);
    }

    [RelayCommand]
    public void NavigateToLogin()
    {
        CurrentView = new LoginViewModel(_authService, NavigateToHome);
    }
}