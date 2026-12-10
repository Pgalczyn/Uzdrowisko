using Algorithm;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedStructures.Dtos.Appointment;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GenScheduleController: ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    private readonly Scheduler _scheduler;
    public GenScheduleController(UzdrowiskoDbContext dbContext, Scheduler scheduler)
    {
        
        _dbContext = dbContext;
        _scheduler = scheduler;
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetScheduleByEmployeeId(int id)
    {
        var patient =await _dbContext.Patients.FindAsync(id);
        if (patient == null)
        {
            return NotFound("Pacjent o takim id nie istnieje");
        }
        
        var stay =await _dbContext.Stays.FirstOrDefaultAsync(s =>  s.PatientId == id&& s.Active == true);

        if (stay == null)
        {
            return NotFound($"Nie ma pobytu dla danego pacjenta");
        }

        var fromDate = stay.DateFrom;
        var toDate = stay.DateTo;

        var appointments = await _dbContext.Appointments
            .Include(a => a.Schedule)
            .ThenInclude(s => s.Stay)
            .Include(a => a.Treatment)
            .Include(a => a.Employee)
            .Include(a => a.Room)
            .Where(a => a.Date >= fromDate && a.Date <= toDate)
            .OrderBy(a => a.Date)
            .ThenBy(a => a.TimeFrom)
            .ToListAsync();

        
        var employees = await _dbContext.Employees.ToListAsync();
        var rooms = await _dbContext.Rooms.ToListAsync();
        
        
        var prescribedTreatmentsRaw = await _dbContext.PrescribedTreatments
            .Include(s => s.Stay)
            .Include(s => s.Treatment)
            .Where(s => s.Stay.PatientId == id && s.Stay.Active == true)
            .ToListAsync();
        
        var prescribedTreatments = prescribedTreatmentsRaw
            .SelectMany(t => Enumerable.Repeat(t.Treatment, t.Quantity))
            .ToList();
        
        
        var patientSchedule = await _dbContext.Schedules
            .Include(s=> s.Stay)
            .Include(sch => sch.Appointments)
            .Where(sch => sch.Stay.PatientId == id && sch.Stay.Active == true)
            .FirstOrDefaultAsync();

        if (patientSchedule == null)
        {
            return NotFound("Brak Harmonogramu");
        }
        
        if (!employees.Any() || !rooms.Any() || !prescribedTreatments.Any())
        {
            return BadRequest("Brak wystarczających danych w bazie (pracowników, gabinetów lub zabiegów) do wygenerowania planu.");
        }
        
        var blocksTaken = new List<BlockedTime>();
        
        var existingAppointmentIds = patientSchedule.Appointments.Select(a => a.Id).ToHashSet();

        _scheduler.GenSchedule(appointments,rooms,employees,prescribedTreatments,patientSchedule,blocksTaken,null);

        if (_scheduler.failureReason == "No failure")
        {
            await _dbContext.SaveChangesAsync();
            
            var response = patientSchedule.Appointments
                .Where(a => !existingAppointmentIds.Contains(a.Id))
                .Select(a => new
                {
                    a.Id,
                    a.ScheduleId,
                    a.TreatmentId,
                    a.EmployeeId,
                    a.RoomId,
                    a.Date,
                    a.TimeFrom,
                    a.TimeTo,
                    a.Status,
                    a.Notes
                }).ToList();
        
            return Ok(response);
        }
        else
        {
            return UnprocessableEntity(new
            {
                error = "Nie udało się wygenerować harmonogramu.",
                reason = _scheduler.failureReason
            });
        }
    }
    [HttpGet("possible")]
    public async Task<IActionResult> GetPossibleAppointments(
        [FromQuery] int patientId,
        [FromQuery] int treatmentId,
        [FromQuery] DateOnly date)
    {
        var treatment = await _dbContext.Treatments.FindAsync(treatmentId);
        if (treatment == null)
        {
            return NotFound("Zabieg nie istnieje");
        }

        var patientSchedule = await _dbContext.Schedules
            .Include(s => s.Stay)
            .Include(s => s.Appointments)
            .FirstOrDefaultAsync(s => s.Stay.PatientId == patientId && s.Stay.Active == true);

        if (patientSchedule == null)
        {
            return NotFound("Brak aktywnego harmonogramu dla pacjenta");
        }

        var appointments = await _dbContext.Appointments
            .Include(a => a.Schedule)
            .ThenInclude(s => s.Stay)
            .Include(a => a.Treatment)
            .Where(a => a.Date == date)
            .ToListAsync();

        var rooms = await _dbContext.Rooms.ToListAsync();
        var employees = await _dbContext.Employees.ToListAsync();

        var possibleSlots = _scheduler.PossibleAppointments(
            appointments,
            rooms,
            employees,
            patientSchedule,
            treatment,
            date,
            date.AddDays(1)
        );

        var response = possibleSlots.Select(a => new
        {
            a.Id,
            a.ScheduleId,
            a.TreatmentId,
            a.EmployeeId,
            a.RoomId,
            a.Date,
            a.TimeFrom,
            a.TimeTo,
            a.Status,
            a.Notes
        }).ToList();

        return Ok(response);
    }
    [HttpPost("book-selected/{patientId:int}")]
    public async Task<IActionResult> BookSelectedAppointments(
        int patientId,
        [FromBody] List<CreateAppointmentDto> selectedAppointments)
    {
        if (selectedAppointments == null || !selectedAppointments.Any())
        {
            return BadRequest("Brak wybranych terminów.");
        }

        var patientSchedule = await _dbContext.Schedules
            .Include(s => s.Stay)
            .FirstOrDefaultAsync(s => s.Stay.PatientId == patientId && s.Stay.Active == true);

        if (patientSchedule == null)
        {
            return NotFound("Brak aktywnego harmonogramu dla pacjenta.");
        }

        var appointmentsToInsert = selectedAppointments.Select(slot => new Appointment
        {
            ScheduleId = patientSchedule.Id,
            TreatmentId = slot.TreatmentId,
            EmployeeId = slot.EmployeeId,
            RoomId = slot.RoomId,
            Date = slot.Date,
            TimeFrom = slot.TimeFrom,
            TimeTo = slot.TimeTo,
            Status = "Zaplanowana",
            Notes = slot.Notes
        }).ToList();

        _dbContext.Appointments.AddRange(appointmentsToInsert);
        await _dbContext.SaveChangesAsync();

        return Ok();
    }
}