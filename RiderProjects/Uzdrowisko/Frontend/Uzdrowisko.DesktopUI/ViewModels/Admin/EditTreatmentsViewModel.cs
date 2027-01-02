using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Treatment;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class EditTreatmentsViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly Action<ViewModelBase> _navigateTo;
    private readonly Action? _goBack;
    
    private CancellationTokenSource? _cts;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string? _statusMessage;

    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private bool _isAddDialogVisible;
    [ObservableProperty] private bool _isAddDialogOff = true;
    [ObservableProperty] private TreatmentItem? _selectedTreatment;

    [ObservableProperty] private TreatmentItem? _pickedTreatment;
    private IRoleService _roleService;


    public ObservableCollection<TreatmentItem> AvailableTreatments { get; } = new();
    public ObservableCollection<EditSelectedTreatmentViewModel.RuleItem> SelectedRules { get; } = new();

    
    public ObservableCollection<TreatmentItem> AllTreatments { get; } = new();

    public EditTreatmentsViewModel(
        ITreatmentService treatmentService,
        IRoleService roleService,
        Action<ViewModelBase> navigateTo,
        Action? goBack = null)
    {
        _treatmentService = treatmentService;
        _roleService = roleService;
        _navigateTo = navigateTo;
        _goBack = goBack;
        _ = LoadAllAsync();
    }

    [RelayCommand]
    public async Task LoadAllAsync()
    {
        try
        {
            IsLoading = true;
            StatusMessage = null;

            var items = await _treatmentService.GetAllTreatmentsItemsAsync();
            AllTreatments.Clear();

            if (items != null)
            {
                foreach (var t in items.OrderBy(t => t.Name))
                {
                    AllTreatments.Add(t);
                }
            }

            IsEmpty = AllTreatments.Count == 0;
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
    public void OpenTreatmentDialog(TreatmentItem treatment)
    {
        SelectedTreatment = treatment;
        IsDialogVisible = true;
    }

    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        SelectedTreatment = null;
    }

    
    

    [RelayCommand]
    public async Task DeleteTreatmentAsync(TreatmentItem? treatment)
    {
        var target = treatment ?? SelectedTreatment;
        if (target == null) return;

        try
        {
            IsLoading = true;
            StatusMessage = null;
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            await _treatmentService.DeleteTreatmentItemAsync(target.Id,ct);
            AllTreatments.Remove(target);
            IsEmpty = AllTreatments.Count == 0;
            IsDialogVisible = false;
            SelectedTreatment = null;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Błąd usuwania zabiegu: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void GoBack() => _goBack?.Invoke();

    [RelayCommand]
    private void GoToAdd()
    { 
        _navigateTo(new AddTreatmentsViewModel(_treatmentService,_roleService, _navigateTo, _goBack)); 
    }

    [RelayCommand]
    private void GoToEditSelectedTreatment(TreatmentItem? treatment)
    {
        if (treatment is null) return;

        _navigateTo(new EditSelectedTreatmentViewModel(
            _treatmentService,
            _roleService,
            _navigateTo,
            treatment,
            _goBack));
    }
}