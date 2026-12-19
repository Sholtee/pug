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
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration
{
    using ASTLowerer;
    using Composition;
    using Parser;
    using Properties;

    /// <summary>
    /// Carries a template through composition and lowering, comparing only generation inputs.
    /// </summary>
    /// <param name="TemplateFiles">The registered sources used for composition and diagnostic mapping.</param>
    /// <param name="ParseOptions">The consuming project's options used to parse embedded C#.</param>
    /// <param name="Request">The lowering request containing the normalized logical template path.</param>
    /// <param name="GenerationKey">The generation key used to match this implementation to its exports.</param>
    internal sealed record TemplateGeneration(AdditionalTemplateFiles TemplateFiles, CSharpParseOptions ParseOptions, LoweringRequest Request, string GenerationKey) : IHasDiagnostics
    {
        #region Private
        /// <summary>
        /// Compares valid declarations for composition only. Source output still needs the current locations and export names.
        /// </summary>
        private sealed class GenerationKeyComparer : IEqualityComparer<TemplateDeclaration>
        {
            public static GenerationKeyComparer Instance { get; } = new();

            public bool Equals(TemplateDeclaration x, TemplateDeclaration y) => x.GenerationKey == y.GenerationKey;

            public int GetHashCode(TemplateDeclaration obj) => obj.GenerationKey.GetHashCode();
        }

        private IReadOnlyCollection<RoslynDiagnostic> MapDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        [
            .. diagnostics.Select
            (
                diagnostic => RoslynDiagnostic.Create
                (
                    diagnostic.Code,
                    "Pug.SourceGeneration",
                    diagnostic.Message,
                    (RoslynDiagnosticSeverity) diagnostic.Severity,
                    (RoslynDiagnosticSeverity) diagnostic.Severity,
                    isEnabledByDefault: true,
                    warningLevel: diagnostic.Severity is DiagnosticSeverity.Error ? 0 : 1,
                    title: new LocalizableResourceString
                    (
                        nameof(Resources.SourceGenerator_DiagnosticTitle),
                        Resources.ResourceManager,
                        typeof(Resources)
                    ),
                    location: TemplateFiles.GetLocation(diagnostic, Location.None)
                )
            )
        ];

        // Preserve the generation state without copying the lazy equality key.
        // This constructor is used by the "with" operator.
        private TemplateGeneration(TemplateGeneration original)
        {
            TemplateFiles = original.TemplateFiles;
            ParseOptions = original.ParseOptions;
            Diagnostics = original.Diagnostics;
            Implementation = original.Implementation;
            Request = original.Request;
            Template = original.Template;
            FileFingerprints = original.FileFingerprints;
            GenerationKey = original.GenerationKey;
        }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private IStructuralEquatable EqualityKey => field ??=
        (
            GenerationKey,
            // CSharpParseOptions implements the IEquatable interface
            ParseOptions,
            // Changing the internal variable prefix invalidates cached template generation.
            Request.CodeGeneration.InternalVariableNamePrefix,
            // Structural comparison needs an array; adapt other lists once when this key is created.
            FileFingerprints as string[] ?? [.. FileFingerprints]
        );

        /// <summary>
        /// Composes a template and records all dependencies that determine its result, including missing inputs.
        /// </summary>
        /// <param name="declaration">A valid declaration whose template path has been resolved.</param>
        /// <param name="templateFiles">The additional files available for composition and diagnostic mapping.</param>
        /// <param name="options">The valid generator configuration.</param>
        /// <param name="compositionContext">The composition resources shared by templates in this generation batch.</param>
        /// <param name="cancellationToken">The token used to cancel composition.</param>
        /// <returns>The composed template or diagnostics, together with its input fingerprints.</returns>
#if DEBUG
        internal
#else
        private
#endif
        static TemplateGeneration Create
        (
            TemplateDeclaration declaration,
            AdditionalTemplateFiles templateFiles,
            GeneratorOptions options,
            TemplateCompositionContext compositionContext,
            CancellationToken cancellationToken
        )
        {
            Debug.Assert(options.IsValid, "Options must be valid");
            Debug.Assert(declaration.IsValid, "Template declaration must be valid");

            TemplateGeneration generation = new
            (
                templateFiles,
                compositionContext.ParseOptions,
                LoweringRequest.CreateForSourceGeneration
                (
                    declaration.DataType!,
                    declaration.TemplatePath!,
                    options,
                    compositionContext.ParseOptions.LanguageVersion
                ),
                declaration.GenerationKey
            );

            string templatePath = declaration.TemplatePath!;

            HashSet<string> referencedPaths = new(TemplatePath.Comparer)
            {
                TemplatePath.Normalize(options.ProjectDirectory!, templatePath)
            };

            if (!templateFiles.TryGet(templatePath, out AdditionalTemplateFile file) || file.Text is null)
                generation = generation with
                {
                    Diagnostics =
                    [
                        RoslynDiagnostic.Create(GeneratorDiagnostics.MissingInput, Location.None, RoslynDiagnosticSeverity.Error, null, null, templatePath)
                    ]
                };
            else
            {
                ComposedTemplate composition = TemplateComposer.Compose
                (
                    compositionContext,
                    new CompositionRequest
                    (
                        new TemplateReference
                        (
                            new SourceDocument(generation.Request.TemplatePath!, file.FullPath)
                        ),
                        []
                    )
                    {
                        CancellationToken = cancellationToken
                    }
                );

                foreach (TemplateReference dependency in composition.Dependencies)
                    referencedPaths.Add
                    (
                        TemplatePath.Normalize(options.ProjectDirectory!, dependency.Identity.FilePath!)
                    );

                generation = generation with
                {
                    Template = composition,
                    Diagnostics = generation.MapDiagnostics(composition.Diagnostics)
                };
            }

            return generation with
            {
                FileFingerprints = referencedPaths
                    .Select(templateFiles.GetFingerprint)
                    .OrderBy(static fp => fp, StringComparer.Ordinal)
                    // A collection expression targeting IReadOnlyList<string> can produce a read-only wrapper.
                    // ToArray lets EqualityKey reuse the array without copying the fingerprints.
                    .ToArray()
            };
        }

        /// <summary>
        /// Parses available composed content and lowers it only without errors, preserving input fingerprints on failure.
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
            if (Template?.Tokens is null)
                return this;

            // Waiting for the parser's first check would copy all diagnostics even for a canceled parse.
            cancellationToken.ThrowIfCancellationRequested();

            // Template.Diagnostics is the published, read-only composition result; the parser needs a mutable bag to append its diagnostics.
            // A fresh bag keeps parsing from changing that result.
            DiagnosticBag diagnostics = [.. Template.Diagnostics];

            return this with
            {
                Implementation = Parser.TryParse(Template, diagnostics, out Document? document, cancellationToken)
                    ? DocumentLowerer.Default.Lower
                    (
                        document,
                        Request,
                        dependencyCollector: null,
                        cancellationToken
                    )
                    : null,
                Diagnostics = MapDiagnostics(diagnostics)
            };
        }
        #endregion

        /// <summary>
        /// Gets the composition and parsing diagnostics, if any. Diagnostics without a source
        /// location are attached to each export declaration during source output.
        /// </summary>
        public IReadOnlyCollection<RoslynDiagnostic>? Diagnostics { get; init; }

        /// <summary>
        /// Gets the lowered template implementation, if available.
        /// </summary>
        public CompilationUnitSyntax? Implementation { get; init; }

        /// <summary>
        /// Gets the composition result, including diagnostics and any available content.
        /// </summary>
        public ComposedTemplate? Template { get; init; }

        /// <summary>
        /// Ordered dependency fingerprints, including dependencies encountered before a failure.
        /// </summary>
        public IReadOnlyList<string> FileFingerprints { get; init; } = [];

        /// <summary>
        /// Indicates whether composition is available and no source errors have been reported.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Template))]
        public bool IsValid =>
            Template is not null &&
            Diagnostics?.Any(static d => d.Severity is RoslynDiagnosticSeverity.Error) is not true;

        /// <summary>
        /// Indicates whether the template has lowered successfully without error.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Implementation), nameof(Template))]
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
            IncrementalValueProvider<ImmutableArray<TemplateDeclaration>> inputs = declarations
                .SelectMany(DistinctInputs)
                .WithComparer(GenerationKeyComparer.Instance)
                .Collect();

            // Only index additional files for active exports. Changes to export names or
            // the variable prefix alone do not require a new file snapshot.
            IncrementalValueProvider<string?> projectDirectory = inputs
                .Combine(options)
                .Select
                (
                    static (input, _) => input.Right.IsValid && !input.Left.IsEmpty
                        ? input.Right.ProjectDirectory
                        : null
                );

            IncrementalValueProvider<AdditionalTemplateFiles?> sources = context
                .AdditionalTextsProvider
                .Collect()
                .Combine(projectDirectory)
                .Select
                (
                    static (input, cancellationToken) => input.Right is { } directory
                        ? new AdditionalTemplateFiles(input.Left, directory, cancellationToken)
                        : null
                );

            // Share tokenization and fragments across templates in the current source snapshot while composing
            // each entry independently. SelectMany exposes each result as a separate incremental value.
            IncrementalValuesProvider<TemplateGeneration> templates = inputs
                .Combine(sources)
                .Combine(options)
                .Combine(context.ParseOptionsProvider)
                .SelectMany
                (
                    static (input, cancellationToken) => CreateAll
                    (
                        input.Left.Left.Left,
                        input.Left.Left.Right,
                        input.Left.Right,
                        (CSharpParseOptions) input.Right,
                        cancellationToken
                    )
                )
                .WithTrackingName("TemplateComposition");

            // Roslyn compares the composed records through TemplateGeneration.Equals before this Select.
            // Equal generation keys, parse options, variable prefixes, and dependency fingerprints reuse the
            // previous Lower result (including failures); new or changed inputs are parsed and lowered.
            IncrementalValuesProvider<TemplateGeneration> generations = templates
                .Select(static (template, cancellationToken) => template.Lower(cancellationToken))
                .WithTrackingName("TemplateLowering");

            return generations.Collect().Select
            (
                static (items, _) => items.ToImmutableDictionary
                (
                    static item => item.GenerationKey,
                    StringComparer.Ordinal
                )
            );

            static IEnumerable<TemplateDeclaration> DistinctInputs(ImmutableArray<TemplateDeclaration> declarations, CancellationToken cancellationToken)
            {
                HashSet<TemplateDeclaration> inputs = new(GenerationKeyComparer.Instance);

                foreach (TemplateDeclaration declaration in declarations)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (declaration.IsValid && inputs.Add(declaration))
                        yield return declaration;
                }
            }

            static IEnumerable<TemplateGeneration> CreateAll
            (
                ImmutableArray<TemplateDeclaration> declarations,
                AdditionalTemplateFiles? sources,
                GeneratorOptions options,
                CSharpParseOptions parseOptions,
                CancellationToken cancellationToken
            )
            {
                if (sources is null)
                    yield break;

                TemplateCompositionContext compositionContext = new(sources.Open, parseOptions);

                foreach (TemplateDeclaration declaration in declarations)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    yield return Create(declaration, sources, options, compositionContext, cancellationToken);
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
