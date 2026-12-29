using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class PendingPaymentsViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    private readonly ITransactionsService _transactionService;
    private readonly IGenSchedule _genScheduleService;
    private readonly IPrescribedTreatmentService _prescribedTreatmentService;
    private readonly Action<ViewModelBase> _navigateTo;
    [ObservableProperty] private TransactionItem _selectedTransaction;

    private CancellationTokenSource? _cts;
    private readonly Action _goBack;

    [ObservableProperty] private decimal _remainingBalance = 0;
    [ObservableProperty] private string? _pendingPayments;
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private bool _isLoading;
    
    private int _patientId;

    public ObservableCollection<AppointmentItem> PrivateTreatments { get; } = new();
    public ObservableCollection<TransactionItem> PendingTransactions { get; } = new();

    public PendingPaymentsViewModel(
        PatientItem selectedPatient,
        ITreatmentService treatmentService,
        IAppointmentService appointmentService,
        IGenSchedule genScheduleService,
        IPrescribedTreatmentService prescribedTreatmentService,
        ITransactionsService transactionService,
        Action goBack)
    {
        _patientId = selectedPatient.Id;
        _treatmentService = treatmentService;
        _appointmentService = appointmentService;
        _genScheduleService = genScheduleService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _transactionService = transactionService;
        _goBack = goBack;

        _ = ShowTransactionAsync();
    }

    [RelayCommand]
    private void GoBack() => _goBack?.Invoke();

    [RelayCommand]
    public async Task ShowTransactionAsync()
    {

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var items = await _transactionService.GetTransactionByPatientId(_patientId, ct);
            var appointments = await _appointmentService.GetAllPrivateAppointmentById(_patientId,ct);
            PendingTransactions.Clear();
            if (items != null)
            {
                foreach (var item in items)
                {
                    PendingTransactions.Add(item);
                    RemainingBalance += item.Price;
                    // Console.WriteLine(RemainingBalance);
                }
            }

            if (appointments != null)
            {
                foreach (var appointment in appointments)
                {
                    PrivateTreatments.Add(appointment);
                    // Console.WriteLine(appointments);
                    
                }
            }
            // Console.WriteLine(string.Join(", ", PendingTransactions));
            IsEmpty = PendingTransactions.Count == 0;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Błąd pobierania transakcji: {ex.Message}");
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                IsLoading = false;
            }
        }
    }
    [RelayCommand]
    public async Task MarkTransactionAsPaid(TransactionItem? selectedTransaction)
    {
        if (selectedTransaction == null) return;

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var status = await _transactionService.MarkTransactionAsPaidOff(selectedTransaction.Id, ct);
            Console.WriteLine(status);
            PendingTransactions.Remove(selectedTransaction);
            RemainingBalance -= selectedTransaction.Price;
            IsEmpty = PendingTransactions.Count == 0;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Błąd oznaczania transakcji: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    
}