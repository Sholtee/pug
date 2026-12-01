/********************************************************************************
* LoweringRequest.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using Binder = Microsoft.CSharp.RuntimeBinder.Binder;

namespace Pug.ASTLowerer
{
    using CodeAnalysis;
    using Compilation;
    using Properties;

    using static CodeAnalysis.SyntaxFactoryHelpers;

    /// <summary>
    /// Contains immutable caller-supplied inputs for one lowering operation.
    /// </summary>
    /// <param name="DataType">The template data type used by the generated render method.</param>
    /// <param name="GeneratedTypeName">The collision-resistant generated holder type name.</param>
    /// <param name="DataProperties">The public readable instance properties, with optional receiver cast types and property types.</param>
    /// <param name="CodeGeneration">The code-generation options snapshot.</param>
    /// <param name="RequiresSerializableOutput">Whether the lowered tree must round-trip through generated C# text.</param>
    /// <param name="LanguageVersion">The effective C# language version of the target compilation.</param>
    /// <param name="TemplatePath">The normalized logical template path, or <see langword="null"/> for an anonymous template.</param>
    internal sealed record LoweringRequest
    (
        TypeSyntax DataType,
        string GeneratedTypeName,
        IReadOnlyDictionary<string, (TypeSyntax? ReceiverType, TypeSyntax PropertyType)> DataProperties,
        CodeGenerationOptions CodeGeneration,
        bool RequiresSerializableOutput,
        LanguageVersion LanguageVersion,
        string? TemplatePath
    )
    {
        #region Private
        private const string c_generatedTypePrefix = "Template_";

        private static string? NormalizeTemplatePath(string? templatePath) => string.IsNullOrWhiteSpace(templatePath) ? null : templatePath!
            .Replace('\\', '/')
            // Prevent visually identical Unicode paths from producing different hashes
            // For example, é may be represented as:
            // - U+00E9 — one composed character
            // - U + 0065 U+0301 — e plus a combining accent
            .Normalize(NormalizationForm.FormC);

        // The generated name identifies a template/model pair and stays stable when model properties change
        private static string CreateDeterministicGeneratedTypeName(string templatePath, TypeSyntax dataType) => string.Concat
        (
            c_generatedTypePrefix,
            Fingerprint.Create
            (
                templatePath,
                dataType.NormalizeWhitespace().ToFullString()
            )
        );

        private static string CreateRandomGeneratedTypeName() => string.Concat
        (
            c_generatedTypePrefix,
            Guid.NewGuid().ToString("N").ToUpperInvariant()
        );
        #endregion

        /// <summary>
        /// Gets whether the runtime render method needs a private signature for a non-public model type.
        /// </summary>
        public bool PrivateRenderMethod { get; private init; }

        /// <summary>
        /// Creates a runtime request for a reflection-backed data type and registers it for compilation.
        /// </summary>
        /// <param name="dataType">The reflection-backed template data type.</param>
        /// <param name="templatePath">The machine-independent logical template path, or <see langword="null"/> for an anonymous template.</param>
        /// <param name="dependencyCollector">The collector for runtime compilation dependencies.</param>
        /// <param name="requiresSerializableOutput">Whether the lowered tree must round-trip through generated C# text.</param>
        /// <param name="codeGenerationOptions">The code-generation options, or <see langword="null"/> to use the defaults.</param>
        /// <param name="ignoreAccessibility">Whether runtime compilation bypasses normal accessibility checks.</param>
        /// <param name="languageVersion">The effective C# language version, or <see langword="null"/> to use the compiler default.</param>
        /// <remarks>
        /// A template with a non-empty logical path produces a deterministic generated type name. Otherwise a random name
        /// is created because anonymous runtime templates have no stable identity. The physical file path is not part of
        /// the identity because it may differ between machines.
        /// </remarks>
        public static LoweringRequest CreateForRuntime
        (
            Type dataType,
            string? templatePath,
            DependencyCollector dependencyCollector,
            bool requiresSerializableOutput = false,
            CodeGenerationOptions? codeGenerationOptions = null,
            bool ignoreAccessibility = false,
            LanguageVersion? languageVersion = null
        )
        {
            templatePath = NormalizeTemplatePath(templatePath);

            Dictionary<string, (TypeSyntax? ReceiverType, TypeSyntax PropertyType)> dataProperties = new(StringComparer.Ordinal);

            bool hasDynamicProperties = false;

            foreach (PropertyInfo property in dataType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if
                (
                    property.GetMethod is not { IsPublic: true } ||
                    property.GetIndexParameters().Length != 0 ||
                    dataProperties.ContainsKey(property.Name)
                )
                    continue;

                bool isDynamic = property.PropertyType == typeof(object) && property.GetCustomAttribute<DynamicAttribute>() is { TransformFlags: [true] };
                hasDynamicProperties |= isDynamic;

                TypeSyntax
                    propertyType = isDynamic
                        // Roslyn has no predefined type syntax for dynamic, so use an identifier name.
                        ? SyntaxFactory.IdentifierName("dynamic")
                        : CreateType(dependencyCollector, property.PropertyType),

                    receiverType = ignoreAccessibility && property.DeclaringType is { } declaringType && declaringType != dataType
                        // With accessibility checks bypassed, Model.Caption can bind to a private member even though
                        // reflection selected the inherited public property. For example:
                        //
                        // class BaseModel { public string Caption => "Public"; }
                        // class Model : BaseModel { private new int Caption => 42; }
                        //
                        // Cast the receiver so the template local still reads the public property:
                        //
                        // string Caption = ((BaseModel)request.Model).Caption;
                        ? CreateType(dependencyCollector, declaringType)
                        : null!;

                dataProperties.Add(property.Name, (receiverType, propertyType));
            }

            if (hasDynamicProperties)
            {
                dependencyCollector.AddType(typeof(Binder));
                dependencyCollector.AddType(typeof(DynamicAttribute));
            }

            TypeSyntax dataTypeSyntax = CreateType(dependencyCollector, dataType);

            return new LoweringRequest
            (
                dataTypeSyntax,
                templatePath is not null
                    ? CreateDeterministicGeneratedTypeName(templatePath, dataTypeSyntax)
                    : CreateRandomGeneratedTypeName(),
                dataProperties,
                codeGenerationOptions ?? CodeGenerationOptions.Default,
                requiresSerializableOutput,
                languageVersion ?? CompilationOptions.Default.ParsedLanguageVersion,
                templatePath
            )
            {
                PrivateRenderMethod = ignoreAccessibility && !dataType.IsVisible
            };
        }

        /// <summary>
        /// Creates a deterministic source-generation request.
        /// </summary>
        /// <param name="dataType">The semantic symbol of the template data type.</param>
        /// <param name="templatePath">The project-relative logical template path.</param>
        /// <param name="codeGenerationOptions">The code-generation options, or <see langword="null"/> to use the defaults.</param>
        /// <param name="languageVersion">The effective C# language version, or <see langword="null"/> to use the compiler default.</param>
        /// <exception cref="ArgumentException"><paramref name="templatePath"/> is empty or whitespace.</exception>
        public static LoweringRequest CreateForSourceGeneration(ITypeSymbol dataType, string templatePath, CodeGenerationOptions? codeGenerationOptions = null, LanguageVersion? languageVersion = null)
        {
            templatePath = NormalizeTemplatePath(templatePath) ?? throw new ArgumentException(Resources.LoweringRequest_MissingTemplatePath, nameof(templatePath));

            TypeSyntax dataTypeSyntax = ParseType(dataType);

            return new LoweringRequest
            (
                dataTypeSyntax,
                CreateDeterministicGeneratedTypeName(templatePath, dataTypeSyntax),
                dataType.GetProperties().ToDictionary
                (
                    static property => property.Name,
                    static property => ((TypeSyntax?) null, ParseType(property.Type)),
                    StringComparer.Ordinal
                ),
                codeGenerationOptions ?? CodeGenerationOptions.Default,
                true,
                languageVersion ?? CompilationOptions.Default.ParsedLanguageVersion,
                templatePath
            );

            static TypeSyntax ParseType(ITypeSymbol type) => SyntaxFactory.ParseTypeName(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }
    }
}
