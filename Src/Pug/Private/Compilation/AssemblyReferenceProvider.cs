/********************************************************************************
* AssemblyReferenceProvider.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Pug.Compilation
{
    /// <summary>
    /// Supplies reusable assembly reference entries and resolves assemblies for a runtime compiler.
    /// </summary>
    /// <remarks>Each <see cref="TemplateCompiler"/> owns a provider shared by its compilations.</remarks>
    internal sealed class AssemblyReferenceProvider(IAssemblyLoader assemblyLoader)
    {
        #region Private
        private const string c_dllSearchPattern = "*.dll";

        private readonly ConcurrentDictionary<string, AssemblyReferenceEntry> _additionalReferences = new
        (
            Path.DirectorySeparatorChar is '\\' ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal
        );

        // ConditionalWeakTable lets an entry disappear when its referencing assembly is otherwise unreachable
        // so a long-lived compiler won't prevent collectible contexts from unloading.
        private readonly ConditionalWeakTable<Assembly, ConcurrentDictionary<string, Assembly>> _loadedAssemblies = new();

        /// <summary>
        /// Creates deferred reference entries keyed by simple assembly name, skipping files whose identities cannot be read.
        /// </summary>
        private static Dictionary<string, AssemblyReferenceEntry> CreateReferenceEntries(IEnumerable<string> assemblyPaths)
        {
            Dictionary<string, AssemblyReferenceEntry> references = new(StringComparer.OrdinalIgnoreCase);

            foreach (string assemblyPath in assemblyPaths)
            {
                AssemblyReferenceEntry assemblyReferenceEntry;

                try
                {
                    assemblyReferenceEntry = new AssemblyReferenceEntry(assemblyPath);
                }
                catch (BadImageFormatException)
                {
                    continue;
                }

                references[assemblyReferenceEntry.Name.Name] = assemblyReferenceEntry;
            }

            return references;
        }

        /// <summary>
        /// Tries to locate installed framework reference assembly paths.
        /// </summary>
        /// <param name="frameworkDescription">The runtime framework name and version.</param>
        /// <param name="referencePaths">The reference assembly paths on success, or null when unavailable.</param>
        /// <returns>Whether framework reference assemblies could be located.</returns>
#if DEBUG
        internal
#else
        private
#endif
        static bool TryGetFrameworkReferencePaths(string frameworkDescription, [NotNullWhen(true)] out IEnumerable<string>? referencePaths)
        {
            referencePaths = null;
            int separator = frameworkDescription.LastIndexOf(' ');
            if (separator < 0 || !Version.TryParse(frameworkDescription[(separator + 1)..], out Version? version))
                return false;

            return frameworkDescription[..separator] switch
            {
                ".NET" => TryGetDotNetReferencePackPaths("net", version, out referencePaths),
                ".NET Core" => TryGetDotNetReferencePackPaths("netcoreapp", version, out referencePaths),
                ".NET Framework" => TryGetNetFrameworkReferencePaths(version, out referencePaths),
                _ => false
            };
        }

        /// <summary>
        /// Gets assembly paths from the highest installed reference pack matching the runtime's major and minor version.
        /// </summary>
        /// <param name="targetFrameworkPrefix">The framework prefix used by the reference pack.</param>
        /// <param name="runtimeVersion">The runtime version whose major and minor version must match.</param>
        /// <param name="referencePaths">The reference assembly paths on success, or null when unavailable.</param>
        /// <returns>Whether a matching reference pack could be located.</returns>
#if DEBUG
        internal
#else
        private
#endif
        static bool TryGetDotNetReferencePackPaths(string targetFrameworkPrefix, Version runtimeVersion, [NotNullWhen(true)] out IEnumerable<string>? referencePaths)
        {
            referencePaths = null;

            for (DirectoryInfo? directory = new(RuntimeEnvironment.GetRuntimeDirectory()); directory is not null; directory = directory.Parent)
            {
                string packRoot = Path.Combine(directory.FullName, "packs", "Microsoft.NETCore.App.Ref");
                if (!Directory.Exists(packRoot))
                    continue;

                string? selectedPack = null;
                Version? selectedVersion = null;

                // Multiple reference packs may be installed. Select the highest version matching the runtime's major and minor version.
                foreach (string candidate in Directory.EnumerateDirectories(packRoot))
                {
                    if
                    (
                        !Version.TryParse(Path.GetFileName(candidate), out Version? candidateVersion) ||
                        candidateVersion.Major != runtimeVersion.Major ||
                        candidateVersion.Minor != runtimeVersion.Minor ||
                        (selectedVersion is not null && candidateVersion.CompareTo(selectedVersion) <= 0)
                    )
                        continue;

                    selectedPack = candidate;
                    selectedVersion = candidateVersion;
                }

                if (selectedPack is null)
                    break;

                string referenceDirectory = Path.Combine
                (
                    selectedPack,
                    "ref",
                    $"{targetFrameworkPrefix}{runtimeVersion.Major}.{runtimeVersion.Minor}"
                );

                if (Directory.Exists(referenceDirectory))
                    referencePaths = Directory.EnumerateFiles(referenceDirectory, c_dllSearchPattern, SearchOption.TopDirectoryOnly);

                break;
            }

            return referencePaths is not null;
        }

        /// <summary>
        /// Gets installed .NET Framework reference assembly paths, including the .NET Standard facade when present.
        /// </summary>
        /// <param name="version">The .NET Framework version to locate.</param>
        /// <param name="referencePaths">The reference assembly paths on success, or null when unavailable.</param>
        /// <returns>Whether the reference assembly directory could be located.</returns>
#if DEBUG
        internal
#else
        private
#endif
        static bool TryGetNetFrameworkReferencePaths(Version version, [NotNullWhen(true)] out IEnumerable<string>? referencePaths)
        {
            string referenceDirectory = Path.Combine
            (
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Reference Assemblies",
                "Microsoft",
                "Framework",
                ".NETFramework",
                $"v{version.Major}.{version.Minor}"
            );

            if (!Directory.Exists(referenceDirectory))
            {
                referencePaths = null;
                return false;
            }

            IEnumerable<string> paths = Directory.EnumerateFiles(referenceDirectory, c_dllSearchPattern, SearchOption.TopDirectoryOnly);
            string netStandardFacade = Path.Combine(referenceDirectory, "Facades", "netstandard.dll");

            referencePaths = File.Exists(netStandardFacade)
                ? [.. paths, netStandardFacade]
                : paths;
            return true;
        }

        /// <summary>
        /// Gets DLL paths from the active runtime directory.
        /// </summary>
        private static IEnumerable<string> GetRuntimeAssemblyPaths() => Directory.EnumerateFiles
        (
            RuntimeEnvironment.GetRuntimeDirectory(),
            c_dllSearchPattern,
            SearchOption.TopDirectoryOnly
        );
        #endregion

        /// <summary>
        /// Creates a provider using the default assembly loader.
        /// </summary>
        public AssemblyReferenceProvider() : this(DefaultAssemblyLoader.Instance) { }

        /// <summary>
        /// Gets a cached dependency or resolves it through the configured loader.
        /// </summary>
        /// <param name="contextAssembly">The referencing assembly that identifies the loading scope.</param>
        /// <param name="assemblyName">The full assembly identity to resolve.</param>
        /// <returns>The resolved assembly, cached by referencing assembly and full identity.</returns>
        public Assembly GetOrLoadAssembly(Assembly contextAssembly, AssemblyName assemblyName)
        {
            ConcurrentDictionary<string, Assembly> loadedAssemblies = _loadedAssemblies.GetValue
            (
                contextAssembly,
                static _ => new ConcurrentDictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase)
            );

            if (loadedAssemblies.TryGetValue(assemblyName.FullName, out Assembly assembly))
                return assembly;

            return loadedAssemblies.GetOrAdd
            (
                assemblyName.FullName,
                assemblyLoader.Resolve(contextAssembly, assemblyName)
            );
        }

        /// <summary>
        /// Gets deferred entries for framework contract assemblies, keyed by simple name, or <see langword="null"/> when unavailable.
        /// </summary>
        public IReadOnlyDictionary<string, AssemblyReferenceEntry>? FrameworkReferences { get; } =
            // Reference packs are SDK assets and may be absent from runtime-only deployments.
            TryGetFrameworkReferencePaths(RuntimeInformation.FrameworkDescription, out IEnumerable<string>? referencePaths)
                ? CreateReferenceEntries(referencePaths)
                : null;

        /// <summary>
        /// Gets deferred entries for managed assemblies in the active runtime directory, keyed by simple name.
        /// </summary>
        public IReadOnlyDictionary<string, AssemblyReferenceEntry> RuntimeReferences { get; } = CreateReferenceEntries(GetRuntimeAssemblyPaths());

        /// <summary>
        /// Gets a cached additional reference entry or creates one from the supplied assembly's location.
        /// </summary>
        /// <param name="assembly">The loaded assembly whose location identifies the cached metadata source.</param>
        /// <returns>An entry whose metadata reference is resolved when first accessed.</returns>
        public AssemblyReferenceEntry GetOrAddReferenceEntry(Assembly assembly) => _additionalReferences.GetOrAdd
        (
            assembly.Location,
            static path => new AssemblyReferenceEntry(path)
        );
    }
}
