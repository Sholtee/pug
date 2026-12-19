/********************************************************************************
* AdditionalTemplateFiles.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Pug.SourceGeneration
{
    using Properties;

    /// <summary>
    /// Captures the normalized path and available text for a registered input.
    /// </summary>
    internal sealed class AdditionalTemplateFile(SourceText? text, string fullPath)
    {
        public SourceText? Text { get; } = text;

        public string FullPath { get; } = fullPath;

        /// <summary>
        /// Identifies the path and content of an entry, include, or layout for dependency tracking.
        /// </summary>
        public string Fingerprint => field ??= Pug.Fingerprint.Create
        (
            // Fingerprint.Create reads Roslyn's array without modifying or retaining it.
            ImmutableCollectionsMarshal.AsArray
            (
                Text?.GetChecksum() ?? default
            ) ?? [],
            FullPath
        );
    }

    /// <summary>
    /// Resolves template readers and diagnostic locations from registered compiler inputs.
    /// </summary>
    internal sealed class AdditionalTemplateFiles(ImmutableArray<AdditionalText> files, string projectDirectory, CancellationToken cancellation)
    {
        private readonly IReadOnlyDictionary<string, AdditionalTemplateFile> _files = IndexFiles(files, projectDirectory, cancellation);

        /// <summary>
        /// Keeps ambiguous paths unreadable so only templates that depend on them report an error.
        /// </summary>
        private static IReadOnlyDictionary<string, AdditionalTemplateFile> IndexFiles(ImmutableArray<AdditionalText> files, string projectDirectory, CancellationToken cancellation)
        {
            // An empty file list skips the loop, so check cancellation before allocating the index.
            cancellation.ThrowIfCancellationRequested();

            Dictionary<string, AdditionalTemplateFile> index = new(files.Length, TemplatePath.Comparer);

            foreach (AdditionalText file in files)
            {
                cancellation.ThrowIfCancellationRequested();

                string path = TemplatePath.Normalize(projectDirectory, file.Path);

                index[path] = new AdditionalTemplateFile
                (
                    index.ContainsKey(path) ? null : file.GetText(cancellation),
                    path
                );
            }

            return index;
        }

        /// <summary>
        /// Gets a dependency fingerprint, including a stable fingerprint for a missing file.
        /// </summary>
        public string GetFingerprint(string path) => TryGet(path, out AdditionalTemplateFile file)
            ? file.Fingerprint
            : Fingerprint.Create(TemplatePath.Normalize(projectDirectory, path));

        /// <summary>
        /// Finds an additional template file by its path.
        /// </summary>
        /// <param name="path">The absolute path or path relative to the project directory.</param>
        /// <param name="file">The matching file, if found.</param>
        /// <returns><see langword="true"/> if the file was found; otherwise, <see langword="false"/>.</returns>
        public bool TryGet(string path, [NotNullWhen(true)] out AdditionalTemplateFile file) => _files.TryGetValue
        (
            TemplatePath.Normalize(projectDirectory, path),
            out file
        );

        /// <summary>
        /// Opens an additional template file for reading.
        /// </summary>
        /// <param name="document">The source document identifying the template file.</param>
        /// <returns>A reader for the template text.</returns>
        /// <exception cref="FileNotFoundException">The document is not an additional template file or its text is unavailable.</exception>
        public TextReader Open(SourceDocument document)
        {
            if (!TryGet(document.FilePath!, out AdditionalTemplateFile? file) || file.Text is not { } text)
                throw new FileNotFoundException
                (
                    string.Format(Resources.Culture, Resources.SourceGenerator_MissingInput, document.Name),
                    document.FilePath
                );

            return new SourceTextReader(text);
        }

        /// <summary>
        /// Gets the location of a diagnostic within its source Pug file.
        /// </summary>
        /// <param name="diagnostic">The diagnostic containing the source document and one-based line and column.</param>
        /// <param name="fallback">The location to use when the source document cannot be resolved.</param>
        /// <returns>
        /// A zero-length location in the additional template file, or <paramref name="fallback"/> if its document
        /// is unknown or unavailable. The generator supplies the template declaration location as the fallback.
        /// </returns>
        /// <remarks>The diagnostic's line and column are clamped to the source file's bounds.</remarks>
        public Location GetLocation(Diagnostic diagnostic, Location fallback)
        {
            if (diagnostic.Location is not { } location || diagnostic.Document?.FilePath is not { } path || !TryGet(path, out AdditionalTemplateFile file) || file.Text is not { } text)
                return fallback;

            TextLine line = text.Lines
            [
                Math.Min
                (
                    Math.Max(location.Line - 1, 0),
                    text.Lines.Count - 1
                )
            ];

            TextSpan span = new
            (
                line.Start + Math.Min
                (
                    Math.Max(location.Column - 1, 0),
                    line.Span.Length
                ),
                0
            );

            return Location.Create(file.FullPath, span, text.Lines.GetLinePositionSpan(span));
        }
    }
}
