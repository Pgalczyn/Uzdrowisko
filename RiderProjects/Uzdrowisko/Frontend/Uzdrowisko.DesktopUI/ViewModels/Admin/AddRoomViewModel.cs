using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.JavaScript;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Patient;
using SharedStructures.Dtos.Room;
using SharedStructures.Dtos.Stay;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class AddRoomViewModel : ViewModelBase
{
    
    private readonly Action _goBack;

    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private string _successMessage = string.Empty;
    private readonly IRoomService _roomService;
    private CancellationTokenSource _cts;
    [ObservableProperty] public string _number;
    [ObservableProperty] public string _name;
    [ObservableProperty] public string _location;
    [ObservableProperty] public int? _capacity;
    [ObservableProperty] public int? _treatmentId;
    [ObservableProperty] private bool _IsDialogVisible;
    private readonly ITreatmentService _treatmentService;
    [ObservableProperty] public List<TreatmentItem> _availableTreatments;
    [ObservableProperty] private TreatmentItem _selectedTreatment;

    public AddRoomViewModel(IRoomService roomService,ITreatmentService treatmentService, Action goBack)
    {
        _roomService = roomService;
        _treatmentService = treatmentService;
        _goBack = goBack;
        
        _ = LoadAvailableTreatmentsAsync();
    }


    public async Task LoadAvailableTreatmentsAsync()
    {
        try
        {
            var available = await _treatmentService.GetAllTreatmentsItemsAsync();
            AvailableTreatments = available.ToList();
        }
        catch (Exception ex)
        {
            _errorMessage = "Nie udało się załadować zabiegów!";
        }
    }
    [RelayCommand]
    public async Task AddRoomAction()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        TreatmentId = _selectedTreatment.Id;
        
        var dto = new CreateRoomDto()
        {
            Name = Name,
            Capacity = _capacity,
            Location = _location,
            Number = _number,
            TreatmentId = _treatmentId
        };

        var roomItem = await _roomService.CreateRoomItemAsync(dto, ct);

        if (roomItem == null)
        {
            ErrorMessage = "Dodanie pokoju nie powiodło się. Sprawdź wpisane dane.";
            return;
        }
        else
        {
            SuccessMessage = "Pokój został dodany.";
        }
    }

    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
        _goBack.Invoke();
    }

    [RelayCommand]
    private void GoBack() => _goBack();
}