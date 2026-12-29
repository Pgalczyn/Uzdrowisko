using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SharedStructures.Dtos.Employee;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class RoomsViewModel : ViewModelBase
{
    private CancellationTokenSource? _cts;
    private readonly IRoomService _roomService;
    private List<RoomItem> _allRooms;
    [ObservableProperty] private RoomItem _selectedRoom;
    [ObservableProperty] private bool _isDialogVisible;
    private readonly Action _goBack;
    private object _GoToCreateRoomCommand;
    private readonly Action _addRoom;
    private readonly Action<RoomItem> _editRoom;


    public RoomsViewModel(IRoomService roomService, Action addRoom, Action<RoomItem> editRoom , Action goBack)
    {
        _roomService = roomService;
        _goBack = goBack;
        _addRoom = addRoom;
        _editRoom = editRoom;
        _isDialogVisible = false;
        _ = LoadAllRoomsAsync();
    }

    [RelayCommand]
    public async Task LoadAllRoomsAsync()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            var items = await _roomService.GetAllRoomItemsAsync(ct);
            _allRooms = items?.ToList() ?? new List<RoomItem>();
            RoomListItemDtos.Clear();
            if (items != null)
                foreach (var item in items)
                    RoomListItemDtos.Add(item);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (!ct.IsCancellationRequested) IsLoading = false;
        }
    }

    public ObservableCollection<RoomItem> RoomListItemDtos { get; } = new();

    public bool IsLoading { get; set; }

    
    

    [RelayCommand]
    public void OpenCreateRoom()
    {
        _addRoom.Invoke();
    }
    

    [RelayCommand]
    public void OpenEditRooms(RoomItem room)
    {
        SelectedRoom = room;
        _editRoom.Invoke(SelectedRoom);
    }
    [RelayCommand]
    public void OpenRemoveDialog(RoomItem room)
    {
        SelectedRoom = room;
        IsDialogVisible = true;
    }

    // [RelayCommand]
    // private void GoToEdit(RoomItem employee)
    // {
    //     _goToEdit(employee);
    // }

    [RelayCommand]
    public async Task RemoveRoomAsync()
    {
        if (SelectedRoom == null) return;

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            IsLoading = true;
            await _roomService.DeleteRoomItemAsync(SelectedRoom.Id, ct);
            RoomListItemDtos.Remove(SelectedRoom);
            CloseRemoveDialog();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Błąd usuwania pokoju: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public void CloseRemoveDialog()
    {
        IsDialogVisible = false;
    }

    [RelayCommand]
    private void GoBack()
    {
        _goBack.Invoke();
    }

}