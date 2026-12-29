using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using SharedStructures.Dtos.Transaction;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class TransactionController : ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;
    private readonly HttpClient _httpClient;
    
    public TransactionController(UzdrowiskoDbContext dbContext)
        {
        _dbContext = dbContext;
        }

    [HttpGet("{id:int}")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<ActionResult<List<TransactionResponseDto>>> GetTransactionsByPatientId(int id)
    {
        var transactions = await _dbContext.Transactions
            .AsNoTracking()
            .Where(t => t.PatientId == id && t.IsPaid == false && t.IsActive == true)
            .Select(t => new TransactionResponseDto
            {
                Id = t.Id,
                TreatmentId = t.TreatmentId,
                TreatmentName = t.Treatment.Name,
                PatientId = t.PatientId,
                Price = t.Price,
                Date = t.Date,
                StartOfTreatment = t.StartOfTreatment,
                EndOfTreatment = t.EndOfTreatment,
                IsPaid = t.IsPaid,
                IsActive = t.IsActive,
            })
            .ToListAsync();
        
        return Ok(transactions);
    }
    [HttpPatch("{id:int}/paid")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa, Admin")]
    public async Task<ActionResult<TransactionResponseDto>> MarkTransactionAsPaidOff(int id)
    {
        var transaction = await _dbContext.Transactions
            .Include(t => t.Treatment)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (transaction is null)
        {
            return NotFound($"Transakcja o Id {id} nie istnieje");
        }

        if (!transaction.IsPaid)
        {
            transaction.IsPaid = true;
            await _dbContext.SaveChangesAsync();
        }

        return Ok(new TransactionResponseDto
        {
            Id = transaction.Id,
            TreatmentId = transaction.TreatmentId,
            TreatmentName = transaction.Treatment.Name,
            PatientId = transaction.PatientId,
            Price = transaction.Price,
            Date = transaction.Date,
            StartOfTreatment = transaction.StartOfTreatment,
            EndOfTreatment = transaction.EndOfTreatment,
            IsPaid = true,
            IsActive = false
        });
    }
    

    [HttpPost]
    // [Authorize(Roles = "Pacjent")]
    
    public async Task<ActionResult<TransactionResponseDto>> CreateTransaction(
        [FromBody] CreateTransactionDto createTransactionDto)
    {   
        
        var patientId = GetUserIdFromToken();
        
        
        if (patientId is null)
        {
            return Unauthorized("Brak identyfikatora pacjenta.");
        }
        var patient  = await _dbContext.Patients.FindAsync(patientId);
        if (patient is null)
        {
            return NotFound($"Pacjent o Id {patientId} nie istnieje");
        }

        var newTransaction = new Transactions
        {
            PatientId = patientId.Value,
            TreatmentId = createTransactionDto.TreatmentId,
            Price = createTransactionDto.Price,
            Date = createTransactionDto.Date,
            StartOfTreatment = createTransactionDto.StartOfTreatment,
            EndOfTreatment = createTransactionDto.EndOfTreatment,
            IsPaid = createTransactionDto.IsPaid,
        };
        _dbContext.Transactions.Add(newTransaction);
        await _dbContext.SaveChangesAsync();

        var responseDto = new TransactionResponseDto
        {
            Id = newTransaction.Id,
            PatientId = newTransaction.PatientId,
            TreatmentId = newTransaction.TreatmentId,
            TreatmentName = newTransaction.Treatment.Name,
            Price = newTransaction.Price,
            Date = newTransaction.Date,
            StartOfTreatment = newTransaction.StartOfTreatment,
            EndOfTreatment = newTransaction.EndOfTreatment,
            IsPaid = newTransaction.IsPaid,
            IsActive = newTransaction.IsActive,
        };
        
        return Ok(responseDto);
    }
    
    private int? GetUserIdFromToken()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                      User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(idClaim, out var userId) ? userId : null;
    }
    
}