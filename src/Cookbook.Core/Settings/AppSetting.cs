namespace Cookbook.Core.Settings;

/// <summary>An app-wide preference (SPEC §3.2 <c>Settings</c>, §6.10).</summary>
public sealed class AppSetting
{
    public const string ShowTags = "ShowTags";

    public required string Key { get; set; }

    public required string Value { get; set; }
}
