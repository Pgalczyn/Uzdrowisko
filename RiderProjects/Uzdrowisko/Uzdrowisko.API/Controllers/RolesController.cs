using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedStructures.Dtos.Role;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class RolesController : ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;

    public RolesController(UzdrowiskoDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    

    [HttpGet("{id}")]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<RoleDto>> GetRoleById(int id)
    {
        var Role = await _dbContext.Roles
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RoleDto
            {
                Id = r.Id,
                RoleName = r.RoleName,
            })
            .FirstOrDefaultAsync();
        
        if  (Role == null)
        {
            return NotFound($"Nie znaleziono roli o id {Role.Id}");
        }
        
        return Ok(Role);
    }

    [HttpGet]
    // [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<List<RoleDto>>> GetAllRoles()
    {
        var Roles = await _dbContext.Roles
            .AsNoTracking()
            .Select(r => new RoleDto
            {
                Id = r.Id,
                RoleName = r.RoleName,
            })
            .ToListAsync();
        
        return Ok(Roles);
    }

    
    

}