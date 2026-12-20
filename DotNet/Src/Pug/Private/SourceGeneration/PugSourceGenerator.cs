/********************************************************************************
* PugSourceGenerator.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis;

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

            // Roslyn compares hint names case-insensitively even though C# export names are case-sensitive.
            HashSet<string> hintNames = new(StringComparer.OrdinalIgnoreCase);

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

                // Aliases share a generated type, so only the first export should emit its implementation.
                string implementationHint = $"{template.Request.GeneratedTypeName}.g.cs";
                if (hintNames.Add(implementationHint))
                    context.AddSource(implementationHint, template.Implementation);

                // Both "Page" and "page" need catalog entries. Give the later export a distinct hint
                // without changing either C# member name.
                string exportHint = $"Pug.Templates.Export.{declaration.MemberName}.g.cs";
                if (!hintNames.Add(exportHint))
                    exportHint = $"Pug.Templates.Export.{declaration.MemberName}.{Fingerprint.Create(declaration.MemberName)}.g.cs";

                context.AddSource
                (
                    exportHint,
                    TemplateCatalogEmitter.Emit
                    (
                        declaration.MemberName,
                        template.Request.DataType,
                        template.Request.GeneratedTypeName
                    )
                );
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
        /// distinct generation keys + additional files + options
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
            IncrementalValueProvider<GeneratorOptions> options = GeneratorOptions.CreateProvider(context);

            IncrementalValueProvider<ImmutableArray<TemplateDeclaration>> declarations = TemplateDeclaration.CreateProvider(context, options);

            IncrementalValueProvider<ImmutableDictionary<string, TemplateGeneration>> generations = TemplateGeneration.CreateProvider(context, declarations, options);

            TemplateCatalogEmitter.RegisterMetadataOutput(context, generations);

            // Emit the collected implementations and catalog members in one output pass.
            // Resolved declarations supply export names and fallback diagnostic locations even when
            // the corresponding lowered implementation comes from the cache.
            context.RegisterSourceOutput
            (
                declarations.Combine(generations).Combine(options),
                static (productionContext, input) => Generate(productionContext, input.Left.Left, input.Left.Right, input.Right)
            );
        }
    }
}
