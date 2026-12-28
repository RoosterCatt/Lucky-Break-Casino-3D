// Small stand-ins for things the rules use that Unity's older class library lacks. Only in the netstandard2.1 build.
#pragma warning disable
using System.Collections.Generic;
using System.Linq;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
    [AttributeUsage(AttributeTargets.All)] internal sealed class RequiredMemberAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] internal sealed class CompilerFeatureRequiredAttribute : Attribute { public CompilerFeatureRequiredAttribute(string featureName) { } }
    [AttributeUsage(AttributeTargets.Parameter)] internal sealed class CallerArgumentExpressionAttribute : Attribute { public CallerArgumentExpressionAttribute(string parameterName) { } }
}

namespace System.Diagnostics.CodeAnalysis
{
    [AttributeUsage(AttributeTargets.Constructor)] internal sealed class SetsRequiredMembersAttribute : Attribute { }
}

namespace System
{
    public static class CorePolyfills
    {
        extension(ArgumentNullException)
        {
            public static void ThrowIfNull(object? argument, string? paramName = null) { if (argument is null) throw new ArgumentNullException(paramName); }
        }
        extension(System.IO.File)
        {
            public static void Move(string source, string target, bool overwrite)
            {
                if (overwrite && System.IO.File.Exists(target)) System.IO.File.Replace(source, target, null); else System.IO.File.Move(source, target);
            }
        }
        extension(Enum)
        {
            public static T[] GetValues<T>() where T : struct, Enum => (T[])Enum.GetValues(typeof(T));
        }
        public static T? MaxBy<T, TKey>(this IEnumerable<T> source, Func<T, TKey> key)
        {
            var cmp = Comparer<TKey>.Default; bool any = false; T? best = default; TKey bestKey = default!;
            foreach (var x in source) { var k = key(x); if (!any || cmp.Compare(k, bestKey) > 0) { any = true; best = x; bestKey = k; } }
            return best;
        }
        public static T? MinBy<T, TKey>(this IEnumerable<T> source, Func<T, TKey> key)
        {
            var cmp = Comparer<TKey>.Default; bool any = false; T? best = default; TKey bestKey = default!;
            foreach (var x in source) { var k = key(x); if (!any || cmp.Compare(k, bestKey) < 0) { any = true; best = x; bestKey = k; } }
            return best;
        }
    }
}
