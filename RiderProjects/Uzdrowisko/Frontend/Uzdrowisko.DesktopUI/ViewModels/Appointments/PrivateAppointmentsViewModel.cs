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

public partial class PrivateAppointmentsViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    private readonly ITransactionsService _transactionService;
    private readonly IGenSchedule _genScheduleService;
    private readonly IPrescribedTreatmentService _prescribedTreatmentService;
    private readonly Action<ViewModelBase> _navigateTo;

    private CancellationTokenSource? _cts;

    [ObservableProperty] private decimal _remainingBalance = 0;
    [ObservableProperty] private string? _pendingPayments;
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isPaymentEmpty = true;

    public ObservableCollection<AppointmentItem> PrivateTreatments { get; } = new();
    public ObservableCollection<TransactionItem> PendingTransactions { get; } = new();

    public PrivateAppointmentsViewModel(
        ITreatmentService treatmentService,
        IAppointmentService appointmentService,
        IGenSchedule genScheduleService,
        IPrescribedTreatmentService prescribedTreatmentService,
        ITransactionsService transactionService,
        Action<ViewModelBase> navigateTo)
    {
        _treatmentService = treatmentService;
        _appointmentService = appointmentService;
        _genScheduleService = genScheduleService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _transactionService = transactionService;
        _navigateTo = navigateTo;

        _ = ShowTransactionAsync();
    }

    [RelayCommand]
    public void GoToTreatments()
    {
        _navigateTo(new TreatmentsViewModel(
            _treatmentService,
            _appointmentService,
            _genScheduleService,
            _prescribedTreatmentService,
            _transactionService,
            _navigateTo));
    }

    [RelayCommand]
    public async Task ShowTransactionAsync()
    {
        int patientId = UserSession.UserId;

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var items = await _transactionService.GetTransactionByPatientId(patientId, ct);
            var appointments = await _appointmentService.GetAllPrivateAppointmentById(patientId,ct);
            PendingTransactions.Clear();
            if (items != null)
            {
                foreach (var item in items)
                {
                    PendingTransactions.Add(item);
                    RemainingBalance += item.Price;
                    Console.WriteLine(RemainingBalance);
                }
            }

            if (appointments != null)
            {
                foreach (var appointment in appointments)
                {
                    PrivateTreatments.Add(appointment);
                    Console.WriteLine(appointments);
                    
                }
            }
            Console.WriteLine(string.Join(", ", PendingTransactions));
            IsEmpty =PrivateTreatments.Count == 0;
            IsPaymentEmpty =PendingTransactions.Count == 0;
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

    
}