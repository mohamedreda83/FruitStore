using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface ISiteSettingsRepository
{
    Task<SiteSettings> GetAsync();
    Task<SiteSettings> UpdateAsync(SiteSettings settings);
}
