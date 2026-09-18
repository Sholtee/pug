/********************************************************************************
* PugSourceGenerator.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Pug.SourceGeneration
{
    using ASTLowerer;
    using Composition;
    using Exceptions;
    using Parser;
    using Properties;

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
        private static void Generate(SourceProductionContext context, ImmutableArray<TemplateDeclaration> declarations, ImmutableArray<AdditionalText> files, GeneratorOptions options)
        {
            if (declarations.IsEmpty)
                return;

            if (!options.IsValid)
            {
                ReportDiagnostic(options.ErrorDiagnostic);
                return;
            }

            AdditionalTemplateFiles sources = new(files, options.ProjectDirectory, context.CancellationToken);

            HashSet<string>
                memberNames = new(StringComparer.Ordinal),

                // Different export names may share a path and data type, so emit their implementation only once
                implementations = new(StringComparer.Ordinal);

            foreach (TemplateDeclaration declaration in declarations)
            {
                context.CancellationToken.ThrowIfCancellationRequested();

                if (!declaration.IsValid)
                {
                    ReportDiagnostic(declaration.ErrorDiagnostic);
                    continue;
                }

                if (!memberNames.Add(declaration.MemberName))
                {
                    CreateDiagnosticAndReport(GeneratorDiagnostics.DuplicateExport, declaration.Location, declaration.MemberName);
                    continue;
                }

                if (declaration.ResolvePath(options.ProjectDirectory) is not { } templatePath)
                {
                    CreateDiagnosticAndReport(GeneratorDiagnostics.InvalidDeclaration, declaration.Location, Resources.SourceGenerator_InvalidPath);
                    continue;
                }

                if (!sources.TryGet(templatePath, out AdditionalTemplateFile file) || file.Text is not { } source)
                {
                    CreateDiagnosticAndReport(GeneratorDiagnostics.MissingInput, declaration.Location, templatePath);
                    continue;
                }

                LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(declaration.DataType, templatePath, options);

                try
                {
                    if (!implementations.Contains(request.GeneratedTypeName))
                    {
                        using TextReader reader = new SourceTextReader(source);

                        ComposedTemplate template = TemplateComposer.Compose
                        (
                            reader,
                            sources.Open,
                            new SourceDocument(request.TemplatePath!, file.FullPath),
                            context.CancellationToken
                        );

                        CompilationUnitSyntax implementation = DocumentLowerer.Default.Lower
                        (
                            Parser.Parse(template, context.CancellationToken),
                            request,
                            dependencyCollector: null,
                            context.CancellationToken
                        );

                        AddSource($"{request.GeneratedTypeName}.g.cs", implementation);

                        // Mark the implementation generated after the code has been augmented
                        implementations.Add(request.GeneratedTypeName);
                    }

                    CompilationUnitSyntax catalog = TemplateCatalogEmitter.Emit(declaration.MemberName, request.DataType, request.GeneratedTypeName);

                    AddSource($"Pug.Templates.Export.{declaration.MemberName}.g.cs", catalog);
                }
                catch (SourceException exception)
                {
                    foreach (SourceDiagnostic diagnostic in exception.Diagnostics)
                        CreateDiagnosticAndReport
                        (
                            GeneratorDiagnostics.TemplateFailure,
                            sources.GetLocation(diagnostic, declaration.Location),
                            diagnostic.Message,
                            (DiagnosticSeverity) diagnostic.Severity
                        );
                }
            }

            if (implementations.Count > 0)
                AddSource("Pug.Templates.Metadata.g.cs", TemplateCatalogEmitter.EmitMetadata());

            void AddSource(string hintName, CompilationUnitSyntax unit) => context.AddSource
            (
                hintName,
                SourceText.From(unit.ToFullString(), Encoding.UTF8)
            );

            void ReportDiagnostic(Diagnostic diagnostic) => context.ReportDiagnostic(diagnostic);

            void CreateDiagnosticAndReport(DiagnosticDescriptor descriptor, Location? location, string message, DiagnosticSeverity severity = DiagnosticSeverity.Error) => ReportDiagnostic
            (
                Diagnostic.Create(descriptor, location, severity, null, null, message)
            );
        }
        #endregion

        /// <summary>
        /// Registers declaration discovery, additional-file inputs, configuration, and source emission.
        /// </summary>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            IncrementalValuesProvider<TemplateDeclaration> declarations = TemplateDeclaration.ReadAll(context);

            IncrementalValuesProvider<AdditionalText> files = context.AdditionalTextsProvider;

            IncrementalValueProvider<GeneratorOptions> options = GeneratorOptions.ReadAll(context);

            context.RegisterSourceOutput
            (
                declarations.Collect().Combine(files.Collect()).Combine(options),
                static (productionContext, input) => Generate(productionContext, input.Left.Left, input.Left.Right, input.Right)
            );
        }
    }
}
