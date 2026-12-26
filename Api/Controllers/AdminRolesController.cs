using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/roles")]
public class AdminRolesController : AdminApiControllerBase
{
    private readonly RoleManager<IdentityRole> _roleManager;

    public AdminRolesController(RoleManager<IdentityRole> roleManager) => _roleManager = roleManager;

    /// <summary>All available role names, e.g. ["Admin","Customer"].</summary>
    [HttpGet]
    public async Task<ActionResult<List<string>>> List() =>
        await _roleManager.Roles.AsNoTracking().OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
}
