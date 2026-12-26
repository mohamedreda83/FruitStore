using System.ComponentModel.DataAnnotations;

namespace FruitStore.Api.Dtos;

/// <summary>PUT /api/admin/users/{id}/roles — the full list of roles the user should have afterwards.</summary>
public class SetRolesRequest
{
    [Required(ErrorMessage = "قائمة الأدوار مطلوبة")]
    public List<string> Roles { get; set; } = new();
}
