using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Room;
using SharedStructures.Dtos.Treatment;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class EditRoomViewModel : ViewModelBase
{
    private readonly Action? _goBack;
    
    private CancellationTokenSource? _cts;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string? _statusMessage;
    private readonly IRoomService _roomService;
    private readonly RoomItem _selectedRoom;
    [ObservableProperty] public string _number;
    [ObservableProperty] public string _name;
    [ObservableProperty] public string _location;
    [ObservableProperty] public int? _capacity;
    [ObservableProperty] public int? _treatmentId;
    private string SuccessMessage;
    [ObservableProperty] private bool _IsDialogVisible;
    private ITreatmentService _treatmentService;
    
    [ObservableProperty] public List<TreatmentItem> _availableTreatments;
    [ObservableProperty] private TreatmentItem _selectedTreatment;


    public EditRoomViewModel(RoomItem selectedRoom, IRoomService roomService, ITreatmentService treatmentService, Action goBack)
    {
        _selectedRoom = selectedRoom;
        _roomService = roomService;
        _treatmentService = treatmentService;
        _goBack = goBack;
        _name = selectedRoom.Name;
        _location = selectedRoom.Location;
        _number = selectedRoom.Number;
        _capacity = selectedRoom.Capacity;
        _treatmentId = selectedRoom.TreatmentId;
        _IsDialogVisible = false;

        _ = LoadAvailableTreatmentsAsync();
    }


    public async Task LoadAvailableTreatmentsAsync()
    {
        try
        {
            SelectedTreatment = await _treatmentService.GetTreatmentItemAsync((int)TreatmentId);
            var available = await _treatmentService.GetAllTreatmentsItemsAsync();
            AvailableTreatments = available.ToList();
        }
        catch (Exception ex)
        {
            StatusMessage = "Nie udało się załadować zabiegów!";
        }
    }


    [RelayCommand]
    private void GoBack()
    {
        _goBack.Invoke();
    }
    

    
    [RelayCommand]
    public async Task SaveChangesAsync()
    {
        if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Number))
        {
            StatusMessage = "Nazwa i numer pokoju są wymagane.";
            return;
        }
        try
        {
            IsLoading = true;
            StatusMessage = null;
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            var dto = new UpdateRoomDto()
            {
                Name = Name,
                Capacity = Capacity,
                Location = Location,
                Number = Number,
                TreatmentId = TreatmentId
            };

            try
            {
                await _roomService.UpdateRoomItemAsync(_selectedRoom.Id,dto, ct);
                IsDialogVisible = true;
            }
            catch (Exception ex)
            {
                StatusMessage = "Edycja nie powiodła się. Sprawdź wpisane dane.";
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