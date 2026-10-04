/********************************************************************************
* TemplateGeneration.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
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

        // Copy only the inputs so the lazy key is recomputed on first use of the new record.
        // This constructor is used by the "with" operator.
        private TemplateGeneration(TemplateGeneration original)
        {
            _templateFiles = original._templateFiles;
            Diagnostics = original.Diagnostics;
            Implementation = original.Implementation;
            Request = original.Request;
            Template = original.Template;
            FileFingerprints = original.FileFingerprints;
            GenerationKey = original.GenerationKey;
        }

        private TemplateGeneration(AdditionalTemplateFiles templateFiles) => _templateFiles = templateFiles;

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private IStructuralEquatable EqualityKey => field ??=
        (
            GenerationKey,
            // Changing the internal variable prefix invalidates cached template generation.
            Request?.CodeGeneration.InternalVariableNamePrefix,
            // Structural comparison needs an array; adapt other lists once when this key is created.
            FileFingerprints as string[] ?? [.. FileFingerprints]
        );

        /// <summary>
        /// Composes a template and records all dependencies that determine its result, including missing inputs.
        /// </summary>
        /// <param name="declaration">A valid declaration whose template path has been resolved.</param>
        /// <param name="templateFiles">The additional files available for composition and diagnostic mapping.</param>
        /// <param name="options">The valid generator configuration.</param>
        /// <param name="tokenizationCache">The tokenization cache shared by this generation iteration.</param>
        /// <param name="cancellationToken">The token used to cancel composition.</param>
        /// <returns>The composed template or diagnostics, together with its input fingerprints.</returns>
#if DEBUG
        internal
#else
        private
#endif
        static TemplateGeneration Create(TemplateDeclaration declaration, AdditionalTemplateFiles templateFiles, GeneratorOptions options, TemplateTokenizationCache tokenizationCache, CancellationToken cancellationToken)
        {
            Debug.Assert(options.IsValid, "Options must be valid");
            Debug.Assert(declaration.IsValid, "Template declaration must be valid");

            TemplateGeneration generation = new(templateFiles)
            {
                GenerationKey = declaration.GenerationKey,
                Request = LoweringRequest.CreateForSourceGeneration(declaration.DataType!, declaration.TemplatePath!, options)
            };

            string templatePath = declaration.TemplatePath!;

            HashSet<string> referencedPaths = new(AdditionalTemplateFiles.PathComparer)
            {
                templateFiles.NormalizePath(templatePath)
            };

            if (!templateFiles.TryGet(templatePath, out AdditionalTemplateFile file) || file.Text is null)
                generation = generation.ReportError(GeneratorDiagnostics.MissingInput, templatePath);
            else
                try
                {
                    generation = generation with
                    {
                        Template = TemplateComposer.Compose
                        (
                            new SourceDocument(generation.Request.TemplatePath!, file.FullPath),
                            tokenizationCache,
                            templateFiles.Open,
                            // The composer reports each traversed source before opening it, including missing references.
                            document => referencedPaths.Add
                            (
                                templateFiles.NormalizePath(document.FilePath!)
                            ),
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
        }

        /// <summary>
        /// Parses and lowers a successfully composed template, preserving its input fingerprints on failure.
        /// </summary>
        /// <param name="cancellationToken">The token used to cancel parsing and lowering.</param>
        /// <returns>The generation result containing an implementation or source diagnostics.</returns>
#if DEBUG
        internal
#else
        private
#endif
        TemplateGeneration Lower(CancellationToken cancellationToken)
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
        /// Gets the lowering request containing the normalized logical template path.
        /// </summary>
        public LoweringRequest? Request { get; private init; }

        /// <summary>
        /// Gets the composed template, if composition succeeded.
        /// </summary>
        public ComposedTemplate? Template { get; private init; }

        /// <summary>
        /// Ordered dependency fingerprints, including dependencies encountered before a failure.
        /// </summary>
        public IReadOnlyList<string> FileFingerprints { get; private init; } = [];

        /// <summary>
        /// Gets the generation key used to match this implementation to its exports.
        /// </summary>
        public string? GenerationKey { get; private init; }

        /// <summary>
        /// Indicates whether the template has composed successfully and has no composition or lowering error.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Request), nameof(Template))]
        public bool IsValid =>
            Request is not null &&
            Template is not null &&
            Diagnostics?.Any(static d => d.Severity is DiagnosticSeverity.Error) is not true;

        /// <summary>
        /// Indicates whether the template has lowered successfully without error.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Implementation), nameof(Request), nameof(Template))]
        public bool IsLowered => IsValid && Implementation is not null;

        /// <summary>
        /// Creates an incremental provider that composes, lowers, and indexes all distinct template generation inputs.
        /// </summary>
        public static IncrementalValueProvider<ImmutableDictionary<string, TemplateGeneration>> CreateProvider
        (
            IncrementalGeneratorInitializationContext context,
            IncrementalValueProvider<ImmutableArray<TemplateDeclaration>> declarations,
            IncrementalValueProvider<GeneratorOptions> options
        )
        {
            // Build one file index per file/options update, shared by all templates in this run.
            // Collect means that changing any additional file invalidates this snapshot.
            IncrementalValueProvider<AdditionalTemplateFiles?> sources = context.AdditionalTextsProvider.Collect().Combine(options).Select
            (
                static (input, cancellationToken) => input.Right.IsValid
                    ? new AdditionalTemplateFiles(input.Left, input.Right.ProjectDirectory, cancellationToken)
                    : null
            );

            // Share tokenization across templates in the current source snapshot while composing
            // each entry independently. SelectMany exposes each result as a separate incremental value.
            IncrementalValuesProvider<TemplateGeneration> templates = declarations.Combine(sources).Combine(options).SelectMany
            (
                static (input, cancellationToken) => CreateAll(input.Left.Left, input.Left.Right, input.Right, cancellationToken)
            );

            // Roslyn compares the composed records through TemplateGeneration.Equals before this Select.
            // Equal generation keys, variable prefixes, and dependency fingerprints reuse the
            // previous Lower result (including failures); new or changed inputs are parsed and lowered.
            IncrementalValuesProvider<TemplateGeneration> generations = templates
                .Select(static (template, cancellationToken) => template.Lower(cancellationToken))
                .WithTrackingName("TemplateLowering");

            return generations.Collect().Select
            (
                static (items, _) => items.ToImmutableDictionary
                (
                    static item => item.GenerationKey!,
                    StringComparer.Ordinal
                )
            );

            static IEnumerable<TemplateGeneration> CreateAll(ImmutableArray<TemplateDeclaration> declarations, AdditionalTemplateFiles? sources, GeneratorOptions options, CancellationToken cancellationToken)
            {
                if (!options.IsValid || sources is null)
                    yield break;

                HashSet<string> inputs = new(StringComparer.Ordinal);
                TemplateTokenizationCache tokenizationCache = new();

                foreach (TemplateDeclaration declaration in declarations)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!declaration.IsValid)
                        continue;

                    if (inputs.Add(declaration.GenerationKey))
                        yield return Create(declaration, sources, options, tokenizationCache, cancellationToken);
                }
            }
        }

        /// <summary>
        /// Compares the inputs that determine generated code, excluding pipeline results.
        /// </summary>
        public bool Equals(TemplateGeneration? other) => ReferenceEquals(this, other) || EqualityKey.Equals(other?.EqualityKey, StructuralComparisons.StructuralEqualityComparer);

        /// <inheritdoc/>
        public override int GetHashCode() => EqualityKey.GetHashCode(StructuralComparisons.StructuralEqualityComparer);
    }
}
