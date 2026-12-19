using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace BetterMusicControl;

/// <summary>
/// Resolves embedded WinRT runtime assemblies into the Default ALC once per
/// process so plugin reloads never collide with CsWinRT's global registration.
/// </summary>
internal static class EmbeddedDependencies
{
    private const string ResourcePrefix = "BetterMusicControl.Embedded.";

    [ModuleInitializer]
    internal static void Initialize()
    {
        var assembly = typeof(EmbeddedDependencies).Assembly;
        var context = AssemblyLoadContext.GetLoadContext(assembly) ?? AssemblyLoadContext.Default;
        context.Resolving += (_, name) => Resolve(name);
    }

    private static Assembly? Resolve(AssemblyName name)
    {
        var simpleName = name.Name;
        return simpleName is null ? null : GetShared(simpleName);
    }

    internal static Assembly? GetShared(string simpleName, string? fallbackDirectory = null)
    {
        if (simpleName is not ("WinRT.Runtime" or "Microsoft.Windows.SDK.NET"))
        {
            return null;
        }

        lock (typeof(AssemblyLoadContext))
        {
            var winrt = EnsureSharedInDefault("WinRT.Runtime", fallbackDirectory);
            return simpleName == "WinRT.Runtime"
                ? winrt
                : EnsureSharedInDefault("Microsoft.Windows.SDK.NET", fallbackDirectory);
        }
    }

    private static Assembly? EnsureSharedInDefault(string simpleName, string? fallbackDirectory = null)
    {
        var defaultContext = AssemblyLoadContext.Default;
        var existing = defaultContext.Assemblies.FirstOrDefault(candidate =>
            string.Equals(candidate.GetName().Name, simpleName, StringComparison.Ordinal));
        if (existing != null)
        {
            return existing;
        }

        using var stream = typeof(EmbeddedDependencies).Assembly
            .GetManifestResourceStream(ResourcePrefix + simpleName + ".dll");
        if (stream is not null)
        {
            return defaultContext.LoadFromStream(stream);
        }

        if (!string.IsNullOrWhiteSpace(fallbackDirectory))
        {
            var candidate = Path.Combine(fallbackDirectory, simpleName + ".dll");
            if (File.Exists(candidate))
            {
                return defaultContext.LoadFromAssemblyPath(Path.GetFullPath(candidate));
            }
        }

        return null;
    }
}
