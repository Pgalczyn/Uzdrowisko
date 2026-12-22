using System.Security.Claims;
using Algorithm;
using Algorithm.PlanCostEvaluators;
using Algorithm.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using SharedStructures.Dtos.Appointment;
using SharedStructures.Dtos.Schedule;
using SharedStructures.Enums;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GenScheduleController: ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    private readonly Scheduler _scheduler;
    private readonly ILogger<GenScheduleController> _logger;

    public GenScheduleController(UzdrowiskoDbContext dbContext, Scheduler scheduler, ILogger<GenScheduleController> logger)
    {
        
        _dbContext = dbContext;
        _scheduler = scheduler;
        _logger = logger;

    }

    [HttpPost("{id}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz,Pacjent,Fizjoterapeuta")]
   // [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<IActionResult> GetScheduleByEmployeeId([FromBody] CostFunctionDto costEvaluator, int id)
    {
        _logger.LogInformation(
            "Uruchamiam GenSchedule dla pacjenta {PatientId}");
        if (User.IsInRole("Pacjent"))
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                          User.FindFirstValue(JwtRegisteredClaimNames.Sub);

            if (!int.TryParse(idClaim, out var userId) || userId != id)
            {
                return Forbid();
            }
        }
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
        var toDate = stay.DateTo.AddDays(-1);

        var appointments = await _dbContext.Appointments
            .Include(a => a.Schedule)
            .ThenInclude(s => s.Stay)
            .Include(a => a.Treatment)
            .Include(a => a.Employee)
            .Include(a => a.Room)
            .Where(a => a.Date >= fromDate && a.Date <= toDate && a.Status != "Anulowane" && a.Status != "Usuniety")
            .OrderBy(a => a.Date)
            .ThenBy(a => a.TimeFrom)
            .ToListAsync();

        
        var employees = await _dbContext.Employees
            .Include(r => r.RolesCollection)
            .ToListAsync();
        var rooms = await _dbContext.Rooms.ToListAsync();
        
        
        var prescribedTreatmentsRaw = await _dbContext.PrescribedTreatments
            .Include(s => s.Stay)
            .Include(s => s.Treatment)
            .ThenInclude(t => t.RequiredRole) 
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

        PlanCostEvaluator evaluator = costEvaluator.Evaluator switch
        {
            CostEvaluator.Clustered => new ClusteredEvaluator(),
            CostEvaluator.ClusteredWithUniformDays => new ClusteredWithUniformDaysEvaluator(),
            CostEvaluator.Evening => new EveningEvaluator(),
            CostEvaluator.Morning => new MorningEvaluator(),
            _ => new UniformEvaluator()
        };
        _logger.LogInformation(
            "Uruchamiam GenSchedule dla pacjenta {PatientId}. Liczba zabiegów: {Count}",
            id,
            prescribedTreatments.Count);

        _scheduler.GenSchedule(appointments,rooms,employees,prescribedTreatments,patientSchedule,blocksTaken,evaluator);

        if (_scheduler.failureReason == "No failure")
        {
            Console.WriteLine("_scheduler.failureReason kurwaaaaa");
            await _dbContext.SaveChangesAsync();
            
            var response = patientSchedule.Appointments
                .Where(a => !existingAppointmentIds.Contains(a.Id))
                .Select(    a => new AppointmentResponseDto
                {
                    Id = a.Id,
                    ScheduleId = a.ScheduleId,
                    TreatmentId = a.TreatmentId,
                    EmployeeId = a.EmployeeId,
                    RoomId = a.RoomId,
                    Date = a.Date,
                    TimeFrom = a.TimeFrom,
                    TimeTo = a.TimeTo,
                    Status = a.Status,
                    Notes = a.Notes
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
    // [Authorize(Roles = "Pacjent")] przy przekładaniu zabiegów pracownicy też mogą to wylistować
    public async Task<IActionResult> GetPossibleAppointments(
        [FromQuery] int treatmentId,
        [FromQuery] DateOnly date)
    {
        var patientId = GetUserIdFromToken();
        
        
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
            .Where(a => a.Date == date && a.Status != "Anulowane" && a.Status != "Usuniety")
            .ToListAsync();

        var rooms = await _dbContext.Rooms.ToListAsync();
        var employees = await _dbContext.Employees
            .Include(r => r.RolesCollection)
            .ToListAsync();
        

        var possibleSlots = _scheduler.PossibleAppointments(
            appointments,
            rooms,
            employees,
            patientSchedule,
            treatment,
            date,
            date.AddDays(-1)
        );
        var patientBusy = appointments
            .Where(a => a.Schedule.Stay.PatientId == patientId)
            .ToList();

        var employeeBusy = appointments
            .Where(a => a.EmployeeId != null)
            .ToList();

        var roomBusy = appointments;

        var free = possibleSlots
            .Where(s =>
                !patientBusy.Any(b => s.TimeFrom <= b.TimeTo && b.TimeFrom <= s.TimeTo) &&
                !employeeBusy.Any(b => b.EmployeeId == s.EmployeeId && s.TimeFrom <= b.TimeTo && b.TimeFrom <= s.TimeTo) &&
                !roomBusy.Any(b => b.RoomId == s.RoomId && s.TimeFrom <= b.TimeTo && b.TimeFrom <= s.TimeTo))
            .ToList();

        var response = free.Select(a => new AppointmentResponseDto
        {
            Id = a.Id,
            ScheduleId = a.ScheduleId,
            TreatmentId = a.TreatmentId,
            EmployeeId = a.EmployeeId,
            EmployeeFullName = a.Employee != null ? (a.Employee.Name + " " + a.Employee.Surname) : string.Empty,
            RoomId = a.RoomId,
            RoomNumber = a.Room.Number,
            Date = a.Date,
            TimeFrom = a.TimeFrom,
            TimeTo = a.TimeTo,
            Status = a.Status,
            Notes = a.Notes
        }).ToList();

        return Ok(response);
    }
    [HttpPost("book-selected/")]
    [Authorize(Roles = "Pacjent")]
    public async Task<IActionResult> BookSelectedAppointments( [FromBody] List<CreateAppointmentDto>? selectedAppointments)
    {
        var patientId = GetUserIdFromToken();
        Console.WriteLine("AAA");

        if (selectedAppointments == null || !selectedAppointments.Any())
        {
            return BadRequest("Brak wybranych terminów.");
        }
        Console.WriteLine(patientId);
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
            Status = "Zaplanowane",
            Notes = slot.Notes
        }).ToList();
        Console.WriteLine(appointmentsToInsert[0].ScheduleId);
        _dbContext.Appointments.AddRange(appointmentsToInsert);
        await _dbContext.SaveChangesAsync();

        return Ok();
    }
    
    private int? GetUserIdFromToken()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                      User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(idClaim, out var userId) ? userId : null;
    }
}