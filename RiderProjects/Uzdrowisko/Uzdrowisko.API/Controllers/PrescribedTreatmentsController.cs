using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedStructures.Dtos.PrescribedTreatments;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class PrescribedTreatmentsController: ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;

    public PrescribedTreatmentsController(UzdrowiskoDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpPost("{patientId:int}")]
    // [Authorize(Roles = "Lekarz")]
    public async Task<IActionResult> PrescribeTreatments([FromBody] List<CreatePrescribedTreatmentDto> prescribedTreatmentDtoList,int patientId)
    {
        if (prescribedTreatmentDtoList == null || !prescribedTreatmentDtoList.Any())
        {
            return BadRequest("Lista przepisanych zabiegów nie może być pusta.");
        }

        
        var patient =await _dbContext.Patients.AnyAsync(s => s.Id ==  patientId);
        if (!patient)
        {
            return NotFound($"Pacjent o id {patientId} nie istnieje");
        }
        
        var stay = await _dbContext.Stays.FirstOrDefaultAsync(s => s.PatientId == patientId && s.Active == true);
        
        if (stay == null)
        {
            return NotFound($"Pacjent o id {patientId} nie posiada aktywnego pobytu.");
        }

        
        List<PrescribedTreatment> prescribedTreatments = prescribedTreatmentDtoList
            .Select( t => new PrescribedTreatment
            {
                StayId = stay.Id,
                TreatmentId = t.TreatmentId,
                Quantity = t.Quantity,
                
            }).ToList();
        
        _dbContext.AddRange(prescribedTreatments);
        await _dbContext.SaveChangesAsync();
        return Ok();
        
    }

}