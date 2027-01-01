using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Employee;
using SharedStructures.Dtos.Role;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class RegisterEmployeeViewModel : ViewModelBase
{
    private readonly IEmployeeService _employeeService;
    private readonly IRoleService _roleService;

    public ObservableCollection<RoleItem> Roles { get; } = new();

    [ObservableProperty]
    private string _errorMessage = string.Empty;
    [ObservableProperty]
    private string _successMessage = string.Empty;

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _surname = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _dateOfBirth = string.Empty;
    [ObservableProperty] private string _phoneNumber = string.Empty;
    [ObservableProperty] private string _address = string.Empty;
    [ObservableProperty] private string _city = string.Empty;
    [ObservableProperty] private string _postalCode = string.Empty;
    [ObservableProperty] private string? _selectedRole;
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private string _generatedPasswordDisplay = string.Empty;
    private readonly Action _goBack;
    public ObservableCollection<RoleItem> SelectedRoles { get; } = new();
    
    

    [ObservableProperty] private string _selectedRolesText = "Wybierz role";

    public RegisterEmployeeViewModel(IEmployeeService employeeService,IRoleService roleService, Action goBack)
    {
        _employeeService = employeeService;
        _roleService = roleService;
        _goBack = goBack;
        _ = LoadRolesAsync();
    }

    private async Task LoadRolesAsync()
    {
        var roles = await _roleService.GetAllRolesItemsAsync();
        Roles.Clear();
        foreach (RoleItem r in roles) Roles.Add(r);
    }
    
    [RelayCommand]
    public async Task RegisterAction()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        string generatedPassword = Guid.NewGuid().ToString("N").Substring(0, 8);
        DateOnly parsedDate = DateOnly.TryParse(DateOfBirth, out var dt) ? dt : DateOnly.FromDateTime(DateTime.Today);
        List<int> selectedRoleIds = SelectedRoles.Select(r => r.Id).ToList();
        var dto = new RegisterEmployeeDto
        {
            FirstName = Name,
            LastName = Surname,
            Email = Email,
            PhoneNumber = PhoneNumber,
            DateOfBirth = parsedDate,
            Address = Address,
            City = City,
            PostalCode = PostalCode,
            EmployeeRoleIds = selectedRoleIds,
            Password = generatedPassword
        };

        var (employeeItem,errorMessage) = await _employeeService.CreateEmployeeItemAsync(dto, default);

        if (employeeItem!= null)
        {
            // Console.WriteLine(employeeItem.Active);
            // Console.WriteLine(errorMessage);
            GeneratedPasswordDisplay = generatedPassword;
            IsDialogVisible = true;
            SuccessMessage = "Pracownik został pomyślnie zarejestrowany!";
        }
        else
        {
            ErrorMessage = errorMessage;
        }
    }
    [RelayCommand]
    public void RemoveSelectedRoleCommand(RoleItem roleItem)
    {
        SelectedRoles.Remove(roleItem);
    }

    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        Name = string.Empty;
        Surname = string.Empty;
        Email = string.Empty;
        DateOfBirth = string.Empty;
        PhoneNumber = string.Empty;
        SelectedRole = null;
    }
    [RelayCommand]
    private void GoBack() => _goBack();
}