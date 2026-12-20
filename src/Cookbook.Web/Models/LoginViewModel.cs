namespace Cookbook.Web.Models;

public sealed record LoginViewModel(string? ReturnUrl, string? Username, string? Error);
