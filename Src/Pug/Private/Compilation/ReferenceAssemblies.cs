/********************************************************************************
* ReferenceAssemblies.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;


namespace Pug.Compilation
{
    /// <summary>
    /// Locates the framework assemblies used by runtime compilations.
    /// </summary>
    internal static class ReferenceAssemblies
    {
        #region Private
#if DEBUG
        internal
#else
        private
#endif
        static bool IsManagedAssembly(string path)
        {
            using FileStream stream = File.OpenRead(path);
            using PEReader reader = new(stream);

            try
            {
                return reader.HasMetadata && reader.GetMetadataReader().IsAssembly;
            }
            catch (BadImageFormatException)
            {
                return false;
            }
        }

        private static IReadOnlyCollection<string> FilterAssemblies(IEnumerable<string> paths) => [.. paths.Where(IsManagedAssembly).Distinct(StringComparer.OrdinalIgnoreCase)];

#if DEBUG
        internal
#else
        private
#endif
        static IEnumerable<string>? GetReferencePackAssemblies(string frameworkDescription)
        {
            int separator = frameworkDescription.LastIndexOf(' ');
            if (separator < 0 || !Version.TryParse(frameworkDescription.Substring(separator + 1), out Version? version))
                return null;

            return frameworkDescription[..separator] switch
            {
                ".NET" => GetDotNetReferencePackAssemblies("net", version),
                ".NET Core" => GetDotNetReferencePackAssemblies("netcoreapp", version),
                ".NET Framework" => GetNetFrameworkReferenceAssemblies(version),
                _ => null
            };
        }

#if DEBUG
        internal
#else
        private
#endif
        static IEnumerable<string>? GetDotNetReferencePackAssemblies(string targetFrameworkPrefix, Version runtimeVersion)
        {
            IEnumerable<string>? result = null;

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

                result = Directory.Exists(referenceDirectory)
                    ? Directory.EnumerateFiles(referenceDirectory, "*.dll", SearchOption.TopDirectoryOnly)
                    : null;

                break;
            }

            return result;
        }

#if DEBUG
        internal
#else
        private
#endif
        static IEnumerable<string>? GetNetFrameworkReferenceAssemblies(Version version)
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
                return null;

            IEnumerable<string> references = Directory.EnumerateFiles(referenceDirectory, "*.dll", SearchOption.TopDirectoryOnly);
            string netStandardFacade = Path.Combine(referenceDirectory, "Facades", "netstandard.dll");

            return File.Exists(netStandardFacade)
                ? [.. references, netStandardFacade]
                : references;
        }

        private static IEnumerable<string> GetRuntimeAssemblies() =>
            Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll", SearchOption.TopDirectoryOnly);
        #endregion

        /// <summary>
        /// Gets the framework contract assemblies preferred for compilation.
        /// </summary>
        public static IReadOnlyCollection<string> FrameworkProvided { get; } = FilterAssemblies
        (
            // Reference packs are SDK assets and may be absent from runtime-only deployments.
            // Fall back to the active runtime assemblies so compilation does not require an installed SDK.
            GetReferencePackAssemblies(RuntimeInformation.FrameworkDescription) ?? GetRuntimeAssemblies()
        );

        /// <summary>
        /// Gets the assemblies supplied by the active runtime.
        /// </summary>
        public static IReadOnlyCollection<string> RuntimeProvided { get; } = FilterAssemblies(GetRuntimeAssemblies());
    }
}
