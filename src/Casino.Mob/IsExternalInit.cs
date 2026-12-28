#if NETSTANDARD
// The compiler looks for this marker in every assembly that has records; the one in Casino.Core is internal there.
namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }
#endif
