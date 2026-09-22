/********************************************************************************
* PugSourceGenerator.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.SourceGeneration
{
    using CodeAnalysis;

    /// <summary>
    /// Generates template implementations and their strongly typed catalog from assembly declarations.
    /// </summary>
    [
        SuppressMessage
        (
            "MicrosoftCodeAnalysisCorrectness",
            "RS1036:Specify analyzer banned API enforcement setting",
            Justification = "This assembly provides both runtime compilation and source generation; analyzer-only API restrictions cannot apply assembly-wide."
        )
    ]
    [Generator(LanguageNames.CSharp)]
    internal sealed class PugSourceGenerator : IIncrementalGenerator
    {
        #region Private
        /// <summary>
        /// Reports diagnostics and emits shared template implementations and one catalog member per valid export.
        /// </summary>
        /// <remarks>
        /// Iterates <paramref name="declarations"/> because <paramref name="templates"/> contains only distinct
        /// generation results for valid declarations, deduplicated by template path and data type.
        /// Multiple declarations can export the same implementation under different names, so each declaration
        /// needs its own catalog member while the shared implementation is emitted only once.
        /// <para>
        /// Invalid declarations have no generation result, but their diagnostics must still be reported.
        /// </para>
        /// <para>
        /// Declarations also supply current export names and fallback diagnostic locations. These details are
        /// excluded from template generation equality, allowing cached implementations to be reused when an
        /// export is renamed or its declaration moves without retaining stale names or locations.
        /// </para>
        /// </remarks>
        /// <param name="context">The context used to report diagnostics and add generated source.</param>
        /// <param name="declarations">All resolved export declarations, including invalid declarations.</param>
        /// <param name="templates">Distinct generation results for valid declarations, indexed by declaration fingerprint and possibly reused from the cache.</param>
        /// <param name="options">The generator options and their validation diagnostics.</param>
        private static void Generate(SourceProductionContext context, ImmutableArray<TemplateDeclaration> declarations, ImmutableDictionary<string, TemplateGeneration> templates, GeneratorOptions options)
        {
            if (declarations.IsEmpty)
                return;

            context.ReportDiagnostics(options.Diagnostics);

            if (!options.IsValid)
                return;

            // Different export names may share a path and data type, so emit their implementation only once.
            HashSet<string> implementations = new(StringComparer.Ordinal);

            foreach (TemplateDeclaration declaration in declarations)
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                context.ReportDiagnostics(declaration.Diagnostics);

                if (!declaration.IsValid)
                    continue;

                TemplateGeneration template = templates[declaration.GenerationKey];

                // Missing templates have no source location, so report their diagnostics at the declaration.
                context.ReportDiagnostics(template.Diagnostics, declaration.Location);

                if (!template.IsLowered)
                    continue;

                if (implementations.Add(template.Request.GeneratedTypeName))
                    context.AddSource($"{template.Request.GeneratedTypeName}.g.cs", template.Implementation);

                CompilationUnitSyntax catalog = TemplateCatalogEmitter.Emit
                (
                    declaration.MemberName,
                    template.Request.DataType,
                    template.Request.GeneratedTypeName
                );

                context.AddSource($"Pug.Templates.Export.{declaration.MemberName}.g.cs", catalog);
            }
        }
        #endregion

        /// <summary>
        /// Registers incremental input discovery, composition, lowering, and source emission.
        /// </summary>
        /// <remarks>
        /// Roslyn owns the cached values between runs of the same generator driver. These providers
        /// describe the dependency graph; downstream transforms run only when their inputs change.
        /// <code>
        /// declarations + additional-file snapshot + options
        ///                         |
        ///       compose one per path/data type
        ///                         |
        ///       compare TemplateGeneration input fingerprints
        ///                  /                    \
        ///             unchanged              new/changed
        ///                 |                       |
        ///       reuse lowered result         Parse + Lower
        ///                  \                    /
        ///                         Collect
        ///                            |
        ///           + current declarations and options
        ///                            |
        ///                    Generate exports
        /// </code>
        /// Composition still runs when the additional-file snapshot changes. The equality check
        /// after composition lets unrelated file edits reuse the previous parsing and lowering result.
        /// Catalog metadata uses a separate boolean provider and is reused while the presence of
        /// at least one successfully lowered implementation remains unchanged.
        /// </remarks>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            IncrementalValueProvider<GeneratorOptions> options = GeneratorOptions.ReadAll(context);

            // Resolve paths and duplicate exports once, preserving declaration order for diagnostics.
            IncrementalValueProvider<ImmutableArray<TemplateDeclaration>> declarations = TemplateDeclaration.ReadAll(context).Collect().Combine(options).Select
            (
                static (input, cancellationToken) => TemplateDeclaration.ResolveAll(input.Left, input.Right, cancellationToken)
            );

            IncrementalValuesProvider<TemplateGeneration> generations = TemplateGeneration.ReadAll(context, declarations, options);

            // Cache metadata independently; only the presence of a lowered implementation matters.
            IncrementalValueProvider<bool> needsMetadata = generations
                .Select(static (template, _) => template.IsLowered)
                .Collect()
                .Select(static (results, _) => results.Contains(true))
                .WithTrackingName("CatalogMetadata");

            context.RegisterSourceOutput
            (
                needsMetadata,
                static (context, emitMetadata) =>
                {
                    if (emitMetadata)
                        context.AddSource("Pug.Templates.Metadata.g.cs", TemplateCatalogEmitter.EmitMetadata());
                }
            );

            // Index lowered implementations separately so export-name or location changes can reuse the lookup.
            IncrementalValueProvider<ImmutableDictionary<string, TemplateGeneration>> templatesByGenerationKey = generations.Collect().Select
            (
                static (templates, _) => templates.ToImmutableDictionary
                (
                    static template => template.GenerationKey!,
                    StringComparer.Ordinal
                )
            );

            // Emit the collected implementations and catalog members in one output pass.
            // Resolved declarations supply export names and fallback diagnostic locations even when
            // the corresponding lowered implementation comes from the cache.
            context.RegisterSourceOutput
            (
                declarations.Combine(templatesByGenerationKey).Combine(options),
                static (productionContext, input) => Generate(productionContext, input.Left.Left, input.Left.Right, input.Right)
            );
        }
    }
}
