/********************************************************************************
* PugSourceGenerator.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Pug.SourceGeneration
{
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
        private static Diagnostic WithFallbackLocation(Diagnostic diagnostic, Location fallback) => Diagnostic.Create
                (
                    diagnostic.Id,
                    diagnostic.Descriptor.Category,
                    diagnostic.GetMessage(),
                    diagnostic.Severity,
                    diagnostic.DefaultSeverity,
                    diagnostic.Descriptor.IsEnabledByDefault,
                    diagnostic.WarningLevel,
                    diagnostic.IsSuppressed,
                    diagnostic.Descriptor.Title,
                    diagnostic.Descriptor.Description,
                    diagnostic.Descriptor.HelpLinkUri,
                    fallback,
                    diagnostic.AdditionalLocations,
                    diagnostic.Descriptor.CustomTags,
                    diagnostic.Properties
                );

        private static void Generate(SourceProductionContext context, ImmutableArray<TemplateDeclaration> declarations, ImmutableArray<TemplateGeneration> templates, GeneratorOptions options)
        {
            if (declarations.IsEmpty)
                return;

            ReportDiagnostics(options.Diagnostics);

            if (!options.IsValid)
                return;

            Dictionary<string, TemplateGeneration> templatesByFingerprint = templates.ToDictionary
            (
                static template => template.DeclarationFingerprint!,
                StringComparer.Ordinal
            );

            // Different export names may share a path and data type, so emit their implementation only once.
            HashSet<string> implementations = new(StringComparer.Ordinal);

            foreach (TemplateDeclaration declaration in declarations)
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                ReportDiagnostics(declaration.Diagnostics);

                if (!declaration.IsValid)
                    continue;

                TemplateGeneration template = templatesByFingerprint[declaration.Fingerprint];

                ReportDiagnostics(template.Diagnostics, declaration.Location);

                if (!template.IsLowered)
                    continue;

                if (implementations.Add(template.Request.GeneratedTypeName))
                    AddSource($"{template.Request.GeneratedTypeName}.g.cs", template.Implementation);

                CompilationUnitSyntax catalog = TemplateCatalogEmitter.Emit
                (
                    declaration.MemberName,
                    template.Request.DataType,
                    template.Request.GeneratedTypeName
                );

                AddSource($"Pug.Templates.Export.{declaration.MemberName}.g.cs", catalog);
            }

            if (implementations.Count > 0)
                AddSource("Pug.Templates.Metadata.g.cs", TemplateCatalogEmitter.EmitMetadata());

            void AddSource(string hintName, CompilationUnitSyntax unit) => context.AddSource
            (
                hintName,
                SourceText.From(unit.ToFullString(), Encoding.UTF8)
            );

            void ReportDiagnostics(IEnumerable<Diagnostic>? diagnostics, Location? fallback = null)
            {
                if (diagnostics is null)
                    return;

                foreach (Diagnostic diagnostic in diagnostics)
                    context.ReportDiagnostic
                    (
                        diagnostic.Location == Location.None && fallback is not null
                            ? WithFallbackLocation(diagnostic, fallback)
                            : diagnostic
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

            // Collect the implementations for one output pass and a single metadata fragment.
            // Resolved declarations supply export names and fallback diagnostic locations even when
            // the corresponding lowered implementation comes from the cache.
            context.RegisterSourceOutput
            (
                declarations.Combine(generations.Collect()).Combine(options),
                static (productionContext, input) => Generate(productionContext, input.Left.Left, input.Left.Right, input.Right)
            );
        }
    }
}
