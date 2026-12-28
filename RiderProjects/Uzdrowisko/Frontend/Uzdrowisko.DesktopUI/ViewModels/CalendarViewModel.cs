using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class CalendarViewModel : ViewModelBase
{
    private readonly IAppointmentService _service;
    private readonly IGenPdfSchedule _pdfService;
    private CancellationTokenSource? _cts;
    
    private readonly Action<ViewModelBase> _navigateTo;
    

    [ObservableProperty] private DateTime? _selectedDate = DateTime.Today;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _statusMessage;
    
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private bool _isPostponeDialogVisible;
    
    [ObservableProperty] private AppointmentItem? _selectedAppointment;
    [ObservableProperty] private AppointmentItem? _selectedTime;
    
    private ITreatmentService _treatmentService;
    private IGenSchedule _genScheduleService;
    [ObservableProperty] private bool _isPatient;

    public ObservableCollection<AppointmentItem> DayTreatments { get; } = new();
    public ObservableCollection<AppointmentItem> AvailableTimes { get; } = new();

    public CalendarViewModel(IAppointmentService service,ITreatmentService treatmentService,IGenSchedule genScheduleService,IGenPdfSchedule pdfService,Action<ViewModelBase> navigateTo)
    {
        _service = service;
        _treatmentService = treatmentService;
        _genScheduleService = genScheduleService;
        _pdfService = pdfService;
        _navigateTo = navigateTo;
        _ = LoadAsync(SelectedDate);
        IsPatient = !UserSession.IsEmployee;

    }

    partial void OnSelectedDateChanged(DateTime? value) => _ = LoadAsync(value);
    [RelayCommand]
    public async Task RemoveAppointmentAsync()
    {
        
        if (SelectedAppointment == null) return;
        
        if (SelectedAppointment.Date <= DateOnly.FromDateTime(DateTime.Today))
        {
            StatusMessage = "Zmiana rezerwacji jest możliwa na dzień przed terminem.";
            return;
        }
        else
        {
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            try
            {
                IsLoading = true;
                await _service.DeleteAppointmentAsync(SelectedAppointment.Id, ct);
                DayTreatments.Remove(SelectedAppointment);
                IsEmpty = DayTreatments.Count == 0;
                SelectedAppointment = null;
                CloseDialog();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Błąd usuwania wizyty: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }
    }

    public async Task LoadAsync(DateTime? day)
    {
        if (day is null) return;
        if (IsDialogVisible)
        {
            CloseDialog();
            StatusMessage = string.Empty;
        }

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var items = await _service.GetForDayAsync(day.Value, ct);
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
    [RelayCommand]
    public void OpenAppointmentDialog(AppointmentItem appointmentItem)
    {
        SelectedAppointment = appointmentItem;
        IsDialogVisible = true;
        StatusMessage = string.Empty;
    }
    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        StatusMessage = string.Empty;
    }
    
    [RelayCommand]
    public void OpenPostponeDialog(AppointmentItem appointmentItem)
    {
        if (appointmentItem.Date <= DateOnly.FromDateTime(DateTime.Today))
        {
            StatusMessage = "Zmiana rezerwacji jest możliwa na dzień przed terminem.";
        }
        else
        {
            IsDialogVisible = false;
            StatusMessage = string.Empty;
            _navigateTo(new ChangeAppointmentDateViewModel(_treatmentService, _service, _genScheduleService,
                goBack: () => _navigateTo(this), appointmentItem));
        }
    }

    [RelayCommand]
    public async void GeneratePdfSchedule() // tylko dla pacjentów
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            var patientId = UserSession.UserId;
            var (isSuccess, errorMessage) = await _pdfService.GenPdfSchedule(patientId, ct);
            Console.WriteLine(errorMessage);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
    

    [RelayCommand]
    public void ClosePostponeDialog()
    {
        IsPostponeDialogVisible = false;
        StatusMessage = string.Empty;
        SelectedTime = null;
    }
}
