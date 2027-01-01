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

public partial class EditSelectedTreatmentViewModel : ViewModelBase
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
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _durationMinutes = "15";
    [ObservableProperty] private string _type = string.Empty;
    [ObservableProperty] private string _price = "50";
    [ObservableProperty] private int _requiredRoleId = 1;
    [ObservableProperty] private string _flag = "0_S_1";
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private int _treatmentId = 0;
    private readonly string _initialFlag;
    [ObservableProperty] private ObservableCollection<RoleItem> _roles = new();

    [ObservableProperty] private RoleItem _requiredRole;

    private readonly IRoleService _roleService;

    public ObservableCollection<TreatmentItem> AvailableTreatments { get; } = new();
    public ObservableCollection<RuleItem> SelectedRules { get; } = new();

    public partial class RuleItem : ObservableObject
    {
        public int id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string RelationType { get; init; } = "G";
        [ObservableProperty] private int _relationId;
    }
    public ObservableCollection<TreatmentItem> AllTreatments { get; } = new();

    public EditSelectedTreatmentViewModel(
        ITreatmentService treatmentService,
        IRoleService roleService,
        Action<ViewModelBase> navigateTo,
        TreatmentItem selectedTreatment,
        Action? goBack = null)
    {
        _treatmentService = treatmentService;
        _roleService = roleService;
        _navigateTo = navigateTo;
        _goBack = goBack;
        _treatmentId = selectedTreatment.Id;
        Name = selectedTreatment.Name;
        Description = selectedTreatment.Description ?? string.Empty;
        DurationMinutes = selectedTreatment.DurationMinutes.ToString();
        Type = selectedTreatment.Type ?? string.Empty;
        Price = selectedTreatment.Price.ToString("0.##");
        RequiredRoleId = selectedTreatment.RequiredRoleId;
        _initialFlag = selectedTreatment.Flag ?? string.Empty;

        _ = LoadAllAsync();
    }
    [RelayCommand]
    private void GoBack()
    {
        _navigateTo(new EditTreatmentsViewModel(_treatmentService, _roleService,_navigateTo, _goBack));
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
            ParseExistingFlags(_initialFlag);
            FilterTreatments();
            
            var rolesItemsAsync = await _roleService.GetAllRolesItemsAsync();

            Roles.Clear();
            if (rolesItemsAsync != null)
            {
                foreach (var roleItem in rolesItemsAsync.Where(r => r != null))
                {
                    Roles.Add(roleItem);
                }
            }

            try
            {
                RequiredRole = await _roleService.GetRoleItemAsync(RequiredRoleId);
            }
            catch (Exception ex)
            {
                RequiredRole = null;
            }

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

    private void ParseExistingFlags(string flagString)
    {
        SelectedRules.Clear();
        if (string.IsNullOrWhiteSpace(flagString)) return;

        foreach (var seg in flagString.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = seg.Split('_');
            if (parts.Length == 3 &&
                int.TryParse(parts[0], out var relationId) &&
                int.TryParse(parts[2], out var targetId))
            {
                var target = AllTreatments.FirstOrDefault(t => t.Id == targetId);
                SelectedRules.Add(new RuleItem
                {
                    id = targetId,
                    Name = target?.Name ?? $"Zabieg #{targetId}",
                    RelationType = parts[1],
                    RelationId = relationId
                });
            }
        }
    }

    [RelayCommand]
    public void CloseAddDialog()
    {
        IsAddDialogVisible = false;
        IsAddDialogOff = true;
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
        var filtered = AllTreatments.Where(t => !usedIds.Contains(t.Id) && t.Id != TreatmentId);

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
    public async Task SaveChangesAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            StatusMessage = "Podaj nazwę zabiegu.";
            return;
        }

        if (!int.TryParse(DurationMinutes, out var duration) || duration <= 0)
        {
            StatusMessage = "Podaj poprawny czas trwania w minutach.";
            return;
        }

        var normalizedPrice = (Price ?? string.Empty).Replace(',', '.');
        if (!int.TryParse(Price, out var price) || price < 0)
        {
            StatusMessage = "Podaj poprawną cenę (liczba całkowita).";
            return;
        }

        Flag = SelectedRules.Count > 0
            ? string.Join("&", SelectedRules.Select(r => $"{r.RelationId}_{r.RelationType}_{r.id}"))
            : string.Empty;

        if (Flag.Length >= 50)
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
            RequiredRoleId = RequiredRole.Id;

            var updatedTreatment = new UpdateTreatmentDto
            {
                Name = Name.Trim(),
                Description = (Description ?? string.Empty).Trim(),
                DurationMinutes = duration,
                Type = (Type ?? string.Empty).Trim(),
                Price = price,
                RequiredRoleId = RequiredRoleId,
                Flag = Flag.Trim()
            };

            var isSuccess = await _treatmentService.UpdateTreatmentItemAsync(TreatmentId, updatedTreatment, ct);
            if (isSuccess)
            {
                IsDialogVisible = true;
            }
            else
            {
                StatusMessage = "Błąd zapisu zabiegu";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Błąd zapisu zabiegu: {ex.Message}";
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

    
    
}