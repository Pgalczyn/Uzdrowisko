using Algorithm;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class GenScheduleController: ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    public GenScheduleController(UzdrowiskoDbContext dbContext) => _dbContext = dbContext;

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


        var scheduler = new Scheduler(15,20,480,960);

        var employees = await _dbContext.Employees.ToListAsync();
        var rooms = await _dbContext.Rooms.ToListAsync();
        var randomTreatmentsDb = await _dbContext.Treatments
            .OrderBy(t => EF.Functions.Random())
            .Take(10)
            .ToListAsync();
        var patientSchedule = await _dbContext.Schedules
            .Include(s=> s.Stay)
            .Include(sch => sch.Appointments)
            .Where(sch => sch.Stay.PatientId == id && sch.Stay.Active == true)
            .FirstOrDefaultAsync();

        if (patientSchedule == null)
        {
            return NotFound("Brak Harmonogramu");
        }
        
        if (!employees.Any() || !rooms.Any() || !randomTreatmentsDb.Any())
        {
            return BadRequest("Brak wystarczających danych w bazie (pracowników, gabinetów lub zabiegów) do wygenerowania planu.");
        }
        
        var blocksTaken = new List<BlockedTime>();
        
        scheduler.GenSchedule(appointments,rooms,employees,randomTreatmentsDb,patientSchedule,blocksTaken,null);
        
        var existingAppointmentIds = patientSchedule.Appointments.Select(a => a.Id).ToHashSet();

        if (scheduler.failureReason == "No failure")
        {
            await _dbContext.SaveChangesAsync();
            
            var response = patientSchedule.Appointments
                .Where(a => !existingAppointmentIds.Contains(a.Id)) // działa w RAM, zero zapytań do SQL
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
                reason = scheduler.failureReason
            });
        }
    }
    
}