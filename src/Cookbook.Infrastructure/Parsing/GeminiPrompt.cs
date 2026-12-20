using System.Text.Json.Nodes;

namespace Cookbook.Infrastructure.Parsing;

/// <summary>The system instruction (SPEC §5.4) and the structured-output schema (SPEC §5.5).</summary>
internal static class GeminiPrompt
{
    public const string SystemInstruction = """
        You extract cooking recipes from text that the user pasted from a conversation with an AI assistant.

        1. The input may contain greetings, commentary, follow-up offers and other chat text that is not part of a recipe. Ignore all of it.
        2. Extract EVERY recipe in the text. If there is no recipe, return {"recipes": []}.
        3. Keep the source language. Never translate. Copy names and steps faithfully. Never invent ingredients, steps, quantities or times.
        4. Quantities are numbers: convert fractions (1/2 → 0.5) and put ranges into quantity (low) and quantityMax (high). If there is no quantity (e.g. "salt to taste"), quantity is null and the phrase goes into note.
        5. Use these canonical unit codes when one fits: g kg ml l tsp tbsp cup pcs pinch clove oz lb. Otherwise copy the unit as written.
        6. Ingredient sub-headings (e.g. "For the marinade") go into group; step sub-headings go into section.
        7. Times are whole minutes, and only when the text states them; otherwise null.
        8. Suggest 2 to 6 short lowercase tags (course, cuisine, main ingredient, method), in the recipe's language.
        """;

    private const string SchemaJson = """
        { "type": "OBJECT", "required": ["recipes"], "properties": {
          "recipes": { "type": "ARRAY", "items": { "type": "OBJECT", "required": ["title", "ingredients", "steps"], "properties": {
            "title": {"type": "STRING"}, "description": {"type": "STRING", "nullable": true},
            "servings": {"type": "INTEGER", "nullable": true},
            "prepMinutes": {"type": "INTEGER", "nullable": true}, "cookMinutes": {"type": "INTEGER", "nullable": true},
            "totalMinutes": {"type": "INTEGER", "nullable": true},
            "ingredients": {"type": "ARRAY", "items": {"type": "OBJECT", "required": ["name"], "properties": {
              "group": {"type": "STRING", "nullable": true}, "quantity": {"type": "NUMBER", "nullable": true},
              "quantityMax": {"type": "NUMBER", "nullable": true}, "unit": {"type": "STRING", "nullable": true},
              "name": {"type": "STRING"}, "note": {"type": "STRING", "nullable": true}}}},
            "steps": {"type": "ARRAY", "items": {"type": "OBJECT", "required": ["text"], "properties": {
              "section": {"type": "STRING", "nullable": true}, "text": {"type": "STRING"}}}},
            "tags": {"type": "ARRAY", "items": {"type": "STRING"}},
            "notes": {"type": "STRING", "nullable": true}}}}}}
        """;

    /// <summary>The full <c>generateContent</c> request body for one paste.</summary>
    public static string RequestBody(string sourceText) =>
        new JsonObject
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray(new JsonObject { ["text"] = SystemInstruction }),
            },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = sourceText }),
            }),
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = 0,
                ["responseMimeType"] = "application/json",
                ["responseSchema"] = JsonNode.Parse(SchemaJson),
            },
        }.ToJsonString();
}
