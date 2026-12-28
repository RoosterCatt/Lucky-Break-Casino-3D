using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Casino.Mob;

/// <summary>
/// Turns the game state into JSON and back. The JSON is one flat object, "Guests.3.Purse": "120", so it needs only the
/// simplest part of a JSON library (Unity has no full one), numbers come back exactly, and the model classes can keep
/// their setters to themselves. Saved is every property of our own classes that can be set.
/// </summary>
internal static class SaveText
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

    public static string Write(object state) => JsonSerializer.Serialize(Flat(state));
    public static Dictionary<string, string> Flat(object state) { var flat = new Dictionary<string, string>(); Put(flat, "", state); return flat; }
    public static T FromFlat<T>(Dictionary<string, string> flat) where T : class => (T)Get(flat, "", typeof(T))!;

    public static T Read<T>(string json) where T : class
    {
        var flat = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        if (flat is null || flat.Count == 0) throw new ArgumentException("This is not a saved game.");
        return (T)Get(flat, "", typeof(T))!;
    }

    private static void Put(Dictionary<string, string> flat, string path, object? value)
    {
        switch (value)
        {
            case null: return;
            case string text: flat[path] = text; return;
            case double d: flat[path] = d.ToString("R", Plain); return;
            case Enum e: flat[path] = e.ToString(); return;
            case bool or int or ulong or decimal: flat[path] = Convert.ToString(value, Plain)!; return;
            case IList list:
                flat[path] = list.Count.ToString(Plain);
                for (int i = 0; i < list.Count; i++) Put(flat, path + "." + i, list[i]);
                return;
        }
        flat[path] = "";
        foreach (var p in Properties(value.GetType())) Put(flat, path + "." + p.Name, p.GetValue(value));
    }

    private static object? Get(Dictionary<string, string> flat, string path, Type type)
    {
        if (!flat.TryGetValue(path, out var text)) return null;
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string)) return text;
        if (type.IsEnum) return Enum.Parse(type, text);
        if (type.IsPrimitive || type == typeof(decimal)) return Convert.ChangeType(text, type, Plain);
        if (type.IsArray || type.IsGenericType)
        {
            // Arrays, lists and read-only lists.
            var item = type.IsArray ? type.GetElementType()! : type.GetGenericArguments()[0];
            int count = int.Parse(text, Plain);
            IList list = type.IsArray ? Array.CreateInstance(item, count) : (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(item))!;
            for (int i = 0; i < count; i++)
            {
                var value = Get(flat, path + "." + i, item);
                if (type.IsArray) list[i] = value; else list.Add(value);
            }
            return list;
        }
        var made = Activator.CreateInstance(type, nonPublic: true)!;
        foreach (var p in Properties(type))
            if (Get(flat, path + "." + p.Name, p.PropertyType) is { } value) p.SetValue(made, value);
            else if (!p.PropertyType.IsValueType || Nullable.GetUnderlyingType(p.PropertyType) is not null) p.SetValue(made, null);
        return made;
    }

    // Saves are also written on a helper thread, so several threads may fill this at once.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, List<PropertyInfo>> Known = new();

    private static List<PropertyInfo> Properties(Type type)
    {
        if (Known.TryGetValue(type, out var found)) return found;
        found = [];
        foreach (var p in type.GetProperties(All)) if (p.SetMethod is not null && p.GetIndexParameters().Length == 0) found.Add(p);
        return Known[type] = found;
    }
}
