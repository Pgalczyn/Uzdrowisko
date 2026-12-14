using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedStructures.Dtos.Treatment;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class TreatmentController: ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;

    public TreatmentController(UzdrowiskoDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpPost]
    // [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<ActionResult<TreatmentResponseDto>> CreateTreatment(
        [FromBody] CreateTreatmentDto createTreatmentDto)
    {
        var treatmentExists =await _dbContext.Treatments.AnyAsync(t => t.Name == createTreatmentDto.Name);
        if (treatmentExists)
        {
            return Conflict($"Zabieg z nazwie {createTreatmentDto.Name} już istnieje");
        }


        var newTreatment = new Treatment
        {
            Name = createTreatmentDto.Name,
            Description = createTreatmentDto.Description,
            DurationMinutes = createTreatmentDto.DurationMinutes,
            Type = createTreatmentDto.Type,
            Price = createTreatmentDto.Price,
            RequiredRoleId = createTreatmentDto.RequiredRoleId,
            Flag = createTreatmentDto.Flag
        };
        
        _dbContext.Treatments.Add(newTreatment);
        await _dbContext.SaveChangesAsync();

        var response = new TreatmentResponseDto
        {
            Id = newTreatment.Id,
            Name = newTreatment.Name,
            Description = newTreatment.Description,
            Type = newTreatment.Type,
            Price = newTreatment.Price,
            RequiredRoleId = newTreatment.RequiredRoleId,
            Flag = newTreatment.Flag
        };
        return CreatedAtAction(nameof(GetTreatmentById), new { id = newTreatment.Id }, response);

    }


    [HttpGet("{id}")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<TreatmentResponseDto>> GetTreatmentById(int id)
    {
        var treatment = await _dbContext.Treatments
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new TreatmentResponseDto
            {
                Id = t.Id,
                Name = t.Name,
                Description = t.Description,
                Type = t.Type,
                DurationMinutes = t.DurationMinutes,
                Price = t.Price,
                RequiredRoleId = t.RequiredRoleId,
                Flag = t.Flag
            })
            .FirstOrDefaultAsync();
        if (treatment == null)
        {
            return NotFound($"Zabieg o takim id: {id} nie istnieje");
        }
        return Ok(treatment);

    }

    [HttpDelete("{id:int}")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<IActionResult> DeleteTreatmentById(int id)
    {
        var treatment = await _dbContext.Treatments.FindAsync(id);
        if (treatment == null)
        {
            return NotFound($"Zabieg o podanym id {id} nie istnieje");
        }
        
        treatment.Active = false;
        
        await _dbContext.SaveChangesAsync();
        
        return NoContent();
    }
    [HttpGet]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<List<TreatmentResponseDto>>> GetAllTreatments()
    {
        var treatments = await _dbContext.Treatments
            .AsNoTracking()
            .Select(t => new TreatmentResponseDto
            {
                Id = t.Id,
                Name = t.Name,
                Description = t.Description,
                DurationMinutes = t.DurationMinutes,
                Type = t.Type,
                Active = t.Active,
                Price = t.Price,
                RequiredRoleId = t.RequiredRoleId,
                Flag = t.Flag
            })
            .ToListAsync();

        return Ok(treatments);
    }


    [HttpPatch("{id}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa")]

    public async Task<IActionResult> PatchTreatment(int id, [FromBody] UpdateTreatmentDto treatmentDto)
    {
        var treatment = await _dbContext.Treatments.FirstOrDefaultAsync(t => t.Id == id);
        if (treatment == null)
        {
            return NotFound($"Zabieg o podanym id {id} nie istnieje");
        }

        if (treatmentDto.Type != null)
        {
            treatment.Type = treatmentDto.Type;
        }

        if (treatmentDto.Description != null)
        {
            treatment.Description = treatmentDto.Description;
        }

        if (treatmentDto.DurationMinutes != null)
        {
            treatment.DurationMinutes = treatmentDto.DurationMinutes.Value;
        }

        if (treatmentDto.Name != null)
        {
            treatment.Name = treatmentDto.Name;
        }

        if (treatmentDto.Price != null)
        {
            treatment.Price = treatmentDto.Price.Value;
        }

        if (treatmentDto.RequiredRoleId != null)
        {
            treatment.RequiredRoleId = treatmentDto.RequiredRoleId.Value;
        }

        if (treatmentDto.Flag != null)
        {
            treatment.Flag = treatmentDto.Flag;
        }
        await  _dbContext.SaveChangesAsync();
        return NoContent();
    }
}