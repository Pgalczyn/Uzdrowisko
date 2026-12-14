using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Flood;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.Views;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class AdminViewModel : ViewModelBase
{
    private readonly IPatientService _patientService;
    private readonly IEmployeeService _employeeService;
    private readonly Action<ViewModelBase> _navigateTo;
    private readonly ITreatmentService  _treatmentService;
    private readonly IStayService _stayService;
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
    [ObservableProperty] private bool isConfirmDialogVisible;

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
        _navigateTo = navigateTo;
        isConfirmDialogVisible = false;
        isEmergencyDialogVisible = false;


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
                () => OpenEmployeeView() 
            )),
            (selectedEmployee) => _navigateTo(new UpdateEmployeeViewModel(
                selectedEmployee,
                _employeeService, 
                () => OpenEmployeeView()
            ))
        ));
    }

    [RelayCommand]
    private void OpenEditTreatmentsView()
    {
        _navigateTo(new EditTreatmentsViewModel(
            _treatmentService,
            _navigateTo,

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
        if(DateFromFlood.HasValue &&
           DateToFlood.HasValue &&
           DateFromAfterFlood.HasValue &&
           DateToAfterFlood.HasValue)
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

    public string StatusMessage { get; set; }
}