using Cookbook.Core.Editing;
using Cookbook.Core.Recipes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cookbook.Infrastructure.Persistence;

/// <summary>SPEC §3.2. Children cascade-delete with their recipe.</summary>
internal sealed class RecipeConfiguration :
    IEntityTypeConfiguration<Recipe>,
    IEntityTypeConfiguration<Ingredient>,
    IEntityTypeConfiguration<RecipeStep>,
    IEntityTypeConfiguration<RecipeTag>
{
    public void Configure(EntityTypeBuilder<Recipe> builder)
    {
        builder.ToTable("Recipes");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Title).IsRequired().HasMaxLength(RecipeValidator.MaxTitle);
        builder.Property(r => r.TitleKey).IsRequired();
        builder.HasIndex(r => r.TitleKey);
        builder.Property(r => r.Description).HasMaxLength(RecipeValidator.MaxDescription);
        builder.Property(r => r.Notes).HasMaxLength(RecipeValidator.MaxNotes);
        builder.Property(r => r.SourceText);
        builder.Property(r => r.SearchText).IsRequired();
        builder.Property(r => r.ShareToken);
        builder.HasIndex(r => r.ShareToken).IsUnique();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt).IsRequired();

        builder.HasMany(r => r.Ingredients).WithOne().HasForeignKey(i => i.RecipeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Steps).WithOne().HasForeignKey(s => s.RecipeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Tags).WithOne().HasForeignKey(t => t.RecipeId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Ingredient> builder)
    {
        builder.ToTable("Ingredients");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.GroupName).HasMaxLength(RecipeValidator.MaxGroup);
        builder.Property(i => i.Unit).HasMaxLength(RecipeValidator.MaxUnit);
        builder.Property(i => i.Name).IsRequired().HasMaxLength(RecipeValidator.MaxIngredientName);
        builder.Property(i => i.Note).HasMaxLength(RecipeValidator.MaxIngredientNote);
    }

    public void Configure(EntityTypeBuilder<RecipeStep> builder)
    {
        builder.ToTable("Steps");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Section).HasMaxLength(RecipeValidator.MaxSection);
        builder.Property(s => s.Text).IsRequired().HasMaxLength(RecipeValidator.MaxStepText);
    }

    public void Configure(EntityTypeBuilder<RecipeTag> builder)
    {
        builder.ToTable("RecipeTags");
        builder.HasKey(t => new { t.RecipeId, t.Name });
        builder.Property(t => t.Name).IsRequired();
        builder.HasIndex(t => t.Name);
    }
}
