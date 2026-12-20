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
        /// <summary>
        /// Returns the span of each Pug line, excluding its LF or CRLF terminator.
        /// </summary>
        private static IReadOnlyList<TextSpan> GetPugLines(SourceText text)
        {
            TextLineCollection roslynLines = text.Lines;
            List<TextSpan> lines = new(roslynLines.Count);

            for (int index = 0, start = 0; index < roslynLines.Count; index++)
            {
                TextLine line = roslynLines[index];

                // Roslyn also splits lines at a lone CR, U+0085, U+2028 and U+2029.
                // SourceLocation.Advance counts each as one column, so keep the span open
                // until the next LF, CRLF or end of file.
                if (line.End < text.Length && text[line.EndIncludingLineBreak - 1] != '\n')
                    continue;

                lines.Add
                (
                    TextSpan.FromBounds(start, line.End)
                );

                start = line.EndIncludingLineBreak;
            }

            return lines;
        }

        /// <summary>
        /// Gets the source text, or <see langword="null"/> if Roslyn could not read the file
        /// or multiple inputs share the same normalized path.
        /// </summary>
        public SourceText? Text { get; } = text;

        /// <summary>
        /// Gets the Pug line spans, computed and cached on the first diagnostic lookup for this file.
        /// </summary>
        /// <remarks>Callers must first verify that <see cref="Text"/> is available.</remarks>
        public IReadOnlyList<TextSpan> PugLines => field ??= GetPugLines(Text!);

        /// <summary>
        /// Gets the normalized absolute path used for file lookup and diagnostic locations.
        /// </summary>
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

            // Even raw includes get their source positions from Pug's SourceReader. Resolve the
            // Pug position to a file offset before asking Roslyn for its own line and column.
            TextSpan line = file.PugLines
            [
                Math.Min
                (
                    Math.Max(location.Line - 1, 0),
                    file.PugLines.Count - 1
                )
            ];

            TextSpan span = new
            (
                line.Start + Math.Min
                (
                    Math.Max(location.Column - 1, 0),
                    line.Length
                ),
                0
            );

            return Location.Create(file.FullPath, span, text.Lines.GetLinePositionSpan(span));
        }
    }
}
