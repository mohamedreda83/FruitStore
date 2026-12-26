using FruitStore.Api.Dtos;
using FruitStore.Data;
using FruitStore.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/users")]
public class AdminUsersController : AdminApiControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AdminUsersController(
        AppDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> List(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var query = _context.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(u => (u.Email != null && u.Email.Contains(s)) ||
                                     u.FirstName.Contains(s) || u.LastName.Contains(s) ||
                                     (u.UserName != null && u.UserName.Contains(s)) ||
                                     (u.PhoneNumber != null && u.PhoneNumber.Contains(s)));
        }

        var total = await query.CountAsync();
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        // one query for all roles instead of one per user
        var ids = users.Select(u => u.Id).ToList();
        var roleRows = await (from ur in _context.UserRoles
                              join r in _context.Roles on ur.RoleId equals r.Id
                              where ids.Contains(ur.UserId)
                              select new { ur.UserId, RoleName = r.Name }).ToListAsync();
        var rolesByUser = roleRows
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName ?? string.Empty).ToList());

        var items = users
            .Select(u => u.ToDto(rolesByUser.GetValueOrDefault(u.Id) ?? new List<string>()))
            .ToList();

        return new PagedResult<UserDto>(items, page, pageSize, total);
    }

    /// <summary>Edit a customer's or admin's name, email and phone (same rules as the website).</summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<UserDto>> Update(string id, [FromBody] UserUpdateRequest request)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        var email = request.Email.Trim();
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            var result = await _userManager.SetEmailAsync(user, email);
            if (!result.Succeeded) return Failed(result);
            // Staff may sign in with a user name; customers' user name follows their email.
            if (user.UserName?.Contains('@') == true)
                await _userManager.SetUserNameAsync(user, email);
        }

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName?.Trim() ?? string.Empty;
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.UpdatedAt = DateTime.UtcNow;

        var saved = await _userManager.UpdateAsync(user);
        if (!saved.Succeeded) return Failed(saved);
        return user.ToDto(await _userManager.GetRolesAsync(user));
    }

    private ObjectResult Failed(IdentityResult result) =>
        Problem(statusCode: StatusCodes.Status400BadRequest,
            title: string.Join(" | ", result.Errors.Select(e => e.Description).Distinct()));

    /// <summary>Lock / unlock a customer account (same logic as the website).</summary>
    [HttpPost("{id}/toggle-lock")]
    public async Task<ActionResult<UserDto>> ToggleLock(string id)
    {
        if (id == CurrentUserId)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "لا يمكنك حظر حسابك الشخصي.");

        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        if (await _userManager.IsLockedOutAsync(user))
            await _userManager.SetLockoutEndDateAsync(user, null);
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _userManager.UpdateSecurityStampAsync(user); // ends open sessions
        }

        var roles = await _userManager.GetRolesAsync(user);
        return user.ToDto(roles);
    }

    /// <summary>
    /// Replace a user's roles with the given list (e.g. promote a customer to Admin).
    /// Rules: not on your own account (403), unknown role name (400),
    /// can't remove the last Admin (409). The user's old tokens stop working (security stamp is refreshed).
    /// </summary>
    [HttpPut("{id}/roles")]
    public async Task<ActionResult<UserDto>> SetRoles(string id, [FromBody] SetRolesRequest request)
    {
        if (id == CurrentUserId)
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "لا يمكنك تعديل أدوار حسابك الشخصي.");

        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        // Map requested names onto the real role names (case-insensitive) and reject unknown ones.
        var allRoles = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
        var requested = new List<string>();
        var unknown = new List<string>();
        foreach (var raw in request.Roles
                     .Where(r => !string.IsNullOrWhiteSpace(r))
                     .Select(r => r.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var match = allRoles.FirstOrDefault(r => string.Equals(r, raw, StringComparison.OrdinalIgnoreCase));
            if (match == null) unknown.Add(raw); else requested.Add(match);
        }

        if (unknown.Count > 0)
        {
            ModelState.AddModelError(nameof(request.Roles), $"أدوار غير موجودة: {string.Join("، ", unknown)}");
            return ValidationProblem(ModelState);
        }

        var current = await _userManager.GetRolesAsync(user);
        var toAdd = requested.Except(current, StringComparer.OrdinalIgnoreCase).ToList();
        var toRemove = current.Except(requested, StringComparer.OrdinalIgnoreCase).ToList();

        if (toRemove.Contains("Admin", StringComparer.OrdinalIgnoreCase))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1)
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "لا يمكن إزالة آخر مدير في النظام.");
        }

        if (toRemove.Count > 0)
        {
            var res = await _userManager.RemoveFromRolesAsync(user, toRemove);
            if (!res.Succeeded)
                return Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: string.Join(" | ", res.Errors.Select(e => e.Description)));
        }
        if (toAdd.Count > 0)
        {
            var res = await _userManager.AddToRolesAsync(user, toAdd);
            if (!res.Succeeded)
                return Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: string.Join(" | ", res.Errors.Select(e => e.Description)));
        }

        // Role changed → invalidate that user's existing tokens / sessions.
        if (toAdd.Count + toRemove.Count > 0)
            await _userManager.UpdateSecurityStampAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        return user.ToDto(roles);
    }
}
