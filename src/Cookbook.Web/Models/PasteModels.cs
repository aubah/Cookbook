using Cookbook.Core.Parsing;

namespace Cookbook.Web.Models;

/// <summary>The paste form (SPEC §6.5): the paste as typed, an optional message, and whether to offer manual entry.</summary>
public sealed record PasteViewModel(string? SourceText, string? Message, bool IsConfigured, bool OfferManualEntry);

/// <summary>The picker shown when a paste holds several recipes; each candidate is posted back as JSON.</summary>
public sealed record PickerViewModel(string SourceText, IReadOnlyList<PickerCandidate> Candidates);

public sealed record PickerCandidate(ParsedRecipe Recipe, string Json);
