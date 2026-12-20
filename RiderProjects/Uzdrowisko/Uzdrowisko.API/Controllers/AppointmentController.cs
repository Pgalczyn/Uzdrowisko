using System.Security.Claims;
using Algorithm;
using Algorithm.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using SharedStructures.Dtos.Appointment;
using SharedStructures.Dtos.Flood;
using Uzdrowisko.API.PDF_Generation;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;


namespace Uzdrowisko.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AppointmentController : ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    private readonly Scheduler _scheduler;

    public AppointmentController(UzdrowiskoDbContext dbContext, Scheduler scheduler)
    {
        _dbContext = dbContext;
        _scheduler = scheduler;
    }
    [HttpGet]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GetAllAppointments()
    {
        var appointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a=> a.Status !="Anulowane" && a.Status !="Usuniety")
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
    
    [HttpPost]
    // [Authorize(Roles = "Pracownik SPA / Obsługa")]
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
        return CreatedAtAction(nameof(GetAppointmentById), new { id = newAppointment.Id }, response);
}
    [HttpGet("{id}")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<AppointmentResponseDto>> GetAppointmentById(int id)
    {
        var appointment = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Where(a=> a.Status !="Anulowane" && a.Status !="Usuniety")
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


    [HttpGet("{patientId:int}")]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GeneratePdfByPatientId(int patientId)
    {
        var appointments = await _dbContext.Appointments
            .Where(a => 
                        a.Date >= a.Schedule.Stay.DateFrom 
                        && a.Date <= a.Schedule.Stay.DateTo
                        && a.Schedule.Stay.PatientId == patientId
                        && a.Schedule.Stay.Active == true)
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
            .ToListAsync();
        
        var stay = await _dbContext.Stays
            .Where(s => s.PatientId == patientId && s.Active == true)
            .OrderByDescending(s => s.DateFrom)
            .Select(s => new
            {
                s.Id,
                s.DateFrom,
                DateTo = s.DateTo.AddDays(-1),
                PatientFullName = s.Patient.Name + " " + s.Patient.Surname
            })
            .FirstOrDefaultAsync();
        
        if (stay is null)
            return NotFound("Brak aktywnego pobytu dla podanego pacjenta.");
        
        var pdfData = new PatientSchedulePdfData
        {
            StayId = stay.Id,
            PatientFullName = stay.PatientFullName,
            DateFrom = stay.DateFrom,
            DateTo = stay.DateTo,
            StartWorkMinutes = _scheduler.StartWorkHour,
            EndWorkMinutes = _scheduler.EndWorkHour,
            TimeBlockLengthMinutes = _scheduler.TimeBlockLength,
            BufferTimeMinutes = _scheduler.BufferTime,
            Appointments = appointments
        };

        var pdfBytes = new PatientScheduleDocument(pdfData).GeneratePdf();
        var fileName = $"plan-zabiegow-{patientId}-{stay.DateFrom:yyyyMMdd}-{stay.DateTo:yyyyMMdd}.pdf";

        return File(pdfBytes, "application/pdf", fileName);
    
    }

    [HttpDelete("{id:int}")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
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
    [HttpGet("private/{id}")]
    [Authorize(Roles = "Pacjent")]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GetAllPrivateAppointmentById(int id)
    {
        var treatmentIds = await _dbContext.Transactions
            .Where(t => t.PatientId == id)
            .Select(t => t.TreatmentId)
            .Distinct()
            .ToListAsync();

        var appointments = await _dbContext.Appointments
            .Where(a => a.Schedule.Stay.PatientId == id && treatmentIds.Contains(a.TreatmentId))
            .Where(a=> a.Status !="Anulowane" && a.Status !="Usuniety")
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
            .ToListAsync();
        if (appointments == null)
        {
            return NotFound($"Brak rezerwacji");
        }
        return Ok(appointments);

    }
     /*
     [HttpGet("/PrivateTreatments/")]
     [Authorize(Roles = "Patient")]
     public async Task<ActionResult<AppointmentResponseDto>> GetPatientPrivateTreatmentById([FromBody] List<CreatePrescribedTreatmentDto> prescribedTreatmentsDtos)
     {
         var patientId = GetUserIdFromToken();
         if (patientId == null)
         {
             return Unauthorized();
         }
         
         var stay =await _dbContext.Stays.FirstOrDefaultAsync(s =>  s.PatientId == patientId && s.Active == true);

         if (stay == null)
         {
             return NotFound($"Nie ma pobytu dla danego pacjenta");
         }
         
         var fromDate = DateOnly.FromDateTime(DateTime.Now); 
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
         
         var patientSchedule = await _dbContext.Schedules
             .Include(s=> s.Stay)
             .Include(sch => sch.Appointments)
             .Where(sch => sch.Stay.PatientId == patientId && sch.Stay.Active == true)
             .FirstOrDefaultAsync();

         
         var requestedTreatmentsIds = prescribedTreatmentsDtos
             .Select(dto => dto.TreatmentId)
             .Distinct()
             .ToList();
         
         var treatmentsFromDb = await _dbContext.Treatments
             .Where(t =>  requestedTreatmentsIds.Contains(t.Id))
             .ToDictionaryAsync(t => t.Id);
         
         List<Treatment> prescribedTreatments = prescribedTreatmentsDtos
             .Where(dto => treatmentsFromDb.ContainsKey(dto.TreatmentId))
             .SelectMany(dto => Enumerable.Repeat(treatmentsFromDb[dto.TreatmentId], dto.Quantity))
             .ToList();
         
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

     private int? GetUserIdFromToken()
     {
         var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                       User.FindFirstValue(JwtRegisteredClaimNames.Sub);
         return int.TryParse(idClaim, out var userId) ? userId : null;
     }
     */


    [HttpPost("reschedule-flood")]
    [Authorize(Roles = "Pracownik SPA / Obsługa,Admin")]
    public async Task<IActionResult> RescheduleAllAppointmentsFlood([FromBody] FloodDto  floodDto)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        try
        {
            var affectedStayIds = await _dbContext.Appointments
                .Where(a => a.Date >= floodDto.DateFromFlood && a.Date <= floodDto.DateToFlood)
                .Select(a => a.Schedule.StayId)
                .Distinct()
                .ToListAsync();
            await _dbContext.Appointments
                .Where(a => a.Date >= floodDto.DateFromFlood && a.Date <= floodDto.DateToFlood)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(a => a.Status, "Anulowane"));
            await _dbContext.Stays
                .Where(st => affectedStayIds.Contains(st.Id))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(st => st.DateFrom, floodDto.DateFromAfterFlood)
                    .SetProperty(st => st.DateTo, floodDto.DateToAfterFlood));
            Console.WriteLine(affectedStayIds.Count);
            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch(Exception e)
        {
            Console.WriteLine(e.ToString());
            await transaction.RollbackAsync();
            throw;
        }


        var patientAndTreatment = await _dbContext.Appointments
            .Where(a => a.Date >= floodDto.DateFromFlood && a.Date <= floodDto.DateToFlood)
            .GroupBy(a => new { a.Schedule.Stay.PatientId, a.TreatmentId })
            .Select(g => new { g.Key.PatientId, g.Key.TreatmentId, Count = g.Count() }).ToListAsync();
        
        
        
        var appointments = await _dbContext.Appointments
            .Include(a => a.Schedule)
            .ThenInclude(s => s.Stay)
            .Include(a => a.Treatment)
            .Include(a => a.Employee)
            .Include(a => a.Room)
            .Where(a => a.Date >= floodDto.DateFromAfterFlood && a.Date <= floodDto.DateToAfterFlood && a.Status != "Anulowane" && a.Status != "Usuniety")
            .OrderBy(a => a.Date)
            .ThenBy(a => a.TimeFrom)
            .ToListAsync();

        
        var employees = await _dbContext.Employees
            .Include(r => r.RolesCollection)
            .ToListAsync();
        var rooms = await _dbContext.Rooms.ToListAsync();

        var blocksTaken = new List<BlockedTime>();
        
        foreach (var userGroup in patientAndTreatment.GroupBy(x => x.PatientId))
        {
            var userId = userGroup.Key;

            var treatmentIds = userGroup.Select(x => x.TreatmentId).ToList();
            var treatmentsFromDb = await _dbContext.Treatments
                .Include(t => t.RequiredRole)
                .Where(t => treatmentIds.Contains(t.Id))
                .ToListAsync();

            List<Treatment> prescribedTreatments = userGroup
                .SelectMany(x => Enumerable.Repeat(
                    treatmentsFromDb.First(t => t.Id == x.TreatmentId),
                    x.Count))
                .ToList();

        
            var patientSchedule = await _dbContext.Schedules
                .Include(s=> s.Stay)
                .Include(sch => sch.Appointments)
                .Where(sch => sch.Stay.PatientId == userId && sch.Stay.Active == true)
                .FirstOrDefaultAsync();

            if (patientSchedule == null)
            {
                return NotFound("Brak Harmonogramu");
            }
        
            if (!employees.Any() || !rooms.Any() || !prescribedTreatments.Any())
            {
                return BadRequest("Brak wystarczających danych w bazie (pracowników, gabinetów lub zabiegów) do wygenerowania planu.");
            }
            
            var existingAppointmentIds = patientSchedule.Appointments.Select(a => a.Id).ToHashSet();
            
            _scheduler.GenSchedule(appointments,rooms,employees,prescribedTreatments,patientSchedule,blocksTaken,null);

            if (_scheduler.failureReason == "No failure")
            {
                
            
                var newAppointments = patientSchedule.Appointments
                    .Where(a => !existingAppointmentIds.Contains(a.Id))
                    .ToList();
                
                appointments.AddRange(newAppointments);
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
        
        await _dbContext.SaveChangesAsync();

        return Ok();
    }
}