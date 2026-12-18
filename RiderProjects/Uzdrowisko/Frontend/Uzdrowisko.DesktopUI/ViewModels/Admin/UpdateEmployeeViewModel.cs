using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Employee;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class UpdateEmployeeViewModel : ViewModelBase
{
    private readonly IEmployeeService _employeeService;
    private readonly Action _goBack;
    private readonly int _employeeId; 

    
    public ObservableCollection<RoleItem> Roles { get; } = new();
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private string _successMessage = string.Empty;

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _surname = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _dateOfBirth = string.Empty;
    [ObservableProperty] private string _phoneNumber = string.Empty;
    [ObservableProperty] private string _address = string.Empty;
    [ObservableProperty] private string _city = string.Empty;
    [ObservableProperty] private string _postalCode = string.Empty;
    [ObservableProperty] private bool _isDialogVisible;
    
    private readonly IRoleService _roleService;
    public ObservableCollection<RoleItem> SelectedRoles { get; } = new();
    
    private CancellationTokenSource? _cts;
    public UpdateEmployeeViewModel(EmployeeItem employeeToEdit, IEmployeeService employeeService,IRoleService roleService, Action goBack)
    {
        _employeeService = employeeService;
        _roleService = roleService;
        _goBack = goBack;
        _employeeId = employeeToEdit.Id;
        Name = employeeToEdit.Name;
        Surname = employeeToEdit.Surname;
        Email = employeeToEdit.Email;
        PhoneNumber = employeeToEdit.PhoneNumber;
        foreach (var r in employeeToEdit.Roles)
            SelectedRoles.Add(r);
        Address = employeeToEdit.Address;
        City = employeeToEdit.City;
        PostalCode = employeeToEdit.PostalCode;
        _ = LoadRolesAsync();
    }

    [RelayCommand]
    public void RemoveSelectedRoleCommand(RoleItem roleItem)
    {
        SelectedRoles.Remove(roleItem);
    }

    private async Task LoadRolesAsync()
    {
        var roles = await _roleService.GetAllRolesItemsAsync();
        Roles.Clear();
        foreach (RoleItem r in roles) Roles.Add(r);
    }
    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        GoBack();
    }
    [RelayCommand]
    public async Task UpdateAction()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        DateOnly? parsedDate = null;
        List<int> selectedRoleIds = SelectedRoles.Select(r => r.Id).ToList();
        if (DateOnly.TryParse(DateOfBirth, out var dt))
        {
            parsedDate = dt;
        }

        
        if (Name != string.Empty && Surname != string.Empty && Email != string.Empty)
        {
            var dto = new UpdateEmployeeDto
            {
                Name = Name,
                Surname = Surname,
                Email = Email,
                PhoneNumber = PhoneNumber,
                DateOfBirth = parsedDate,
                RoleIds = selectedRoleIds,
                Address = Address,
                City = City,
                PostalCode = PostalCode,
            };

            try
            {
                await _employeeService.UpdateEmployeeItemAsync(_employeeId, dto, ct);

                SuccessMessage = "Dane pracownika zostały pomyślnie zaktualizowane!";
                IsDialogVisible = true;
            }
            catch (Exception ex)
            {
                ErrorMessage = "Edycja nie powiodła się. Sprawdź wpisane dane.";
            }
        }
        else
        {
            ErrorMessage = "Uzupełnij brakujące dane";
        }
    }

    

    [RelayCommand]
    private void GoBack() => _goBack();
}