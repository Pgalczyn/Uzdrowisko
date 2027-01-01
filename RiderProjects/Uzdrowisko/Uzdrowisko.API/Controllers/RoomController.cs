using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedStructures.Dtos.Room;
using Uzdrowisko.Infrastructure.DataBase.Context;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class RoomController : ControllerBase
{
    private readonly UzdrowiskoDbContext _dbContext;

    public RoomController(UzdrowiskoDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpPost]
    [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<ActionResult<RoomResponseDto>> Create([FromBody] CreateRoomDto dtoRoom)
    {
        var roomExists = await _dbContext.Rooms.AnyAsync(r => r.Number == dtoRoom.Number);
        if (roomExists)
        {
            return Conflict($"Pokój o numerze {dtoRoom.Number} już istnieje");
        }

        var newRoom = new Room()
        {
            Number = dtoRoom.Number,
            Name = dtoRoom.Name,
            Location = dtoRoom.Location,
            Capacity = dtoRoom.Capacity,
            TreatmentId = dtoRoom.TreatmentId,
            Active = true
        };
        
        _dbContext.Rooms.Add(newRoom);
        await _dbContext.SaveChangesAsync();

        var response = new RoomResponseDto
        {
            Id = newRoom.Id,
            Name = newRoom.Name,
            Location = newRoom.Location,
            Capacity = newRoom.Capacity,
            TreatmentId = newRoom.TreatmentId,
            Active = newRoom.Active
        };
        return CreatedAtAction(nameof(GetRoomById), new { id = newRoom.Id }, response);


    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<RoomResponseDto>> GetRoomById(int id)
    {
        var room = await _dbContext.Rooms
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RoomResponseDto
            {
                Id = id,
                Number = r.Number,
                Name = r.Name,
                Location = r.Location,
                Capacity = r.Capacity,
                TreatmentId = r.TreatmentId,
                Active = r.Active
            })
            .FirstOrDefaultAsync();
        
        if  (room == null)
        {
            return NotFound($"Nie znaleziono pokoju o id {room.Id}");
        }
        
        return Ok(room);
    }

    [HttpGet]
    [Authorize(Roles = "Pracownik SPA / Obsługa,Lekarz")]
    public async Task<ActionResult<List<RoomResponseDto>>> GetAllRooms()
    {
        var room = await _dbContext.Rooms
            .AsNoTracking()
            .Select(r => new RoomResponseDto
            {
                Id = r.Id,
                Number = r.Number,
                Name = r.Name,
                Location = r.Location,
                Capacity = r.Capacity,
                TreatmentId = r.TreatmentId,
                Active = r.Active
            })
            .ToListAsync();
        
        return Ok(room);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<IActionResult> DeleteRoomById(int id)
    {
        var room = await _dbContext.Rooms.FindAsync(id);
        if (room == null)
        {
            return NotFound($"Pokój o podanym id {id} nie istnieje");
        }

        room.Active = false;

        await _dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpPatch("{id}")]
    [Authorize(Roles = "Pracownik SPA / Obsługa")]
    public async Task<IActionResult> PatchRoom(int id, [FromBody] UpdateRoomDto dtoRoom)
    {
        var room = await _dbContext.Rooms.FirstOrDefaultAsync(r => r.Number == dtoRoom.Number);
        if (room == null)
        {
            return Conflict($"Pokój o numerze {dtoRoom.Number} już istnieje");
        }

        if (dtoRoom.Number != null)
        {
            room.Number = dtoRoom.Number;
        }

        if (dtoRoom.Name != null)
        {
            room.Name = dtoRoom.Name;
        }

        if (dtoRoom.Location != null)
        {
            room.Location =  dtoRoom.Location;
        }

        if (dtoRoom.Capacity != null)
        {
            room.Capacity = dtoRoom.Capacity;
        }

        if (dtoRoom.Active != null)
        {
            room.Active =  dtoRoom.Active.Value;
        }

        if (dtoRoom.TreatmentId != null)
        {
            room.TreatmentId = dtoRoom.TreatmentId.Value;
        }
        
        await  _dbContext.SaveChangesAsync();
        return NoContent();
    }
    

}