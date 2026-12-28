using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Patient;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class UserViewModel : ViewModelBase
{
    private readonly IPatientService _patientService;
    private readonly Action _goBack;
    private readonly Action _goToRegister;
    private CancellationTokenSource? _cts;
    
    [ObservableProperty] private bool _isMessageDialogVisible;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private PatientItem? _selectedPatient;
    private Action<PatientItem> _goToEdit;
    private Action<PatientItem> _goToPendingPayments;
    [ObservableProperty] private string _searchText = string.Empty;
    private List<PatientItem> _allPatients = new();
    
    private readonly IGenPdfSchedule _pdfService;
    [ObservableProperty] private string? _statusMessage;

    partial void OnSearchTextChanged(string value) => FilterPatients();

    private void FilterPatients()
    {
        var query = SearchText?.Trim();

        IEnumerable<PatientItem> filtered = _allPatients;

        if (!string.IsNullOrEmpty(query))
        {
            filtered = _allPatients.Where(p =>
                (p.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (p.Surname?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (p.Pesel?.Contains(query) ?? false) ||
                ($"{p.Name} {p.Surname}".Contains(query, StringComparison.OrdinalIgnoreCase)));
        }

        PatientListItemDtos.Clear();
        foreach (var p in filtered)
            PatientListItemDtos.Add(p);
    }

    public ObservableCollection<PatientItem> PatientListItemDtos { get; } = new();

    public UserViewModel(IPatientService service,IGenPdfSchedule pdfService, Action goBack, Action goToRegister, Action<PatientItem> goToPendingPayments,Action<PatientItem> goToEdit)
    {
        _patientService = service;
        _goBack = goBack;
        _goToRegister = goToRegister;
        _goToEdit = goToEdit;
        _goToPendingPayments = goToPendingPayments;
        _pdfService = pdfService;
        _ = LoadAllUsersAsync();
        IsMessageDialogVisible = false;

    }

    [RelayCommand]
    private void GoToEdit(PatientItem patient) => _goToEdit(patient);
    [RelayCommand]
    public async Task LoadAllUsersAsync()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var items = await _patientService.GetAllPatientsAsync(ct);
            _allPatients = items?.ToList() ?? new List<PatientItem>();
            FilterPatients();
            PatientListItemDtos.Clear();
            if (items != null)
            {
                foreach (var item in items)
                {
                    PatientListItemDtos.Add(item);
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (!ct.IsCancellationRequested) IsLoading = false;
        }
    }
    [RelayCommand]
    public void CloseMessageDialog()
    {
        IsMessageDialogVisible = false;
    }

    [RelayCommand]
    public void OpenRemoveDialog(PatientItem patient)
    {
        SelectedPatient = patient;
        IsDialogVisible = true;
    }

    [RelayCommand]
    public async Task RemovePatientAsync()
    {
        if (SelectedPatient == null) return;
        
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        
        try
        {
            IsLoading = true;
            await _patientService.DeletePatientItemAsync(SelectedPatient.Id, ct); 
            PatientListItemDtos.Remove(SelectedPatient);
            CloseRemoveDialog();
        }
        catch (Exception ex)
        {
            
            IsMessageDialogVisible = true;
            StatusMessage = "Błąd usuwania pacjenta";
            System.Diagnostics.Debug.WriteLine($"Błąd usuwania pacjenta: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }
    [RelayCommand]
    public async void GeneratePdfScheduleForPatient(PatientItem patientItem)
    {
        
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            var patientId = patientItem.Id;
            var (isSuccess, errorMessage) = await _pdfService.GenPdfSchedule(patientId, ct);
            if (!isSuccess)
            {
                StatusMessage = errorMessage;
                IsMessageDialogVisible = true;
            }
        }
        catch (Exception ex)
        {
        }
    }

    [RelayCommand]
    public void CloseRemoveDialog()
    {
        IsDialogVisible = false;
    }

    [RelayCommand]
    private void GoBack() => _goBack();

    [RelayCommand]
    private void GoToRegister() => _goToRegister();

    [RelayCommand]
    private void GoToPendingPayments(PatientItem patientItem) => _goToPendingPayments(patientItem);
}