/********************************************************************************
* TemplateGeneration.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.SourceGeneration
{
    using ASTLowerer;
    using Composition;
    using Exceptions;
    using Parser;
    using Properties;

    /// <summary>
    /// Carries a template through composition and lowering, comparing only generation inputs.
    /// </summary>
    internal sealed record TemplateGeneration : IHasDiagnostics
    {
        private static TemplateGeneration Report(params IEnumerable<Diagnostic> diagnostics) => new()
        {
            Diagnostics = [.. diagnostics]
        };

        private static TemplateGeneration Report(IEnumerable<SourceDiagnostic> diagnostics, AdditionalTemplateFiles templateFiles, Location fallback) => Report
        (
            diagnostics.Select
            (
                diagnostic => Diagnostic.Create
                (
                    GeneratorDiagnostics.TemplateFailure,
                    templateFiles.GetLocation(diagnostic, fallback),
                    diagnostic.Message,
                    (DiagnosticSeverity) diagnostic.Severity
                )
            )
        );

        private static TemplateGeneration ReportError(DiagnosticDescriptor descriptor, Location location, string message) => Report
        (
            Diagnostic.Create(descriptor, location, DiagnosticSeverity.Error, null, null, message)
        );

        /// <summary>
        /// Gets the composition or lowering diagnostics, if any.
        /// </summary>
        public IReadOnlyCollection<Diagnostic>? Diagnostics { get; private init; }

        /// <summary>
        /// Gets the lowered template implementation, if available.
        /// </summary>
        public CompilationUnitSyntax? Implementation { get; private init; }

        /// <summary>
        /// Gets the template's lowering request, if its entry text was found.
        /// </summary>
        public LoweringRequest? Request { get; private init; }

        /// <summary>
        /// Gets the composed template, if composition succeeded.
        /// </summary>
        public ComposedTemplate? Template { get; private init; }

        /// <summary>
        /// The project-relative entry template path.
        /// </summary>
        public string? TemplatePath { get; private init; }

        /// <summary>
        /// Ordered dependency fingerprints.
        /// </summary>
        public IReadOnlyList<string>? FileFingerprints { get; private init; }

        /// <summary>
        /// The shape of the template's data type.
        /// </summary>
        public string? DataTypeFingerprint { get; private init; }

        /// <summary>
        /// Indicates whether the template has composed successfully and has no composition or lowering error.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Request), nameof(Template))]
        public bool IsValid =>
            Template is not null &&
            Diagnostics?.Any(static d => d.Severity is DiagnosticSeverity.Error) is false;

        /// <summary>
        /// TODO
        /// </summary>
        /// <param name="templateFiles"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public TemplateGeneration Lower(AdditionalTemplateFiles templateFiles, CancellationToken cancellationToken)
        {
            if (!IsValid)
                return this;

            try
            {
                CompilationUnitSyntax implementation = DocumentLowerer.Default.Lower
                (
                    Parser.Parse(Template, cancellationToken),
                    Request,
                    dependencyCollector: null,
                    cancellationToken
                );

                return this with { Implementation = implementation };
            }
            catch (SourceException exception)
            {
                return Report(exception.Diagnostics, templateFiles, Location.None /*templateFiles must provide a valid location*/);
            }
        }

        /// <summary>
        /// Compares the inputs that determine generated code, excluding pipeline results.
        /// </summary>
        public bool Equals(TemplateGeneration? other) =>
            ReferenceEquals(this, other) ||
            other is not null &&
            TemplatePath == other.TemplatePath &&
            DataTypeFingerprint == other.DataTypeFingerprint &&
            // When GeneratorOptions.InternalVariableNamePrefix changes we need to reload all templates
            Request?.CodeGeneration.InternalVariableNamePrefix == other.Request?.CodeGeneration.InternalVariableNamePrefix &&
            FileFingerprints.SequenceEqual(other.FileFingerprints, StringComparer.Ordinal);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            HashCode result = new();

            result.Add(TemplatePath, StringComparer.Ordinal);
            result.Add(DataTypeFingerprint, StringComparer.Ordinal);
            result.Add(Request?.CodeGeneration.InternalVariableNamePrefix, StringComparer.Ordinal);

            foreach (string fingerprint in FileFingerprints!)
                result.Add(fingerprint, StringComparer.Ordinal);

            return result.ToHashCode();
        }

        /// <summary>
        /// TODO
        /// </summary>
        /// <param name="declaration"></param>
        /// <param name="templateFiles"></param>
        /// <param name="options"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public static TemplateGeneration Create(TemplateDeclaration declaration, AdditionalTemplateFiles templateFiles, GeneratorOptions options, CancellationToken cancellationToken)
        {
            Debug.Assert(options.IsValid, "Options must be valid");
            Debug.Assert(declaration.IsValid, "Template declaration must be valid");

            HashSet<string> referencedPaths = new(AdditionalTemplateFiles.PathComparer);

            if (declaration.ResolvePath(options.ProjectDirectory!) is not { Length: > 0 } templatePath)
                return ReportError(GeneratorDiagnostics.MissingInput, declaration.Location, Resources.SourceGenerator_InvalidPath);

            referencedPaths.Add(templateFiles.NormalizePath(templatePath));

            if (!templateFiles.TryGet(templatePath, out AdditionalTemplateFile file) || file.Text is not { } source)
                return ReportError(GeneratorDiagnostics.MissingInput, declaration.Location, templatePath);

            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(declaration.DataType!, templatePath, options);

            try
            {
                using TextReader reader = new SourceTextReader(source);

                ComposedTemplate template = TemplateComposer.Compose
                (
                    reader,
                    OpenAndTrack,
                    new SourceDocument(request.TemplatePath!, file.FullPath),
                    cancellationToken
                );

                return new TemplateGeneration
                {
                    DataTypeFingerprint = declaration.DataTypeFingerprint,
                    Request = request,
                    Template = template,
                    TemplatePath = templatePath,
                    FileFingerprints = [..referencedPaths.Select(templateFiles.GetFingerprint).OrderBy(fp => fp)]
                };
            }
            catch (SourceException exception)
            {
                return Report
                (
                    exception.Diagnostics,
                    templateFiles,
                    declaration.Location
                );
            }

            TextReader OpenAndTrack(SourceDocument document)
            {
                // Record before opening so missing references are tracked too.
                referencedPaths.Add
                (
                    templateFiles.NormalizePath(document.FilePath!)
                );

                return templateFiles.Open(document);
            }
        }
    }
}
