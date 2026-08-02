/********************************************************************************
* FileTemplateSourceResolver.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Resolves Pug template sources from physical files.
    /// </summary>
    internal sealed class FileTemplateSourceResolver : ITemplateSourceResolver
    {
        private FileTemplateSourceResolver() { }

        /// <summary>
        /// Gets the shared filesystem resolver.
        /// </summary>
        public static FileTemplateSourceResolver Instance { get; } = new();

        /// <inheritdoc />
        public ResolvedTemplateSource ResolveEntry(string reference)
        {
            TemplateSourceIdentity identity = TemplateSourceIdentity.FromFilePath(reference);
            string fullFilePath = identity.FilePath!;

            return new ResolvedTemplateSource
            (
                identity,
                new SourceReader
                (
                    File.OpenText(fullFilePath),
                    new SourceDocument(Path.GetFileName(fullFilePath), fullFilePath)
                )
            );
        }

        /// <inheritdoc />
        public ResolvedTemplateSource Resolve(string reference, SourceDocument? referringDocument) => Path.IsPathRooted(reference)
            ? ResolveEntry(reference)
            : ResolveEntry
            (
                Path.Combine
                (
                    Path.GetDirectoryName
                    (
                        Path.GetFullPath(referringDocument?.FilePath ?? throw new InvalidOperationException(Resources.FileTemplateSourceResolver_MissingReferringPath))
                    ),
                    reference
                )
            );
    }
}
