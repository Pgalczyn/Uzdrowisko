using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedStructures.Dtos.Room;
using Uzdrowisko.DesktopUI.Models;

namespace Uzdrowisko.DesktopUI.Services.Abstractions;

public interface IRoleService
{
    Task<IReadOnlyList<RoleItem>> GetAllRolesItemsAsync(CancellationToken ct= default);
    Task<RoleItem?> GetRoleItemAsync(int id, CancellationToken ct = default);
}