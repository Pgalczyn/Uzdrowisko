namespace Uzdrowisko.DesktopUI.Models;

using SharedStructures.Dtos.Role;

public class RoleItem
{
    public int Id { get; set; }
    public string RoleName { get; set; } = string.Empty;

    public static RoleItem FromDto(RoleDto dto)
    {
        return new RoleItem
        {
            Id = dto.Id,
            RoleName = dto.RoleName
        };
    }
}
