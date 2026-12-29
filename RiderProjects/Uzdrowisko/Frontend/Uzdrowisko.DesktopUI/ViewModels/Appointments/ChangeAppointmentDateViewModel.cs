using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.PrescribedTreatments;
using SharedStructures.Dtos.Transaction;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class ChangeAppointmentDateViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    [ObservableProperty] private bool _isPostponeDialogVisible = true;
    [ObservableProperty] private AppointmentItem? _selectedTime;
    [ObservableProperty] private DateTime? _selectedDate = DateTime.Today;
    [ObservableProperty] private TimeOnly? _treatmentTime;
    [ObservableProperty] private decimal _fullPrice;
    [ObservableProperty] private decimal _price;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private TreatmentSlotViewModel? _selectedTreatment;
    private readonly IGenSchedule _genScheduleService;
    private CancellationTokenSource? _cts;
    private AppointmentItem _selectedAppointment;
    private readonly Action _goBack;
    
    [ObservableProperty] private IEnumerable<AppointmentGroup> _treatmentTimesDisplay;

    public ObservableCollection<AppointmentItem> TreatmentTimes { get; } = new();
    public ObservableCollection<TreatmentSlotViewModel> SelectedPrescribedTreatments { get; } = new();

    public ChangeAppointmentDateViewModel(
        ITreatmentService treatmentService,
        IAppointmentService service,
        IGenSchedule genScheduleService,
        Action goBack,
        AppointmentItem selectedAppointment)
    {
        _treatmentService = treatmentService;
        _appointmentService = service;
        _genScheduleService = genScheduleService;
        _goBack = goBack;
        _selectedAppointment = selectedAppointment;
        _ = InitializeDataAsync(selectedAppointment);
    }

    private async Task InitializeDataAsync(AppointmentItem selectedAppointment)
    {
        var fullTreatment = await _treatmentService.GetTreatmentItemAsync(selectedAppointment.TreatmentId);
        SelectedPrescribedTreatments.Add(new TreatmentSlotViewModel
                {
                    TreatmentId = selectedAppointment.TreatmentId,
                    TreatmentName = selectedAppointment.TreatmentName,
                    Price = 0,
                    DurationMinutes = fullTreatment.DurationMinutes,
                    Quantity = 1
                });


        if (SelectedPrescribedTreatments.Count > 0)
        {
            SelectedTreatment = SelectedPrescribedTreatments[0];
        }
    }


    partial void OnSelectedDateChanged(DateTime? value)
    {
        if (SelectedTreatment is null || value is null || DateOnly.FromDateTime(value.Value) < _selectedAppointment.Date) return;
        LoadAvailableAppointments();
    }

    partial void OnSelectedTimeChanged(AppointmentItem? value)
    {
        foreach (var g in TreatmentTimesDisplay ?? Enumerable.Empty<AppointmentGroup>())
        {
            if (value is null || !g.Items.Contains(value))
            {
                if (g.SelectedItem is not null) g.SelectedItem = null;
            }
            else if (g.SelectedItem != value)
            {
                g.SelectedItem = value;
            }
        }

        if (value is null || SelectedTreatment is null) return;

        SelectedTreatment.ChosenAppointment = value;
        SelectedTreatment.ChosenDate = SelectedDate;
    }

    private async void LoadAvailableAppointments()
    {
        SelectedTime = null;
        TreatmentTimes.Clear();
        if (SelectedTreatment is null || SelectedDate is null) return;

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            var treatmentId = SelectedTreatment.TreatmentId;
            var dateOnly = DateOnly.FromDateTime(SelectedDate.Value);
            var current = SelectedTreatment;

            var available = await _genScheduleService.GetPossibleAppointmentsAsync(
                treatmentId, dateOnly, ct);

            if (ct.IsCancellationRequested) return;

            var busy = SelectedPrescribedTreatments
                .Where(t => t != current
                            && t.ChosenAppointment is not null
                            && t.ChosenDate?.Date == SelectedDate.Value.Date)
                .Select(t => t.ChosenAppointment!)
                .ToList();

            var availableSlots = available
                .Where(s => !busy.Any(b => s.TimeFrom < b.TimeTo && b.TimeFrom < s.TimeTo))
                .ToList();

            foreach (var slot in availableSlots)
            {
                TreatmentTimes.Add(slot);
            }

            TreatmentTimesDisplay = TreatmentTimes
                .GroupBy(a => a.TimeRangeDisplay)
                .OrderBy(g => g.Key)
                .Select(g => new AppointmentGroup(
                    g.Key,
                    g.GroupBy(a => a.EmployeeFullName)
                        .Select(d => d.First())
                        .OrderBy(a => a.EmployeeFullName)
                        .ToList(),
                    item => SelectedTime = item))
                .ToList();

            var chosen = current.ChosenAppointment;
            if (chosen is not null && current.ChosenDate?.Date == SelectedDate.Value.Date)
            {
                var match = TreatmentTimes.FirstOrDefault(t =>
                    t.TimeRangeDisplay == chosen.TimeRangeDisplay && t.EmployeeFullName == chosen.EmployeeFullName);
                if (match is not null) SelectedTime = match;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            StatusMessage = $"Nie udało się pobrać terminów: {ex.Message}";
        }
    }

    

    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        GoBack();
    }

    [RelayCommand]
    private void GoBack() => _goBack?.Invoke();

    
    [RelayCommand]
    public async Task BookAppointments()
    {
        if (!SelectedPrescribedTreatments.Any())
        {
            StatusMessage = "Wybierz przynajmniej jeden zabieg!";
            return;
        }

        if (SelectedPrescribedTreatments.Any(t => t.ChosenAppointment is null))
        {
            StatusMessage = "Wybierz termin dla wszystkich zabiegów!";
            return;
        }

        try
        {
            IsLoading = true;
            Console.WriteLine(SelectedPrescribedTreatments.Count);
            int patientId = UserSession.UserId;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            StatusMessage = "Rezerwowanie wybranych terminów...";
            
            Console.WriteLine(StatusMessage);
            var chosenAppointments = SelectedPrescribedTreatments
                .Select(t => t.ChosenAppointment)
                .ToList();
            
            Console.WriteLine(StatusMessage);
            var (isSuccess, errorMessage) = await _genScheduleService.BookSelectedAppointmentsAsync(
                chosenAppointments, ct);
            Console.WriteLine(errorMessage);
            if (!isSuccess)
            {
                StatusMessage = $"Błąd podczas rezerwacji: {errorMessage}";
                return;
            }
            else
            {
                Console.WriteLine("usuwanie poprzedniego apointment");
                isSuccess = await _appointmentService.DeleteAppointmentAsync(_selectedAppointment.Id, ct);
                if (!isSuccess)
                {
                    StatusMessage = "Błąd podczas zmiany rezerwacji - nie można anulować poprzedniej wizyty.";
                    Console.WriteLine("nie działaa");
                }
                else
                {
                    StatusMessage = "Rezerwacja została zmieniona";
                    Console.WriteLine("Zacznij działąć w końcu");
                    IsDialogVisible = true;
                }
            }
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

    public bool IsLoading { get; set; }
}