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
        #region Private
        private readonly AdditionalTemplateFiles _templateFiles;

        private TemplateGeneration Report(params IEnumerable<Diagnostic> diagnostics) => this with
        {
            Diagnostics = [.. diagnostics]
        };

        private TemplateGeneration Report(IEnumerable<SourceDiagnostic> diagnostics) => Report
        (
            diagnostics.Select
            (
                diagnostic => Diagnostic.Create
                (
                    GeneratorDiagnostics.TemplateFailure,
                    _templateFiles.GetLocation(diagnostic, Location.None),
                    (DiagnosticSeverity) diagnostic.Severity,
                    null,
                    null,
                    diagnostic.Message
                )
            )
        );

        private TemplateGeneration ReportError(DiagnosticDescriptor descriptor, string message) => Report
        (
            Diagnostic.Create(descriptor, Location.None, DiagnosticSeverity.Error, null, null, message)
        );

        private TemplateGeneration(AdditionalTemplateFiles templateFiles) => _templateFiles = templateFiles;
        #endregion

        /// <summary>
        /// Gets the composition or lowering diagnostics, if any. Diagnostics without a source
        /// location are attached to each export declaration during source output.
        /// </summary>
        public IReadOnlyCollection<Diagnostic>? Diagnostics { get; private init; }

        /// <summary>
        /// Gets the lowered template implementation, if available.
        /// </summary>
        public CompilationUnitSyntax? Implementation { get; private init; }

        /// <summary>
        /// Gets the template's lowering request, if its path was resolved.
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
        /// Ordered dependency fingerprints, including dependencies encountered before a failure.
        /// </summary>
        public IReadOnlyList<string> FileFingerprints { get; private init; } = [];

        /// <summary>
        /// The shape of the template's data type.
        /// </summary>
        public string? DataTypeFingerprint { get; private init; }

        /// <summary>
        /// Indicates whether the template has composed successfully and has no composition or lowering error.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Request), nameof(Template))]
        public bool IsValid =>
            Request is not null &&
            Template is not null &&
            Diagnostics?.Any(static d => d.Severity is DiagnosticSeverity.Error) is not true;

        /// <summary>
        /// Parses and lowers a successfully composed template, preserving its input fingerprints on failure.
        /// </summary>
        /// <param name="cancellationToken">The token used to cancel parsing and lowering.</param>
        /// <returns>The generation result containing an implementation or source diagnostics.</returns>
        public TemplateGeneration Lower(CancellationToken cancellationToken)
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
                return Report(exception.Diagnostics);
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
            Request?.CodeGeneration.InternalVariableNamePrefix == other.Request?.CodeGeneration.InternalVariableNamePrefix &&
            FileFingerprints.SequenceEqual(other.FileFingerprints, StringComparer.Ordinal);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            int hash = (TemplatePath, DataTypeFingerprint, Request?.CodeGeneration.InternalVariableNamePrefix).GetHashCode();

            foreach (string fingerprint in FileFingerprints)
                hash = unchecked(hash * 31 + StringComparer.Ordinal.GetHashCode(fingerprint));

            return hash;
        }

        /// <summary>
        /// Composes a template and records all dependencies that determine its result, including missing inputs.
        /// </summary>
        /// <param name="declaration">A valid template declaration.</param>
        /// <param name="templateFiles">The additional files available for composition and diagnostic mapping.</param>
        /// <param name="options">The valid generator configuration.</param>
        /// <param name="cancellationToken">The token used to cancel composition.</param>
        /// <returns>The composed template or diagnostics, together with its input fingerprints.</returns>
        public static TemplateGeneration Create(TemplateDeclaration declaration, AdditionalTemplateFiles templateFiles, GeneratorOptions options, CancellationToken cancellationToken)
        {
            Debug.Assert(options.IsValid, "Options must be valid");
            Debug.Assert(declaration.IsValid, "Template declaration must be valid");

            TemplateGeneration generation = new(templateFiles)
            {
                DataTypeFingerprint = declaration.DataTypeFingerprint,
            };

            if (declaration.ResolvePath(options.ProjectDirectory!) is not { Length: > 0 } templatePath)
                return generation.ReportError(GeneratorDiagnostics.InvalidDeclaration, Resources.SourceGenerator_InvalidPath);

            generation = generation with
            {
                Request = LoweringRequestFactory.CreateForSourceGeneration(declaration.DataType!, templatePath, options),
                TemplatePath = templatePath
            };

            HashSet<string> referencedPaths = new(AdditionalTemplateFiles.PathComparer)
            {
                templateFiles.NormalizePath(templatePath)
            };

            if (!templateFiles.TryGet(templatePath, out AdditionalTemplateFile file) || file.Text is not { } source)
                generation = generation.ReportError(GeneratorDiagnostics.MissingInput, templatePath);
            else
                try
                {
                    using TextReader reader = new SourceTextReader(source);

                    generation = generation with
                    {
                        Template = TemplateComposer.Compose
                        (
                            reader,
                            OpenAndTrack,
                            new SourceDocument(generation.Request.TemplatePath!, file.FullPath),
                            cancellationToken
                        )
                    };
                }
                catch (SourceException exception)
                {
                    generation = generation.Report(exception.Diagnostics);
                }

            return generation with
            {
                FileFingerprints = [.. referencedPaths.Select(templateFiles.GetFingerprint).OrderBy(static fp => fp, StringComparer.Ordinal)]
            };

            TextReader OpenAndTrack(SourceDocument document)
            {
                // Record before opening so missing references are tracked too.
                referencedPaths.Add(templateFiles.NormalizePath(document.FilePath!));
                return templateFiles.Open(document);
            }
        }
    }
}
