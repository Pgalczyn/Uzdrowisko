using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedStructures.Dtos;
using SharedStructures.Dtos.Patient;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;
using Uzdrowisko.Infrastructure.DataBase.Entities.Abstractions;

namespace Uzdrowisko.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PatientsController : ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    private readonly IPasswordService _passwordService;
    
    public PatientsController(UzdrowiskoDbContext dbContext, IPasswordService passwordService)
        {
        _dbContext = dbContext;
        _passwordService = passwordService;
        }

    [HttpPost("register")]
    //[Authorize(Roles = "Pracownik SPA / Obsługa,Admin")]
    public async Task<ActionResult<PatientResponseDto>> Register([FromBody] CreatePatientDto dtoPatient)
    {
        var peselExists = await _dbContext.Patients.AnyAsync(p => p.Pesel == dtoPatient.Pesel);
        if (peselExists)
        {
            return Conflict($"Kuracjusz o numerze PESEL {dtoPatient.Pesel} jest już zarejestrowany w systemie.");
        }
        
        if (!string.IsNullOrWhiteSpace(dtoPatient.Email))
        {
            var emailTakenByPatient = await _dbContext.Patients.AnyAsync(p => p.Email == dtoPatient.Email);
            var emailTakenByEmployee = await _dbContext.Employees.AnyAsync(e => e.Email == dtoPatient.Email);

            if (emailTakenByPatient || emailTakenByEmployee)
            {
                return Conflict($"Adres e-mail '{dtoPatient.Email}' jest już zajęty w systemie.");
            }
        }

        var newPatient = new Patient
        {
            Pesel = dtoPatient.Pesel,
            Name = dtoPatient.Name,
            Surname = dtoPatient.Surname,
            DateOfBirth = dtoPatient.DateOfBirth,
            PasswordHash = string.Empty,
            PhoneNumber = dtoPatient.PhoneNumber,
            Email = dtoPatient.Email,
            Address = dtoPatient.Address,
            City = dtoPatient.City,
            PostalCode = dtoPatient.PostalCode,
            CreatedAt = DateTime.UtcNow
        };
        
        newPatient.PasswordHash =  _passwordService.HashPassword(newPatient,dtoPatient.PasswordRaw);
            
        _dbContext.Patients.Add(newPatient);
        await _dbContext.SaveChangesAsync();
            
        var responseDto = new PatientResponseDto
            {
                Id = newPatient.Id,
                Pesel = newPatient.Pesel,
                Name = newPatient.Name,
                Surname = newPatient.Surname,
                PhoneNumber = newPatient.PhoneNumber,
                CreatedAt = newPatient.CreatedAt
            };
        return CreatedAtAction(nameof(GetPatientById), new { id = newPatient.Id }, responseDto);
    }
    [HttpGet]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz,Admin,Fizjoterapeuta")]
    public async Task<ActionResult<List<PatientResponseDto>>> GetAllPatients()
    {
        var patient = await _dbContext.Patients
            .AsNoTracking()
            .Select(p => new PatientResponseDto
            {
                Id = p.Id,
                Pesel = p.Pesel,
                Name = p.Name,
                Surname = p.Surname,
                PhoneNumber = p.PhoneNumber,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();
        
        return Ok(patient);
    }
    
    
    [HttpGet("{id}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<PatientResponseDto>> GetPatientById(int id)
    {
        var patient = await _dbContext.Patients
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PatientResponseDto
            {
                Id = p.Id,
                Pesel = p.Pesel,
                Name = p.Name,
                Surname = p.Surname,
                PhoneNumber = p.PhoneNumber,
                CreatedAt = p.CreatedAt
            })
            .FirstOrDefaultAsync();
        
        if (patient == null)
        {
            return NotFound($"Nie znaleziono kuracjusza o ID {id}.");
        }
        return Ok(patient);
    }
    
    
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<IActionResult> DeletePatientById(int id)
    {
        var patient = await _dbContext.Patients.FindAsync(id);
        if (patient == null)
        {
            return NotFound($"Pacjent o podanym id {id} nie istnieje");
        }

        patient.Active = false;

        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpPatch("{id}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<IActionResult> PatchPatient(int id, [FromBody] UpdatePatientDto patchDto)
    {
        var patient = await _dbContext.Patients.FirstOrDefaultAsync(p => p.Id == id);
        if (patient == null)
        {
            return NotFound($"Pacjent o id {id} nie istnieje.");
        }

        if (!string.IsNullOrWhiteSpace(patchDto.Email))
        {
            var emailTaken =
                await _dbContext.Patients.AnyAsync(p => p.Email == patchDto.Email && p.Id != id) ||
                await _dbContext.Employees.AnyAsync(e => e.Email == patchDto.Email);

            if (emailTaken)
            {
                return Conflict($"Adres e-mail '{patchDto.Email}' jest już zajęty w systemie.");
            }
        }

        patient.Name = patchDto.Name ?? patient.Name;
        patient.Surname = patchDto.Surname ?? patient.Surname;
        patient.PhoneNumber = patchDto.PhoneNumber ?? patient.PhoneNumber;
        patient.Email = patchDto.Email ?? patient.Email;
        patient.Address = patchDto.Address ?? patient.Address;
        patient.City = patchDto.City ?? patient.City;
        patient.PostalCode = patchDto.PostalCode ?? patient.PostalCode;
        patient.DateOfBirth = patchDto.DateOfBirth ?? patient.DateOfBirth;
        patient.Active = patchDto.Active ?? patient.Active;
        patient.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        return Ok(new PatientResponseDto
        {
            Id = patient.Id,
            Pesel = patient.Pesel,
            Name = patient.Name,
            Surname = patient.Surname,
            PhoneNumber = patient.PhoneNumber,
            CreatedAt = patient.CreatedAt
        });
    }
    [Authorize]
    [HttpPatch("{id}/password")]
    
    public async Task<IActionResult> ChangePassword(int id, [FromBody] ChangePasswordDto dto)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) != id.ToString() && !User.IsInRole("Admin"))
            return Forbid();

        
        var patient = await _dbContext.Patients.FindAsync(id);
        
        if (patient == null) return NotFound();
        var isValid = _passwordService.VerifyHashedPassword(patient, dto.OldPassword);
        if (isValid)
        {
            patient.PasswordHash = new PasswordHasher<Patient>().HashPassword(patient, dto.NewPassword);
            await _dbContext.SaveChangesAsync();
            return NoContent();
        }
        else
        {
            return Forbid();
        }
    }
    
}