using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class TreatmentsViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    [ObservableProperty] private TreatmentItem _selectedTreatment;
    private readonly IAppointmentService _appointmentService;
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

    [RelayCommand]
    private void CloseDialog()
    {
        IsDialogVisible = false;
    }

    public TreatmentsViewModel(ITreatmentService treatmentService ,IAppointmentService appointmentService, IGenSchedule genScheduleService,Action<ViewModelBase> navigateTo)
    {
        _treatmentService = treatmentService;
        _appointmentService = appointmentService;
        _genScheduleService = genScheduleService;
        _navigateTo = navigateTo; 
        _ = LoadTreatmentsAsync();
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
    public void OpenForm()
    {
        if (IsCustomDateSelected) _navigateTo(new ChooseAppointmentDateViewModel(_treatmentService, _appointmentService,_genScheduleService, _navigateTo, SelectedTreatments));
        else
        { IsDialogVisible = true;
        }
    }


    [RelayCommand]
    public void GoBack()
    {
        
        _navigateTo(new PrivateAppointmentsViewModel(_treatmentService, _appointmentService,_genScheduleService, _navigateTo));
        
    }
}
