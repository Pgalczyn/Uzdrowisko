using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Uzdrowisko.DesktopUI.Models;

namespace Uzdrowisko.DesktopUI.ViewModels;


//model dla ChosenAppointmentDateViewModel (wybieranie appointment)
public partial class TreatmentSlotViewModel : ObservableObject
{
    public int TreatmentId { get; init; }
    public string TreatmentName { get; init; } = "";
    public decimal Price { get; init; }
    public int DurationMinutes { get; init; }
    public string DurationDisplay => $"{DurationMinutes} min";
    public int Quantity { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppointmentDisplay))]
    private AppointmentItem? _chosenAppointment;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppointmentDisplay))]
    private DateTime? _chosenDate;

    public string AppointmentDisplay =>
        ChosenAppointment is null || ChosenDate is null
            ? "Brak ustalonego terminu"
            : $"{ChosenDate:dd.MM.yyyy}, {ChosenAppointment.TimeRangeDisplay}";
}