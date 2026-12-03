using System.Security.Claims;
using Algorithm;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using SharedStructures.Dtos.Appointment;
using SharedStructures.Dtos.Treatment;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AppointmentController: ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    
    public AppointmentController(UzdrowiskoDbContext dbContext)
        {
        _dbContext = dbContext;
        }

    [HttpGet]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GetAllAppointments()
    {
        var appointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Status != "Usuniety")
            .Select(a => new AppointmentResponseDto()
            {
                Id = a.Id,
                ScheduleId = a.ScheduleId,
                TreatmentId = a.TreatmentId,
                TreatmentName = a.Treatment.Name,
                TreatmentDurationMinutes = a.Treatment.DurationMinutes,
                PatientId = a.Schedule.Stay.PatientId,
                PatientFullName = a.Schedule.Stay.Patient.Name + " " + a.Schedule.Stay.Patient.Surname,
                EmployeeId = a.EmployeeId,
                EmployeeFullName = a.Employee.Name + " " + a.Employee.Surname,
                RoomId = a.RoomId,
                RoomName = a.Room.Name,
                RoomNumber = a.Room.Number,
                Date = a.Date,
                TimeFrom = a.TimeFrom,
                TimeTo = a.TimeTo,
                Status = a.Status,
                Notes = a.Notes,
            }).ToListAsync();
            return Ok(appointments);
    }
    
    
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentResponseDto>> GetppointmentById(int id)
    {
        var appointment = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AppointmentResponseDto()
            {
                Id = a.Id,
                ScheduleId = a.ScheduleId,
                TreatmentId = a.TreatmentId,
                TreatmentName = a.Treatment.Name,
                TreatmentDurationMinutes = a.Treatment.DurationMinutes,
                PatientId = a.Schedule.Stay.PatientId,
                PatientFullName = a.Schedule.Stay.Patient.Name + " " + a.Schedule.Stay.Patient.Surname,
                EmployeeId = a.EmployeeId,
                EmployeeFullName = a.Employee.Name + " " + a.Employee.Surname,
                RoomId = a.RoomId,
                RoomName = a.Room.Name,
                RoomNumber = a.Room.Number,
                Date = a.Date,
                TimeFrom = a.TimeFrom,
                TimeTo = a.TimeTo,
                Status = a.Status,
                Notes = a.Notes,
            }).FirstOrDefaultAsync();
        
        if (appointment== null)
        {
            return NotFound($"Nie znaleziono terminu o ID {id}.");
        }
        return Ok(appointment);
    }
    [HttpPost]
    public async Task<ActionResult<AppointmentResponseDto>> CreateTreatment(
        [FromBody] CreateAppointmentDto createAppointmentDto)
    {
        var newAppointment = new Appointment
        {
            ScheduleId = createAppointmentDto.ScheduleId,
            TreatmentId = createAppointmentDto.TreatmentId,
            EmployeeId = createAppointmentDto.EmployeeId,
            RoomId = createAppointmentDto.RoomId,
            Date = createAppointmentDto.Date,
            TimeFrom = createAppointmentDto.TimeFrom,
            TimeTo = createAppointmentDto.TimeTo,
            Status = createAppointmentDto.Status ?? "Zaplanowano",
            Notes = createAppointmentDto.Notes
        };
        
        _dbContext.Appointments.Add(newAppointment);
        await _dbContext.SaveChangesAsync();

        var response = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id == newAppointment.Id)
            .Select(a => new AppointmentResponseDto()
            {
                Id = a.Id,
                ScheduleId = a.ScheduleId,
                TreatmentId = a.TreatmentId,
                TreatmentName = a.Treatment.Name,
                TreatmentDurationMinutes = a.Treatment.DurationMinutes,
                PatientId = a.Schedule.Stay.PatientId,
                PatientFullName = a.Schedule.Stay.Patient.Name + " " + a.Schedule.Stay.Patient.Surname,
                EmployeeId = a.EmployeeId,
                EmployeeFullName = a.Employee != null ? (a.Employee.Name + " " + a.Employee.Surname) : string.Empty,
                RoomId = a.RoomId,
                RoomName = a.Room != null ? a.Room.Name : string.Empty,
                RoomNumber = a.Room != null ? a.Room.Number : string.Empty,
                Date = a.Date,
                TimeFrom = a.TimeFrom,
                TimeTo = a.TimeTo,
                Status = a.Status,
                Notes = a.Notes,
            }).FirstOrDefaultAsync();
        return CreatedAtAction(nameof(GetppointmentById), new { id = newAppointment.Id }, response);
}
    [HttpGet("{id}")]
    public async Task<ActionResult<AppointmentResponseDto>> GetAppointmentById(int id)
    {
        var appointment = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AppointmentResponseDto
            {
                Id = a.Id,
                ScheduleId = a.ScheduleId,
                TreatmentId = a.TreatmentId,
                TreatmentName = a.Treatment.Name,
                TreatmentDurationMinutes = a.Treatment.DurationMinutes,
                PatientId = a.Schedule.Stay.PatientId,
                PatientFullName = a.Schedule.Stay.Patient.Name + " " + a.Schedule.Stay.Patient.Surname,
                EmployeeId = a.EmployeeId,
                EmployeeFullName = a.Employee != null ? (a.Employee.Name + " " + a.Employee.Surname) : string.Empty,
                RoomId = a.RoomId,
                RoomName = a.Room != null ? a.Room.Name : string.Empty,
                RoomNumber = a.Room != null ? a.Room.Number : string.Empty,
                Date = a.Date,
                TimeFrom = a.TimeFrom,
                TimeTo = a.TimeTo,
                Status = a.Status,
                Notes = a.Notes
            })
            .FirstOrDefaultAsync();
        if (appointment == null)
        {
            return NotFound($"Termin o takim id: {id} nie istnieje");
        }
        return Ok(appointment);

    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteAppointmentById(int id)
    {
        var appointment = await _dbContext.Appointments.FindAsync(id);
        if (appointment == null)
        {
            return NotFound($"Nie ma takiego terminu o ID {id}.");
        }
        
        appointment.Status = "Usuniety";
        
        await _dbContext.SaveChangesAsync();
        
        return NoContent();
    }

    // [HttpGet("/Privatetreatments/{treatmentId:int}")]
    // [Authorize(Roles = "Sekretarka,Patient")]
    // public async Task<ActionResult<AppointmentResponseDto>> GetpatientPrivateTreatmentById(int treatmentId)
    // {
    //     var userId = GetUserIdFromToken();
    //     if (userId == null)
    //     {
    //         return Unauthorized();
    //     }
    //     
    //     var currentDate = DateOnly.FromDateTime(DateTime.Now); 
    //     
    //     var rawAppointments =await _dbContext.Appointments
    //         .Include(a => a.Schedule)
    //         .ThenInclude(s => s.Stay)
    //         .Where(a => a.Schedule.Stay.PatientId == userId &&
    //                     a.Date >= currentDate && a.Date<= a.Schedule.Stay.DateTo)
    //         .OrderBy(a => a.Date)
    //         .ThenBy(a => a.TreatmentId)
    //         .ToListAsync();
    //     
    //     List<List<Appointment>> groupedByDayAppointments = rawAppointments
    //         .GroupBy(app => app.Date).Select(app => app.ToList())
    //         .ToList();
    //     
    //     var scheduler = new Scheduler(15,20,480,960);
    //     
    //     var numberOfBlocksPerDay = (scheduler.endWorkHour -  scheduler.startWorkHour)/scheduler.timeBlockLength;
    //
    //     List<List<int>> availableBlocksPerDay = groupedByDayAppointments
    //         .Select(_ => Enumerable.Range(1, numberOfBlocksPerDay).ToList()).ToList();
    //     
    //     
    // }
    //
    // private int? GetUserIdFromToken()
    // {
    //     var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
    //                   User.FindFirstValue(JwtRegisteredClaimNames.Sub);
    //     return int.TryParse(idClaim, out var userId) ? userId : null;
    // }

    private DateTime? GetDateFromToken()
    {
        var expClaim = User.FindFirstValue(JwtRegisteredClaimNames.Exp);

        if (long.TryParse(expClaim,out long unixTimestamp))
        {
            return DateTimeOffset.FromUnixTimeSeconds(unixTimestamp).LocalDateTime;

        }
        return null;

    }
}