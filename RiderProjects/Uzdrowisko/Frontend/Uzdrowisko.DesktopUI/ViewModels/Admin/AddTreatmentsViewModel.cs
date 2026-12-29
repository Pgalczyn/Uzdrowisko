using System;
using System.Collections.Generic;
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

public partial class AddTreatmentsViewModel : ViewModelBase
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

    [ObservableProperty] private string _newName = string.Empty;
    [ObservableProperty] private string _newDescription = string.Empty;
    [ObservableProperty] private string _newDurationMinutes = "15";
    [ObservableProperty] private string _newType = string.Empty;
    [ObservableProperty] private string _newPrice = "50";
    [ObservableProperty] private int _newRequiredRoleId = 1;
    [ObservableProperty] private string _newFlag = "0_S_1";
    [ObservableProperty] private string _searchText = string.Empty;

    [ObservableProperty] private ObservableCollection<RoleItem> _roles = new();

    [ObservableProperty] private RoleItem _requiredRole;

    private readonly IRoleService _roleService;
    // [ObservableProperty] private TreatmentItem? _selectedTreatment;
    

    public ObservableCollection<TreatmentItem> AvailableTreatments { get; } = new();
    public ObservableCollection<RuleItem> SelectedRules { get; } = new();

    public partial class RuleItem : ObservableObject
    {
        public int id { get; init; }
        public string Name { get; init; } = string.Empty;
        [ObservableProperty] private int _relationId;
    }
    public ObservableCollection<TreatmentItem> AllTreatments { get; } = new();

    public AddTreatmentsViewModel(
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
    private void GoBack()
    {
        _navigateTo(new EditTreatmentsViewModel(_treatmentService,_roleService, _navigateTo, _goBack));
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
                foreach (var t in items.Where(t => t != null).OrderBy(t => t.Name ?? string.Empty))
                {
                    AllTreatments.Add(t);
                }
            }

            var rolesItemsAsync = await _roleService.GetAllRolesItemsAsync();

            Roles.Clear();
            if (rolesItemsAsync != null)
            {
                foreach (var roleItem in rolesItemsAsync.Where(r => r != null))
                {
                    Roles.Add(roleItem);
                }
            }

            IsEmpty = AllTreatments.Count == 0;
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
    public void CloseDialog()
    {
        IsDialogVisible = false;
        StatusMessage = string.Empty;
        GoBack();
    }
    partial void OnSearchTextChanged(string value) => FilterTreatments();

    partial void OnSelectedTreatmentChanged(TreatmentItem? value)
    {
        if (value == null) return;

        SelectedRules.Add(new RuleItem
        {
            id = value.Id,
            Name = value.Name,
            RelationId = 0
        });
        SelectedTreatment = null;
        FilterTreatments();
    }
    [RelayCommand]
    private void RemoveRule(RuleItem? rule)
    {
        if (rule == null) return;
        SelectedRules.Remove(rule);
        FilterTreatments();
    }

    private void FilterTreatments()
    {
        var usedIds = SelectedRules.Select(r => r.id).ToHashSet();
        var filtered = AllTreatments.Where(t => !usedIds.Contains(t.Id));

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            filtered = filtered.Where(t => t.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }

        AvailableTreatments.Clear();
        foreach (var t in filtered)
        {
            AvailableTreatments.Add(t);
        }
    }
    [RelayCommand]
    public async Task AddTreatmentAsync()
    {
        if (string.IsNullOrWhiteSpace(NewName))
        {
            StatusMessage = "Podaj nazwę zabiegu.";
            return;
        }

        if (!int.TryParse(NewDurationMinutes, out var duration) || duration <= 0)
        {
            StatusMessage = "Podaj poprawny czas trwania w minutach.";
            return;
        }

        int.TryParse(NewPrice, out var price);
        NewFlag = SelectedRules.Count > 0
            ? string.Join("&", SelectedRules.Select(r => $"{r.RelationId}_S_{r.id}"))
            : string.Empty;
        if (NewFlag.Length >= 50)
        {
            StatusMessage = "Zmniejsz liczbę zależności!";
            return;
        }

        try
        {
            IsLoading = true;
            StatusMessage = null;
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            var newTreatment = new CreateTreatmentDto
            {
                Name = NewName.Trim(),
                Description = NewDescription.Trim(),
                DurationMinutes = duration,
                Type = NewType.Trim(),
                Price = price,
                RequiredRoleId = NewRequiredRoleId,
                Flag = NewFlag.Trim()
            };

            await _treatmentService.CreateTreatmentItemAsync(newTreatment, ct);
            IsDialogVisible = true;

        }
        catch (Exception ex)
        {
            StatusMessage = $"Błąd dodawania zabiegu: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    
}