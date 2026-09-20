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
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Pug.SourceGeneration
{
    using Properties;

    internal sealed record AdditionalTemplateFile(SourceText? Text, string FullPath)
    {
        // Copy only the inputs so the lazy key is recomputed on first use of the new record.
        // This constructor is used by the "with" operator.
        private AdditionalTemplateFile(AdditionalTemplateFile original)
        {
            Text = original.Text;
            FullPath = original.FullPath;
        }

        /// <summary>
        /// Gets the lazily cached identity of this file's content checksum and full path.
        /// </summary>
        /// <remarks>
        /// Used by file equality and dependency tracking to invalidate template generation when
        /// an entry, include, or layout changes. Unlike <see cref="TemplateDeclaration.GenerationKey"/>,
        /// this identity includes file contents, so it changes when a template is edited in place.
        /// </remarks>
        public string Fingerprint => field ??= Pug.Fingerprint.Create(Text?.GetChecksum() ?? [], FullPath);

        public override int GetHashCode() => Fingerprint.GetHashCode();

        public bool Equals(AdditionalTemplateFile? other) => other?.Fingerprint.Equals(Fingerprint) is true;
    }

    /// <summary>
    /// Resolves template readers and diagnostic locations from registered compiler inputs.
    /// </summary>
    internal sealed class AdditionalTemplateFiles(ImmutableArray<AdditionalText> files, string projectDirectory, CancellationToken cancellation)
    {
        private readonly IReadOnlyDictionary<string, AdditionalTemplateFile> _files = files
            .Select
            (
                file => new AdditionalTemplateFile
                (
                    file.GetText(cancellation),
                    NormalizePath(projectDirectory, file.Path)
                )
            )
            .ToDictionary
            (
                static file => file.FullPath,
                static file => file,
                PathComparer
            );

        private static string NormalizePath(string projectDirectory, string path) => Path
            .GetFullPath
            (
                Path.Combine
                (
                    projectDirectory,
                    path.Replace('\\', Path.DirectorySeparatorChar)
                )
            )
            .Normalize(NormalizationForm.FormC);

        public static StringComparer PathComparer { get; } = Path.DirectorySeparatorChar is '\\'
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        /// <summary>
        /// Normalizes a dependency path using this project's directory.
        /// </summary>
        public string NormalizePath(string path) => NormalizePath(projectDirectory, path);

        /// <summary>
        /// Gets a dependency fingerprint, including a stable fingerprint for a missing file.
        /// </summary>
        public string GetFingerprint(string path) => TryGet(path, out AdditionalTemplateFile file)
            ? file.Fingerprint
            : Fingerprint.Create(NormalizePath(path));

        /// <summary>
        /// Finds an additional template file by its path.
        /// </summary>
        /// <param name="path">The absolute path or path relative to the project directory.</param>
        /// <param name="file">The matching file, if found.</param>
        /// <returns><see langword="true"/> if the file was found; otherwise, <see langword="false"/>.</returns>
        public bool TryGet(string path, [NotNullWhen(true)] out AdditionalTemplateFile file) => _files.TryGetValue
        (
            NormalizePath(path),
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
        public Location GetLocation(SourceDiagnostic diagnostic, Location fallback)
        {
            if (diagnostic.Document?.FilePath is not { } path || !TryGet(path, out AdditionalTemplateFile file) || file.Text is not { } text)
                return fallback;

            TextLine line = text.Lines
            [
                Math.Min
                (
                    Math.Max(diagnostic.Location.Line - 1, 0),
                    text.Lines.Count - 1
                )
            ];

            TextSpan span = new
            (
                line.Start + Math.Min
                (
                    Math.Max(diagnostic.Location.Column - 1, 0),
                    line.Span.Length
                ),
                0
            );

            return Location.Create(file.FullPath, span, text.Lines.GetLinePositionSpan(span));
        }
    }
}
