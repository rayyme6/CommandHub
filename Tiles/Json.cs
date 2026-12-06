using System.Text.Json.Nodes;

namespace CommandHub.Tiles;

/// <summary>Small helpers for reading tile content without ever throwing on bad JSON.</summary>
internal static class Json
{
    public static string Str(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";

    public static bool Bool(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static IEnumerable<JsonObject> Objects(JsonNode? n) =>
        n is JsonArray a ? a.OfType<JsonObject>() : [];
}
