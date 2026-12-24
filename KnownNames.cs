using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

// Reads a JSON file that may hold a name this version of the game doesn't know (a trait, seed or feeder that was renamed
// or removed, or came with a newer version). The JSON reader gives up on the whole file at the first one; here it costs
// only the thing that has it:
// - in a list or as a key (a bird's trait, a bag of seed): that entry goes;
// - what a thing is (the kinds below: a feeder's style, a layer's seed): the thing goes;
// - anything else (what a bird is doing, a setting): it starts at its default.
public static class KnownNames
{
    // A thing without one of these is nothing at all, and a default would turn it into something else.
    private static readonly Type[] Kinds = { typeof(FeederStyle), typeof(SeedType) };

    // Reads the text as a T. The names it didn't know are added to unknown. Throws if the text is no good otherwise.
    public static T Read<T>(string text, JsonSerializerOptions options, List<string> unknown) where T : class
    {
        T? value;
        try { value = JsonSerializer.Deserialize<T>(text, options); }
        catch (JsonException)
        {
            JsonNode? file = JsonNode.Parse(text);    // throws again if it isn't JSON at all
            List<string> found = new();
            Clean(file, typeof(T), found);
            if (found.Count == 0) throw;    // something else is wrong with it
            value = file.Deserialize<T>(options);
            unknown.AddRange(found.Distinct().Except(unknown).ToList());
        }
        return value ?? throw new InvalidDataException("the file is empty");
    }

    // Takes out what holds an unknown name, everywhere below this node. False when the node itself has to go.
    private static bool Clean(JsonNode? node, Type type, List<string> unknown)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (node == null) return true;
        if (type.IsEnum) return IsKnown(node is JsonValue ? node.ToString() : "", type, unknown);

        if (node is JsonArray list && IsA(type, typeof(List<>)))
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (!Clean(list[i], type.GetGenericArguments()[0], unknown)) list.RemoveAt(i);
            }
        }
        else if (node is JsonObject map && IsA(type, typeof(Dictionary<,>)))
        {
            Type[] of = type.GetGenericArguments();
            foreach ((string key, JsonNode? value) in map.ToList())
            {
                if (of[0].IsEnum && !IsKnown(key, of[0], unknown) || !Clean(value, of[1], unknown)) map.Remove(key);
            }
        }
        else if (node is JsonObject thing && type.IsClass)
        {
            foreach ((string name, JsonNode? value) in thing.ToList())
            {
                if (MemberType(type, name) is not Type member || Clean(value, member, unknown)) continue;
                if (Kinds.Contains(member)) return false;
                thing.Remove(name);
            }
        }
        return true;
    }

    private static bool IsKnown(string name, Type type, List<string> unknown)
    {
        if (Enum.TryParse(type, name, ignoreCase: true, out object? value) && Enum.IsDefined(type, value)) return true;
        unknown.Add(name);
        return false;
    }

    private static bool IsA(Type type, Type generic) => type.IsGenericType && type.GetGenericTypeDefinition() == generic;

    // The type of a class's public property or field with this name, or null.
    private static Type? MemberType(Type type, string name) =>
        type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.PropertyType ?? type.GetField(name, BindingFlags.Public | BindingFlags.Instance)?.FieldType;
}
