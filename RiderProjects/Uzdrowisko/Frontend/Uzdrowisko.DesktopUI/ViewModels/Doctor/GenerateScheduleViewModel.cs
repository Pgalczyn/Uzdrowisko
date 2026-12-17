using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls.Primitives;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.PrescribedTreatments;
using SharedStructures.Enums;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public record CostEvaluatorOption(CostEvaluator Value, string Name);
public partial class GenerateScheduleViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IGenSchedule _genScheduleService;
    private readonly IPrescribedTreatmentService _prescribedTreatmentService;
    private readonly PatientItem _selectedPatient;
    private readonly Action _goBack;
    private CancellationTokenSource? _cts;

    private readonly List<TreatmentItem> _allTreatments = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateScheduleCommand))]
    private bool _isLoading;

    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private string _searchText = string.Empty;

    public ObservableCollection<CostEvaluatorOption> CostEvaluatorOptions { get; } = new()
    {
        new(CostEvaluator.Clustered, "Zabiegi skupione"),
        new(CostEvaluator.ClusteredWithUniformDays, "Zabiegi skupione, równomiernie rozłożone na dni"),
        new(CostEvaluator.Morning, "Rano"),
        new(CostEvaluator.Evening, "Wieczorem"),
        new(CostEvaluator.Uniform, "Równomiernie rozłożone zabiegi")
    };

    [ObservableProperty] private CostEvaluatorOption? _selectedCostEvaluator;

    public ObservableCollection<TreatmentItem> AvailableTreatments { get; } = new();
    public ObservableCollection<PrescribedTreatmentItem> SelectedTreatments { get; } = new();

    private TreatmentItem? _pickedTreatment;
    public TreatmentItem? PickedTreatment
    {
        get => _pickedTreatment;
        set
        {
            if (value != null)
            {
                if (!SelectedTreatments.Any(t => t.TreatmentId == value.Id))
                {
                    SelectedTreatments.Add(new PrescribedTreatmentItem
                    {
                        TreatmentId = value.Id,
                        TreatmentName = value.Name,
                        TreatmentType = value.TypeDisplay,
                        DurationMinutes = value.DurationMinutes,
                        Quantity = 1
                    });
                }
                _pickedTreatment = null;
                OnPropertyChanged(nameof(PickedTreatment));
            }
        }
    }

    public GenerateScheduleViewModel(
        ITreatmentService treatmentService,
        IPrescribedTreatmentService prescribedTreatmentService,
        IGenSchedule genScheduleService,
        PatientItem selectedPatient,
        Action goBack)
    {
        _treatmentService = treatmentService;
        _prescribedTreatmentService = prescribedTreatmentService;
        _genScheduleService = genScheduleService;
        _selectedPatient = selectedPatient;
        _goBack = goBack;
        _ = LoadTreatmentsAsync();
        _selectedCostEvaluator = CostEvaluatorOptions[4];
    }

    partial void OnSearchTextChanged(string value)
    {
        FilterTreatments();
    }

    private void FilterTreatments()
    {
        AvailableTreatments.Clear();

        var filtered = string.IsNullOrWhiteSpace(SearchText)
            ? _allTreatments
            : _allTreatments.Where(t => t.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        foreach (var t in filtered)
        {
            AvailableTreatments.Add(t);
        }
    }

    private async Task LoadTreatmentsAsync()
    {
        try
        {
            IsLoading = true;
            var treatments = await _treatmentService.GetAllTreatmentsItemsAsync();

            _allTreatments.Clear();
            if (treatments != null)
            {
                _allTreatments.AddRange(treatments);
            }

            FilterTreatments();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Błąd podczas pobierania zabiegów: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void RemoveSelectedTreatment(PrescribedTreatmentItem item)
    {
        if (SelectedTreatments.Contains(item))
        {
            SelectedTreatments.Remove(item);
        }
    }

    private bool CanGenerateSchedule() => !IsLoading;

    [RelayCommand(CanExecute = nameof(CanGenerateSchedule))]
    private async Task GenerateScheduleAsync()
    {
        if (!SelectedTreatments.Any())
        {
            StatusMessage = "Wybierz przynajmniej jeden zabieg!";
            return;
        }

        try
        {
            IsLoading = true;
            int patientId = _selectedPatient.Id;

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

            bool isPrescribed = await _prescribedTreatmentService.PrescribeTreatmentItemAsync(patientId, dtoList, ct);
            if (!isPrescribed)
            {
                StatusMessage = "Błąd podczas zapisywania przepisanych zabiegów.";
                return;
            }
        
            StatusMessage = "Generowanie planu...";
            
            var selectedIds = SelectedTreatments
                .SelectMany(t => Enumerable.Repeat(t.TreatmentId, t.Quantity))
                .ToList();

            var (isSuccess, errorMessage) = await _genScheduleService.GenScheduleResultAsync(patientId, selectedIds,_selectedCostEvaluator.Value,ct);
            Console.WriteLine(errorMessage);
            Console.WriteLine(isSuccess);
            if (isSuccess)
            {
                StatusMessage = null;
                IsDialogVisible = true;
            }
            else
            {
                StatusMessage = $"Błąd: {errorMessage}";
                return;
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

    [RelayCommand]
    private void GoBack() => _goBack();

    [RelayCommand]
    private void CloseDialog()
    {
        IsDialogVisible = false;
    }
}