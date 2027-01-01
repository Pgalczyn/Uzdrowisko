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
using SharedStructures.Enums;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class TreatmentsViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    [ObservableProperty] private TreatmentItem _selectedTreatment;
    private readonly IAppointmentService _appointmentService;
    private readonly ITransactionsService _transactionsService;
    private CancellationTokenSource? _cts;
    
    [ObservableProperty] private bool _isMessageDialogVisible;
    
    
    [ObservableProperty] private string? _statusMessage;
    public ObservableCollection<TreatmentItem> Treatments { get; } = new();
    [ObservableProperty] private bool _isLoading;
    private readonly Action<ViewModelBase> _navigateTo;
    private List<TreatmentItem> _allTreatments = new();
    
    public ObservableCollection<TreatmentItem> AvailableTreatments { get; } = new();
    public ObservableCollection<PrescribedTreatmentItem> SelectedTreatments { get; } = new();
    

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private bool _isCustomDateSelected;
    [ObservableProperty] private bool _isDialogVisible;
    private IGenSchedule _genScheduleService;
    private IPrescribedTreatmentService _prescribedTreatmentService;
    public ObservableCollection<CostEvaluatorOption> CostEvaluatorOptions { get; } = new()
    {
        new(CostEvaluator.Clustered, "Zabiegi skupione"),
        new(CostEvaluator.ClusteredWithUniformDays, "Zabiegi skupione, równomiernie rozłożone na dni"),
        new(CostEvaluator.Morning, "Rano"),
        new(CostEvaluator.Evening, "Wieczorem"),
        new(CostEvaluator.Uniform, "Równomiernie rozłożone zabiegi")
    };

    [ObservableProperty] private CostEvaluatorOption? _selectedCostEvaluator;
    [ObservableProperty] private string _IsOk;


    [RelayCommand]
    private void CloseDialog()
    {
        IsDialogVisible = false;
        GoBack();
    }

    public TreatmentsViewModel(ITreatmentService treatmentService ,IAppointmentService appointmentService, IGenSchedule genScheduleService,IPrescribedTreatmentService prescribedTreatmentService,ITransactionsService transactionsService,Action<ViewModelBase> navigateTo)
    {
        _treatmentService = treatmentService;
        _appointmentService = appointmentService;
        _genScheduleService = genScheduleService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _transactionsService = transactionsService;
        _navigateTo = navigateTo;
        _isMessageDialogVisible = false;
        _ = LoadTreatmentsAsync();
        _isDialogVisible = false;
        SelectedCostEvaluator = CostEvaluatorOptions[4];
    }

    
    public async Task LoadTreatmentsAsync()
    {
        if (_treatmentService is null) return;

        IsLoading = true;
        try
        {
            var items = await _treatmentService.GetAllTreatmentsItemsAsync();

            _allTreatments.Clear();
            if (items != null)
            {
                _allTreatments.AddRange(items);
            }

            FilterTreatments();

            if (Treatments.Count > 0)
            {
                SelectedTreatment = Treatments[0];
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"BŁĄD POBIERANIA: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        FilterTreatments();
    }

    partial void OnSelectedTreatmentChanged(TreatmentItem? value)
    {
        if (value is null) return;

        var existing = SelectedTreatments.FirstOrDefault(x => x.TreatmentId == value.Id);
        if (existing != null)
        {
            existing.Quantity++;
        }
        else
        {
            SelectedTreatments.Add(new PrescribedTreatmentItem
            {
                TreatmentId = value.Id,
                TreatmentName = value.Name,
                Price = value.Price,
                Quantity = 1
            });
        }
    }

    [RelayCommand]
    private void RemoveSelectedTreatment(PrescribedTreatmentItem? item)
    {
        if (item != null)
        {
            SelectedTreatments.Remove(item);
        }
    }
    private void FilterTreatments()
    {
        Treatments.Clear();

        var query = SearchText?.Trim();
        var filtered = string.IsNullOrEmpty(query)
            ? _allTreatments
            : _allTreatments.Where(t =>
                t.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(t.Description) && t.Description.Contains(query, StringComparison.OrdinalIgnoreCase)));

        foreach (var item in filtered)
        {
            Treatments.Add(item);
        }

        if (Treatments.Count > 0 && (SelectedTreatment == null || !Treatments.Contains(SelectedTreatment)))
        {
            SelectedTreatment = Treatments[0];
        }
    }
    [RelayCommand]
    public async Task OpenForm()
    {
        if (!SelectedTreatments.Any())
        {
            StatusMessage = "Wybierz przynajmniej jeden zabieg!";
            return;
        }
        if (IsCustomDateSelected) _navigateTo(new ChooseAppointmentDateViewModel(_treatmentService, _appointmentService,_genScheduleService, _prescribedTreatmentService,_transactionsService,_navigateTo, SelectedTreatments));
        else
        { 
            await GenerateScheduleAsync();
            
            
        }
    }
    [RelayCommand]
    private async Task GenerateScheduleAsync()
    {
        
        try
        {
            IsLoading = true;
            Console.WriteLine("GENEROWANIE ZABIEGÓW");
            var patientId = UserSession.UserId;
            Console.WriteLine(patientId);

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            StatusMessage = "Zapisywanie przepisanych zabiegów...";

            var dtoList = SelectedTreatments.Select(item => new CreatePrescribedTreatmentDto
            {
                TreatmentId = item.TreatmentId,
                Quantity = item.Quantity
            }).ToList();
            var (item, error) = await _prescribedTreatmentService.PrescribeTreatmentItemAsync(patientId, dtoList, ct);
            if (error != null)
            {
                StatusMessage = error;
                return;
            }
            

            StatusMessage = "Generowanie planu...";
            var selectedIds = SelectedTreatments
                .SelectMany(t => Enumerable.Repeat(t.TreatmentId, t.Quantity))
                .ToList();
            // Console.WriteLine("GENEROWANIE SCHEDULE");
            var (isSuccess, errorMessage) = await _genScheduleService.GenScheduleResultAsync(patientId, selectedIds,SelectedCostEvaluator.Value,ct);
            // Console.WriteLine(errorMessage);
            // Console.WriteLine(isSuccess);
            var now = DateTime.UtcNow;
            if (!isSuccess)
            {
                StatusMessage = $"Błąd: {errorMessage}";
                return;
            }
            else
            {
                var transactionDtos = SelectedTreatments
                    .Select(t => new CreateTransactionDto
                    {
                        Date = now,
                        StartOfTreatment = now,
                        EndOfTreatment = now,
                        IsPaid = false,
                        Price = (int)(t.Price * t.Quantity),
                        TreatmentId = t.TreatmentId
                    })
                    .ToList();
                foreach (var dto in transactionDtos)
                {
                    var (result,message) = await _transactionsService.CreateTransaction(dto, ct);
                    Console.WriteLine("DODAWANIE TRANSAKCJI");
                }

                if (isSuccess)
                {
                    StatusMessage = null;
                    IsDialogVisible = true;
                }
                else
                {
                    StatusMessage = $"Błąd: {errorMessage}";
                    IsMessageDialogVisible = true;
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operacja została anulowana.";
            Console.WriteLine("Operacja została anulowana");
            IsMessageDialogVisible = true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Wystąpił nieoczekiwany błąd: {ex.Message}";
            IsMessageDialogVisible = true;
        }
        finally
        {
            IsLoading = false;
        }
    }


    [RelayCommand]
    public void GoBack()
    {
        
        _navigateTo(new PrivateAppointmentsViewModel(_treatmentService, _appointmentService,_genScheduleService,_prescribedTreatmentService,_transactionsService,_navigateTo));
        
    }
    [RelayCommand]
    public void CloseMessageDialog()
    {
        IsMessageDialogVisible = false;
    }

}
