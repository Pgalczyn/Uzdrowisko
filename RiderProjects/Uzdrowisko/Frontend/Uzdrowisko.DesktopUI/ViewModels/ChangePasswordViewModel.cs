using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos;
using SharedStructures.Dtos.Patient;
using SharedStructures.Dtos.Stay;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class ChangePasswordViewModel : ViewModelBase
{
    private readonly IPatientService _patientService;
    private readonly IEmployeeService _employeeService;
    private readonly IStayService _stayService;
    private readonly Action _goBack;
    private readonly int _userId;
    private readonly bool _isPatient;

    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _successMessage = string.Empty;

    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _newPassword = string.Empty;
    [ObservableProperty] private string? _stayStatusMessage;

    private CancellationTokenSource? _cts;
    [ObservableProperty] private string _newPasswordRepeated;
    [ObservableProperty] private string _oldPassword;
    [ObservableProperty] public bool _isMessageDialogVisible;

    public ChangePasswordViewModel(
        IEmployeeService employeeService,
        IPatientService patientService)
    {
        _patientService = patientService;
        _employeeService = employeeService;
        _userId = UserSession.UserId;
        _isPatient = !UserSession.IsEmployee;
        _isMessageDialogVisible = false;

    }

    [RelayCommand]
    public async Task UpdateAction()
    {
        StatusMessage = string.Empty;
        SuccessMessage = string.Empty;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var newPasswordDto = new ChangePasswordDto { UserId = _userId,OldPassword = OldPassword,NewPassword = NewPassword};
        if (NewPassword.Equals(NewPasswordRepeated))
        {
            try
            {
                if (_isPatient)
                {
                    var result = await _patientService.ChangePasswordItemAsync(_userId, newPasswordDto, ct);
                    if (result == null)
                    {
                        IsMessageDialogVisible = true;
                        StatusMessage = string.Empty;
                    }
                    else
                    {
                        StatusMessage = result;
                    }
                }
                else
                {
                    var result = await _employeeService.ChangePasswordItemAsync(_userId, newPasswordDto, ct);
                    if (result == null)
                    {
                        IsMessageDialogVisible = true;
                        StatusMessage = string.Empty;
                    }
                    else
                    {
                        StatusMessage = result;
                    }
                }


            }
            catch (Exception)
            {
                StatusMessage = "Edycja nie powiodła się. Sprawdź wpisane dane.";
            }
        }
        else
        {
            StatusMessage = "Hasła się nie zgadzają.";
        }
    }
    

    [RelayCommand]
    private void GoBack() => _goBack();

    [RelayCommand]
    public void CloseMessageDialog()
    {
        IsMessageDialogVisible = false;
        OldPassword = string.Empty;
        NewPassword = string.Empty;
        NewPasswordRepeated = string.Empty;
        
    }
    
}