using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.PrescribedTreatments;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class GenerateScheduleViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IGenSchedule _genScheduleService;
    private readonly IPrescribedTreatmentService _prescribedTreatmentService;
    private readonly PatientItem _selectedPatient;
    private readonly Action _goBack;

    private List<TreatmentItem> _allTreatments = new();

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isDialogVisible;
    
    [ObservableProperty] 
    private string _searchText = string.Empty;

    private int _itemsQuantity;

    public ObservableCollection<TreatmentItem> AvailableTreatments { get; } = new();

    public ObservableCollection<PrescribedTreatmentItem> SelectedTreatments { get; } = new();

    private int quantity;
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
            StatusMessage = $"Błąd: {ex.Message}";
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

    [RelayCommand]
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

            StatusMessage = "Zapisywanie przepisanych zabiegów...";
            var dtos = SelectedTreatments
                .Select(t => new CreatePrescribedTreatmentDto
                {
                    TreatmentId = t.TreatmentId,
                    Quantity = t.Quantity > 0 ? t.Quantity : 1
                })
                .ToList();

            bool isPrescribed = await _prescribedTreatmentService.PrescribeTreatmentItemsAsync(patientId, dtos);
            if (!isPrescribed)
            {
                StatusMessage = "Błąd podczas zapisywania przepisanych zabiegów.";
                return;
            }

            StatusMessage = "Generowanie planu...";
            var selectedIds = SelectedTreatments.Select(t => t.TreatmentId).ToList();
            var (isSuccess, errorMessage) = await _genScheduleService.GenScheduleResultAsync(patientId, selectedIds);

            if (isSuccess)
            {
                StatusMessage = null;
                IsDialogVisible = true;
            }
            else
            {
                StatusMessage = $"Błąd: {errorMessage}";
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void GoBack() => _goBack();

    [RelayCommand]
    private void CLoseDialog()
    {
        IsDialogVisible= false;
    }
}