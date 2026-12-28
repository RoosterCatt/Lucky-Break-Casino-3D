// A small JSON reader and writer with the names of System.Text.Json, for the Unity build only.
// Supports: numbers, bool, string, enums as numbers, null, lists, arrays, dictionaries, classes and records.
#pragma warning disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;

namespace System.Text.Json.Serialization
{
    [AttributeUsage(AttributeTargets.Constructor)] public sealed class JsonConstructorAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)] public sealed class JsonIgnoreAttribute : Attribute { }
}

namespace System.Text.Json
{
    public sealed class JsonException : Exception { public JsonException(string message) : base(message) { } }
    public sealed class JsonSerializerOptions { public bool WriteIndented { get; set; } }

    public static class JsonSerializer
    {
        public static string Serialize<T>(T value, JsonSerializerOptions? options = null)
        {
            var sb = new StringBuilder(); Write(sb, value, options?.WriteIndented == true ? 0 : -1); return sb.ToString();
        }

        public static T? Deserialize<T>(string json, JsonSerializerOptions? options = null)
        {
            int i = 0; object? tree = Parse(json, ref i); Skip(json, ref i);
            if (i != json.Length) throw new JsonException("Text after the end at " + i);
            return (T?)Convert(tree, typeof(T));
        }

        private static IEnumerable<PropertyInfo> Props(Type t) =>
            t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.GetCustomAttribute<JsonIgnoreAttribute>() == null);

        private static void Write(StringBuilder sb, object? v, int depth)
        {
            void Line(int d) { if (d >= 0) sb.Append('\n').Append(' ', d * 2); }
            int inner = depth < 0 ? -1 : depth + 1;
            switch (v)
            {
                case null: sb.Append("null"); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case string s: Quote(sb, s); return;
                case char c: Quote(sb, c.ToString()); return;
                case Enum e: sb.Append(System.Convert.ToInt64(e).ToString(CultureInfo.InvariantCulture)); return;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
                case decimal or int or long or uint or ulong or short or ushort or byte or sbyte: sb.Append(((IFormattable)v).ToString(null, CultureInfo.InvariantCulture)); return;
                case IDictionary map:
                {
                    sb.Append('{'); bool first = true;
                    foreach (DictionaryEntry e in map) { if (!first) sb.Append(','); first = false; Line(inner); Quote(sb, e.Key is Enum k ? k.ToString() : System.Convert.ToString(e.Key, CultureInfo.InvariantCulture)!); sb.Append(depth < 0 ? ":" : ": "); Write(sb, e.Value, inner); }
                    if (!first) Line(depth); sb.Append('}'); return;
                }
                case IEnumerable list:
                {
                    sb.Append('['); bool first = true;
                    foreach (object? e in list) { if (!first) sb.Append(','); first = false; Line(inner); Write(sb, e, inner); }
                    if (!first) Line(depth); sb.Append(']'); return;
                }
                default:
                {
                    sb.Append('{'); bool first = true;
                    foreach (var p in Props(v.GetType())) { if (!first) sb.Append(','); first = false; Line(inner); Quote(sb, p.Name); sb.Append(depth < 0 ? ":" : ": "); Write(sb, p.GetValue(v), inner); }
                    if (!first) Line(depth); sb.Append('}'); return;
                }
            }
        }

        private static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
                switch (c)
                {
                    case '"': sb.Append("\\\""); break; case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break; case '\r': sb.Append("\\r"); break; case '\t': sb.Append("\\t"); break;
                    default: if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            sb.Append('"');
        }

        // ---- reading: text -> Dictionary, List, string, decimal text (Num), bool, null -> the wanted type

        private sealed class Num { public string Text = ""; }

        private static void Skip(string s, ref int i) { while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\uFEFF')) i++; }

        private static object? Parse(string s, ref int i)
        {
            Skip(s, ref i); if (i >= s.Length) throw new JsonException("The text ends too early");
            char c = s[i];
            if (c == '{')
            {
                var map = new Dictionary<string, object?>(); i++; Skip(s, ref i);
                if (Peek(s, i) == '}') { i++; return map; }
                while (true)
                {
                    Skip(s, ref i); string key = Text(s, ref i); Skip(s, ref i); Expect(s, ref i, ':'); map[key] = Parse(s, ref i); Skip(s, ref i);
                    if (Peek(s, i) == ',') { i++; continue; }
                    Expect(s, ref i, '}'); return map;
                }
            }
            if (c == '[')
            {
                var list = new List<object?>(); i++; Skip(s, ref i);
                if (Peek(s, i) == ']') { i++; return list; }
                while (true)
                {
                    list.Add(Parse(s, ref i)); Skip(s, ref i);
                    if (Peek(s, i) == ',') { i++; continue; }
                    Expect(s, ref i, ']'); return list;
                }
            }
            if (c == '"') return Text(s, ref i);
            if (Word(s, ref i, "true")) return true;
            if (Word(s, ref i, "false")) return false;
            if (Word(s, ref i, "null")) return null;
            int start = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == start) throw new JsonException($"Unexpected '{c}' at {i}");
            return new Num { Text = s.Substring(start, i - start) };
        }

