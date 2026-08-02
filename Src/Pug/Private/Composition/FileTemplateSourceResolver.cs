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
        #region Private
        private FileTemplateSourceResolver() { }

        private static ResolvedTemplateSource OpenSource(string filePath)
        {
            TemplateSourceIdentity identity = TemplateSourceIdentity.FromFilePath(filePath);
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

        private static void ValidateReference(string reference)
        {
            if (reference is not { Length: > 0 })
                throw new ArgumentException(Resources.FileTemplateSourceResolver_MissingReference, nameof(reference));
        }
        #endregion

        /// <summary>
        /// Gets the shared filesystem resolver.
        /// </summary>
        public static FileTemplateSourceResolver Instance { get; } = new();

        /// <inheritdoc />
        ResolvedTemplateSource ITemplateSourceResolver.ResolveEntry(string reference)
        {
            ValidateReference(reference);
            return OpenSource(reference);
        }

        /// <inheritdoc />
        ResolvedTemplateSource ITemplateSourceResolver.Resolve(string reference, SourceDocument? referringDocument)
        {
            ValidateReference(reference);

            try
            {
                if (Path.IsPathRooted(reference))
                    return OpenSource(reference);

                return OpenSource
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
            catch (Exception exception)
            {
                throw new TemplateSourceResolutionException(exception);
            }
        }
    }
}
