using Cookbook.Core.Settings;
using Cookbook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Infrastructure.Settings;

/// <summary>App-wide preferences (SPEC §6.10). A missing row means the default.</summary>
public sealed class SettingsStore(CookbookDbContext db)
{
    /// <summary>"Show tags": off unless the row says <c>true</c>.</summary>
    public async Task<bool> GetShowTagsAsync(CancellationToken cancellationToken)
    {
        var value = await db.Set<AppSetting>()
            .Where(s => s.Key == AppSetting.ShowTags)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
        return string.Equals(value, "true", StringComparison.Ordinal);
    }

    public async Task SetShowTagsAsync(bool showTags, CancellationToken cancellationToken)
    {
        var value = showTags ? "true" : "false";
        var setting = await db.Set<AppSetting>().FindAsync([AppSetting.ShowTags], cancellationToken);
        if (setting is null)
        {
            db.Add(new AppSetting { Key = AppSetting.ShowTags, Value = value });
        }
        else
        {
            setting.Value = value;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
