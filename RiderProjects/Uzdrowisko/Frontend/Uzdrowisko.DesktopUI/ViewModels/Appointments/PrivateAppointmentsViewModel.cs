using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Uzdrowisko.DesktopUI.Models;
using Uzdrowisko.DesktopUI.Services.Abstractions;

namespace Uzdrowisko.DesktopUI.ViewModels;

public partial class PrivateAppointmentsViewModel : ViewModelBase
{
    private readonly ITreatmentService _treatmentService;
    private readonly IAppointmentService _appointmentService;
    private readonly Action<ViewModelBase> _navigateTo;

    [ObservableProperty] private int _remainingBalance = 0;
    [ObservableProperty] private string _pendingPayments;
    [ObservableProperty] private bool _isEmpty = true;
    private IGenSchedule _genScheduleService;
    public ObservableCollection<AppointmentItem> PrivateTreatments { get; } = new();
    

    public PrivateAppointmentsViewModel(ITreatmentService treatmentService ,IAppointmentService appointmentService,IGenSchedule genScheduleService, Action<ViewModelBase> navigateTo)
    {
        _treatmentService = treatmentService;
        _appointmentService = appointmentService;
        _genScheduleService=genScheduleService;
        _navigateTo = navigateTo; 
    }
    
    [RelayCommand]
    public void GoToTreatments()
    {
        _navigateTo(new TreatmentsViewModel(_treatmentService, _appointmentService, _genScheduleService, _navigateTo));
    }

}
