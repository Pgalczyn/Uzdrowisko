using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class ChooseAppointmentDateViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    private readonly Action<ViewModelBase> _navigateTo;

    [ObservableProperty] private bool _isPostponeDialogVisible = true;
    [ObservableProperty] private AppointmentItem? _selectedTime;
    [ObservableProperty] private DateTime? _selectedDate = DateTime.Today;
    [ObservableProperty] private TimeOnly? _treatmentTime;
    [ObservableProperty] private decimal _fullPrice;
    [ObservableProperty] private decimal _price;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isDialogVisible;
    [ObservableProperty] private PrescribedTreatmentItem? _selectedTreatment;

    public ObservableCollection<AppointmentItem> TreatmentTimes { get; } = new();
    public ObservableCollection<PrescribedTreatmentItem> SelectedPrescribedTreatments { get; } = new();
    public ObservableCollection<TreatmentItem> SelectedTreatments { get; } = new();

    public ChooseAppointmentDateViewModel(
        ITreatmentService treatmentService,
        IAppointmentService service,
        Action<ViewModelBase> navigateTo,
        ObservableCollection<PrescribedTreatmentItem> selectedAppointments)
    {
        _treatmentService = treatmentService;
        _appointmentService = service;
        _navigateTo = navigateTo;

        _ = InitializeDataAsync(selectedAppointments);
    }

    private async Task InitializeDataAsync(ObservableCollection<PrescribedTreatmentItem>? selectedAppointments)
    {
        if (selectedAppointments == null) return;

        foreach (var item in selectedAppointments)
        {
            var fullTreatment = await _treatmentService.GetTreatmentItemAsync(item.TreatmentId);
            if (fullTreatment != null)
            {
                SelectedTreatments.Add(fullTreatment);
            }

            for (int i = 0; i < item.Quantity; i++)
            {
                SelectedPrescribedTreatments.Add(new PrescribedTreatmentItem
                {
                    TreatmentId = item.TreatmentId,
                    TreatmentName = $"{item.TreatmentName} ({i + 1}/{item.Quantity})",
                    Quantity = 1
                });

                if (fullTreatment != null)
                {
                    FullPrice += fullTreatment.Price;
                }
            }
        }

        if (SelectedPrescribedTreatments.Count > 0)
        {
            SelectedTreatment = SelectedPrescribedTreatments[0];
        }

        LoadAvailableAppointments();
    }

    partial void OnSelectedTreatmentChanged(PrescribedTreatmentItem? value)
    {
        if (value is null) return;

        var matchingTreatment = SelectedTreatments.FirstOrDefault(t => t.Id == value.TreatmentId);
        Price = matchingTreatment?.Price ?? 0;

        LoadAvailableAppointments();
    }

    partial void OnSelectedDateChanged(DateTime? value)
    {
        if (SelectedTreatment is null || value is null) return;
        LoadAvailableAppointments();
    }

    [RelayCommand]
    private void RemoveTreatment(PrescribedTreatmentItem? item)
    {
        if (item is null) return;

        SelectedPrescribedTreatments.Remove(item);

        var matchingTreatment = SelectedTreatments.FirstOrDefault(t => t.Id == item.TreatmentId);
        if (matchingTreatment != null)
        {
            SelectedTreatments.Remove(matchingTreatment);
        }

        FullPrice = SelectedPrescribedTreatments.Sum(p =>
        {
            var t = SelectedTreatments.FirstOrDefault(x => x.Id == p.TreatmentId);
            return (t?.Price ?? 0) * p.Quantity;
        });

        if (SelectedTreatment == item)
        {
            SelectedTreatment = SelectedPrescribedTreatments.FirstOrDefault();
        }
    }

    private void LoadAvailableAppointments()
    {
        TreatmentTimes.Clear();
        if (SelectedTreatment is null || SelectedDate is null) return;
    }

    [RelayCommand]
    public void CloseAppointmentDateView()
    {
        _navigateTo(new TreatmentsViewModel(_treatmentService, _appointmentService, _navigateTo));
    }

    [RelayCommand]
    public void CloseDialog()
    {
        IsDialogVisible = false;
    }

    [RelayCommand]
    public void GoBack()
    {
        _navigateTo(new PrivateAppointmentsViewModel(_treatmentService, _appointmentService, _navigateTo));
    }

    [RelayCommand]
    public void BookAppointments()
    {
        IsDialogVisible = true;
    }
}