        private static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';
        private static void Expect(string s, ref int i, char c) { if (Peek(s, i) != c) throw new JsonException($"Expected '{c}' at {i}"); i++; }
        private static bool Word(string s, ref int i, string w) { if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false; i += w.Length; return true; }

        private static string Text(string s, ref int i)
        {
            Expect(s, ref i, '"'); var sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new JsonException("Text without an end");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char e = Peek(s, i++);
                switch (e)
                {
                    case 'n': sb.Append('\n'); break; case 'r': sb.Append('\r'); break; case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break; case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length || !ushort.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort u)) throw new JsonException("Bad letter code at " + i);
                        sb.Append((char)u); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
        }

        private static object? Convert(object? v, Type t)
        {
            var nullable = Nullable.GetUnderlyingType(t);
            if (v == null) { if (t.IsValueType && nullable == null) throw new JsonException("Null where a " + t.Name + " is needed"); return null; }
            t = nullable ?? t;
            if (t == typeof(object)) return v is Num on ? decimal.Parse(on.Text, NumberStyles.Float, CultureInfo.InvariantCulture) : v;
            if (t == typeof(string)) return v as string ?? throw Wrong(v, t);
            if (t == typeof(bool)) return v is bool b ? b : throw Wrong(v, t);
            if (t.IsEnum) return v is Num en ? Enum.ToObject(t, long.Parse(en.Text, CultureInfo.InvariantCulture)) : v is string es ? Enum.Parse(t, es) : throw Wrong(v, t);
            if (v is Num n)
            {
                try
                {
                    if (t == typeof(decimal)) return decimal.Parse(n.Text, NumberStyles.Float, CultureInfo.InvariantCulture);
                    if (t == typeof(double)) return double.Parse(n.Text, NumberStyles.Float, CultureInfo.InvariantCulture);
                    if (t == typeof(float)) return float.Parse(n.Text, NumberStyles.Float, CultureInfo.InvariantCulture);
                    return System.Convert.ChangeType(n.Text, t, CultureInfo.InvariantCulture);
                }
                catch (Exception e) when (e is FormatException or OverflowException or InvalidCastException) { throw Wrong(n.Text, t); }
            }
            if (v is List<object?> list)
            {
                Type item = t.IsArray ? t.GetElementType()! : Generic(t, typeof(IEnumerable<>))?[0] ?? throw Wrong(v, t);
                if (t.IsArray || t.IsInterface)
                {
                    var arr = Array.CreateInstance(item, list.Count);
                    for (int k = 0; k < list.Count; k++) arr.SetValue(Convert(list[k], item), k);
                    return t.IsArray || t.IsInstanceOfType(arr) && !typeof(ICollection<>).MakeGenericType(item).IsAssignableFrom(t) ? arr : Activator.CreateInstance(typeof(List<>).MakeGenericType(item), arr);
                }
                object made = Activator.CreateInstance(t)!; var add = t.GetMethod("Add", new[] { item }) ?? throw Wrong(v, t);
                foreach (object? e in list) add.Invoke(made, new[] { Convert(e, item) });
                return made;
            }
            if (v is Dictionary<string, object?> map)
            {
                var kv = Generic(t, typeof(IDictionary<,>)) ?? Generic(t, typeof(IReadOnlyDictionary<,>));
                if (kv != null)
                {
                    var made = (IDictionary)Activator.CreateInstance(t.IsInterface ? typeof(Dictionary<,>).MakeGenericType(kv) : t)!;
                    foreach (var e in map) made[kv[0] == typeof(string) ? e.Key : kv[0].IsEnum ? Enum.Parse(kv[0], e.Key) : System.Convert.ChangeType(e.Key, kv[0], CultureInfo.InvariantCulture)] = Convert(e.Value, kv[1]);
                    return made;
                }
                return Build(map, t);
            }
            throw Wrong(v, t);
        }

        private static object Build(Dictionary<string, object?> map, Type t)
        {
            var ctors = t.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            var ctor = ctors.FirstOrDefault(c => c.GetCustomAttribute<JsonConstructorAttribute>() != null) ?? ctors.FirstOrDefault(c => c.GetParameters().Length == 0) ?? ctors.OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase); object made;
            if (ctor == null) made = Activator.CreateInstance(t)!;
            else
            {
                var args = ctor.GetParameters().Select(p =>
                {
                    used.Add(p.Name!);
                    string? key = map.Keys.FirstOrDefault(k => string.Equals(k, p.Name, StringComparison.OrdinalIgnoreCase));
                    if (key != null) return Convert(map[key], p.ParameterType);
                    return p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null;
                }).ToArray();
                made = ctor.Invoke(args);
            }
            foreach (var p in Props(t))
                if (!used.Contains(p.Name) && p.GetSetMethod() != null && map.TryGetValue(p.Name, out object? v)) p.SetValue(made, Convert(v, p.PropertyType));
            return made;
        }

        private static Type[]? Generic(Type t, Type shape) =>
            (t.IsGenericType && t.GetGenericTypeDefinition() == shape ? t : t.GetInterfaces().FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == shape))?.GetGenericArguments();
        private static JsonException Wrong(object v, Type t) => new($"'{v}' does not fit {t.Name}");
    }
}
