using System.Buffers.Text;
using System.Security.Cryptography;
using Cookbook.Core.Editing;
using Cookbook.Core.Recipes;
using Cookbook.Core.Text;
using Cookbook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Infrastructure.Recipes;

/// <summary>Reads and writes recipes with their children (SPEC §3).</summary>
public sealed class RecipeStore(CookbookDbContext db, TimeProvider time)
{
    /// <summary>Stores a new recipe; <c>CreatedAt</c> = <c>UpdatedAt</c> = now. Returns its id.</summary>
    public async Task<int> CreateAsync(RecipeContent content, string? sourceText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var now = time.GetUtcNow();
        var recipe = new Recipe { Title = content.Title, SourceText = sourceText, CreatedAt = now, UpdatedAt = now };
        content.ApplyTo(recipe);
        db.Recipes.Add(recipe);
        await db.SaveChangesAsync(cancellationToken);
        return recipe.Id;
    }

    /// <summary>Replaces every editable field and all children; sets <c>UpdatedAt</c>. False if the recipe is unknown.</summary>
    public async Task<bool> UpdateAsync(int id, RecipeContent content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (recipe is null)
        {
            return false;
        }

        // Children are replaced as a whole (SPEC §3.1). Deleting them in SQL first avoids key clashes between
        // removed and re-added tags with the same (RecipeId, Name).
        await db.Set<Ingredient>().Where(i => i.RecipeId == id).ExecuteDeleteAsync(cancellationToken);
        await db.Set<RecipeStep>().Where(s => s.RecipeId == id).ExecuteDeleteAsync(cancellationToken);
        await db.Set<RecipeTag>().Where(t => t.RecipeId == id).ExecuteDeleteAsync(cancellationToken);
        content.ApplyTo(recipe);
        recipe.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>Hard delete; children cascade. False if the recipe is unknown.</summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        await db.Recipes.Where(r => r.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    /// <summary>Another recipe whose <c>TitleKey</c> equals <paramref name="titleKey"/> (SPEC §6.4 duplicate warning).</summary>
    public Task<DuplicateTitle?> FindDuplicateAsync(string titleKey, int? excludeId, CancellationToken cancellationToken) =>
        db.Recipes
            .Where(r => r.TitleKey == titleKey && r.Id != excludeId)
            .OrderBy(r => r.Id)
            .Select(r => new DuplicateTitle(r.Id, r.Title))
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>A recipe with ingredients and steps in order, and its tags; null if unknown.</summary>
    public Task<Recipe?> FindAsync(int id, CancellationToken cancellationToken) =>
        WithChildren().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    /// <summary>
    /// The recipe whose share token is exactly <paramref name="token"/> (ordinal: SQLite compares TEXT as BINARY),
    /// loaded as by <see cref="FindAsync"/>; null if none (SPEC §6.11).
    /// </summary>
    public Task<Recipe?> FindByShareTokenAsync(string token, CancellationToken cancellationToken) =>
        WithChildren().FirstOrDefaultAsync(r => r.ShareToken == token, cancellationToken);

    /// <summary>
    /// The recipe's share token, created on the first call from 16 CSPRNG bytes (base64url, 22 chars) and never
    /// changed afterwards (SPEC §6.11). Null if the recipe is unknown.
    /// </summary>
    public async Task<string?> GetOrCreateShareTokenAsync(int id, CancellationToken cancellationToken)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(ShareTokenBytes));
        // Conditional update: an existing token is never replaced, even by a concurrent request.
        await db.Recipes
            .Where(r => r.Id == id && r.ShareToken == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ShareToken, token), cancellationToken);
        return await db.Recipes.Where(r => r.Id == id).Select(r => r.ShareToken).FirstOrDefaultAsync(cancellationToken);
    }

    private const int ShareTokenBytes = 16;

    private IQueryable<Recipe> WithChildren() =>
        db.Recipes
            .Include(r => r.Ingredients.OrderBy(i => i.Position))
            .Include(r => r.Steps.OrderBy(s => s.Position))
            .Include(r => r.Tags.OrderBy(t => t.Name))
            .AsSplitQuery()
            .AsNoTracking();

    /// <summary>
    /// Recipes with tags, newest first (SPEC §6.3). <paramref name="query"/> matches <c>SearchText</c> after the §4.4
    /// fold (so case is ignored for Cyrillic too) with LIKE wildcards escaped; <paramref name="tag"/> is an exact
    /// normalized tag. Both combine with AND; blank means no filter.
    /// </summary>
    public Task<List<Recipe>> ListAsync(string? query, string? tag, CancellationToken cancellationToken)
    {
        var recipes = db.Recipes.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var pattern = $"%{EscapeLike(TitleKey.From(query))}%";
            recipes = recipes.Where(r => EF.Functions.Like(r.SearchText, pattern, LikeEscape));
        }

        if (TagNormalizer.Normalize([tag]) is [var tagName])
        {
            recipes = recipes.Where(r => r.Tags.Any(t => t.Name == tagName));
        }

        return recipes
            .Include(r => r.Tags.OrderBy(t => t.Name))
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    /// <summary>Every tag with its recipe count, sorted by name (ordinal).</summary>
    public async Task<IReadOnlyList<TagCount>> TagCountsAsync(CancellationToken cancellationToken)
    {
        var counts = await db.Set<RecipeTag>()
            .GroupBy(t => t.Name)
            .Select(g => new TagCount(g.Key, g.Count()))
            .ToListAsync(cancellationToken);
        return counts.OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
    }

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => db.Recipes.AnyAsync(cancellationToken);

    private const string LikeEscape = "\\";

    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}

/// <summary>The existing recipe a duplicate warning links to.</summary>
public sealed record DuplicateTitle(int Id, string Title);

public sealed record TagCount(string Name, int Count);
