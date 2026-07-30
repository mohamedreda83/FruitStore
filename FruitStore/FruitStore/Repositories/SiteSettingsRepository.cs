using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Repositories;

public class SiteSettingsRepository : ISiteSettingsRepository
{
    private readonly AppDbContext _context;

    public SiteSettingsRepository(AppDbContext context) { _context = context; }

    public async Task<SiteSettings> GetAsync()
    {
        var settings = await _context.SiteSettings.FirstOrDefaultAsync();
        if (settings == null)
        {
            settings = new SiteSettings();
            _context.SiteSettings.Add(settings);
            await _context.SaveChangesAsync();
        }
        return settings;
    }

    public async Task<SiteSettings> UpdateAsync(SiteSettings settings)
    {
        settings.UpdatedAt = DateTime.UtcNow;
        _context.SiteSettings.Update(settings);
        await _context.SaveChangesAsync();
        return settings;
    }
}
