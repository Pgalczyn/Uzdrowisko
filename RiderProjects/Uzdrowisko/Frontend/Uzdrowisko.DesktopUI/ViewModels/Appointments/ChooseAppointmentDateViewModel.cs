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

public partial class AppointmentGroup : ObservableObject
{
    private readonly Action<AppointmentItem?>? _onSelected;

    public AppointmentGroup(string timeRange, List<AppointmentItem> items, Action<AppointmentItem?>? onSelected = null)
    {
        TimeRange = timeRange;
        Items = items;
        _onSelected = onSelected;
    }

    public string TimeRange { get; }
    public List<AppointmentItem> Items { get; }

    [ObservableProperty] private AppointmentItem? _selectedItem;

    partial void OnSelectedItemChanged(AppointmentItem? value)
    {
        if (value is not null) _onSelected?.Invoke(value);
    }
}

public partial class ChooseAppointmentDateViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    private readonly IPrescribedTreatmentService _prescribedTreatmentService;
    private readonly ITransactionsService _transactionsService;
    private readonly IGenSchedule _genScheduleService;
    private readonly Action<ViewModelBase> _navigateTo;

    [ObservableProperty] private bool _isPostponeDialogVisible = true;
    [ObservableProperty] private AppointmentItem? _selectedTime;
    [ObservableProperty] private DateTime? _selectedDate = DateTime.Today;
    [ObservableProperty] private TimeOnly? _treatmentTime;
    [ObservableProperty] private decimal _fullPrice;
    [ObservableProperty] private decimal _price;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private TreatmentSlotViewModel? _selectedTreatment;
    [ObservableProperty] private IEnumerable<AppointmentGroup> _treatmentTimesDisplay = Enumerable.Empty<AppointmentGroup>();
    [ObservableProperty] private bool _isLoading;

    private CancellationTokenSource? _cts;
    private bool _isSyncingSelection;

    public ObservableCollection<AppointmentItem> TreatmentTimes { get; } = new();
    public ObservableCollection<TreatmentSlotViewModel> SelectedPrescribedTreatments { get; } = new();

    public ChooseAppointmentDateViewModel(
        ITreatmentService treatmentService,
        IAppointmentService service,
        IGenSchedule genScheduleService,
        IPrescribedTreatmentService prescribedTreatmentService,
        ITransactionsService transactionsService,
        Action<ViewModelBase> navigateTo,
        ObservableCollection<PrescribedTreatmentItem> selectedAppointments)
    {
        _treatmentService = treatmentService;
        _appointmentService = service;
        _genScheduleService = genScheduleService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _transactionsService = transactionsService;
        _navigateTo = navigateTo;
        _ = InitializeDataAsync(selectedAppointments);
    }

    private async Task InitializeDataAsync(ObservableCollection<PrescribedTreatmentItem>? selectedAppointments)
    {
        if (selectedAppointments == null) return;

        foreach (var item in selectedAppointments)
        {
            var fullTreatment = await _treatmentService.GetTreatmentItemAsync(item.TreatmentId);
            if (fullTreatment == null) continue;

            for (int i = 0; i < item.Quantity; i++)
            {
                SelectedPrescribedTreatments.Add(new TreatmentSlotViewModel
                {
                    TreatmentId = item.TreatmentId,
                    TreatmentName = $"{item.TreatmentName} ({i + 1}/{item.Quantity})",
                    Price = fullTreatment.Price,
                    DurationMinutes = fullTreatment.DurationMinutes,
                    Quantity = 1
                });

                FullPrice += fullTreatment.Price;
            }
        }

        if (SelectedPrescribedTreatments.Count > 0)
        {
            SelectedTreatment = SelectedPrescribedTreatments[0];
        }
    }

    partial void OnSelectedTreatmentChanged(TreatmentSlotViewModel? value)
    {
        if (value is null) return;

        Price = value.Price;
        _ = LoadAvailableAppointmentsAsync();
    }

    partial void OnSelectedDateChanged(DateTime? value)
    {
        if (SelectedTreatment is null || value is null) return;
        _ = LoadAvailableAppointmentsAsync();
    }

    partial void OnSelectedTimeChanged(AppointmentItem? value)
    {
        if (_isSyncingSelection) return;

        _isSyncingSelection = true;
        try
        {
            foreach (var g in TreatmentTimesDisplay)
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
        }
        finally
        {
            _isSyncingSelection = false;
        }

        if (value is null || SelectedTreatment is null) return;

        SelectedTreatment.ChosenAppointment = value;
        SelectedTreatment.ChosenDate = SelectedDate;
    }

    private async Task LoadAvailableAppointmentsAsync()
    {
        SelectedTime = null;
        TreatmentTimes.Clear();
        if (SelectedTreatment is null || SelectedDate is null) return;
        if (SelectedDate > DateTime.Today)
        {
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
    }

    [RelayCommand]
    public void CloseAppointmentDateView()
    {
        _navigateTo(new TreatmentsViewModel(_treatmentService, _appointmentService, _genScheduleService,
            _prescribedTreatmentService, _transactionsService, _navigateTo));
    }

    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        GoBack();
    }

    [RelayCommand]
    public void GoBack()
    {
        _navigateTo(new PrivateAppointmentsViewModel(_treatmentService, _appointmentService, _genScheduleService,
            _prescribedTreatmentService, _transactionsService, _navigateTo));
    }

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
            int patientId = UserSession.UserId;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            StatusMessage = "Rezerwowanie wybranych terminów...";

            var chosenAppointments = SelectedPrescribedTreatments
                .Select(t => t.ChosenAppointment)
                .ToList();

            var (isSuccess, errorMessage) = await _genScheduleService.BookSelectedAppointmentsAsync(
                chosenAppointments, ct);
            if (!isSuccess)
            {
                StatusMessage = $"Błąd podczas rezerwacji: {errorMessage}";
                return;
            }

            var now = DateTime.UtcNow;
            foreach (var slot in SelectedPrescribedTreatments)
            {
                var dto = new CreateTransactionDto
                {
                    Date = now,
                    StartOfTreatment = now,
                    EndOfTreatment = now,
                    IsPaid = false,
                    Price = (int)slot.Price,
                    TreatmentId = slot.TreatmentId
                };
                await _transactionsService.CreateTransaction(dto, ct);
            }

            StatusMessage = null;
            IsDialogVisible = true;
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