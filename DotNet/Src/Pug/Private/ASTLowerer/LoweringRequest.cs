/********************************************************************************
* LoweringRequest.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
    /// Controls how the lowerer emits the generated render method and its syntax tree.
    /// </summary>
    [Flags]
    internal enum LoweringFlags : byte
    {
        None = 0,

        /// <summary>
        /// The lowered tree must round-trip through generated C# text.
        /// </summary>
        RequiresSerializableOutput = 1 << 0,

        /// <summary>
        /// The render method must be private so its signature can use a non-public model type.
        /// </summary>
        PrivateRenderMethod = 1 << 1
    }

    /// <summary>
    /// Contains immutable caller-supplied inputs for one lowering operation.
    /// </summary>
    /// <param name="DataType">The template data type used by the generated render method.</param>
    /// <param name="GeneratedTypeName">The collision-resistant generated holder type name.</param>
    /// <param name="DataProperties">The public readable instance properties exposed by name to the template.</param>
    /// <param name="CodeGeneration">The code-generation options snapshot.</param>
    /// <param name="LanguageVersion">The effective C# language version of the target compilation.</param>
    /// <param name="TemplatePath">The normalized logical template path, or <see langword="null"/> for an anonymous template.</param>
    /// <param name="Flags">The output requirements for this lowering operation.</param>
    internal sealed record LoweringRequest
    (
        TypeSyntax DataType,
        string GeneratedTypeName,
        IReadOnlyDictionary<string, DataProperty> DataProperties,
        CodeGenerationOptions CodeGeneration,
        LanguageVersion LanguageVersion,
        string? TemplatePath,
        LoweringFlags Flags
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

            Dictionary<string, DataProperty> dataProperties = new(StringComparer.Ordinal);

            bool hasDynamicProperties = false;

            // Reflection can omit a base property hidden by one with a non-public getter.
            // Filter each declaration before letting it claim a name.
            foreach (Type declaringType in dataType.GetModelTypes())
            {
                TypeSyntax? receiverSyntax = null;

                foreach (PropertyInfo property in declaringType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if
                    (
                        property.GetGetMethod() is null ||
                        property.GetIndexParameters().Length != 0 ||
                        dataProperties.ContainsKey(property.Name)
                    )
                        continue;

                    hasDynamicProperties = hasDynamicProperties || property.IsDefined
                    (
                        typeof(DynamicAttribute),
                        inherit: false
                    );

                    // A public field can hide an inherited getter even with normal accessibility checks.
                    // With IgnoreAccessibility enabled, private members can hide it too. Cast to the
                    // declaring type in both modes so C# binds the selected property.
                    if (declaringType != dataType)
                        receiverSyntax ??= CreateType(dependencyCollector, declaringType);

                    // Reflection wraps ref and ref readonly returns in T&. Only the element type belongs in the value syntax.
                    Type propertyType = property.PropertyType;

                    dataProperties.Add
                    (
                        property.Name,
                        new DataProperty
                        (
                            CreateType
                            (
                                null,
                                propertyType.IsByRef ? propertyType.GetElementType() : propertyType
                            ),
                            receiverSyntax,
                            DataPropertyFlags.For(property)
                        )
                    );
                }
            }

            if (hasDynamicProperties)
            {
                dependencyCollector.AddType(typeof(Binder));
                dependencyCollector.AddType(typeof(DynamicAttribute));
            }

            TypeSyntax dataTypeSyntax = CreateType(dependencyCollector, dataType);

            LoweringFlags flags = requiresSerializableOutput ? LoweringFlags.RequiresSerializableOutput : LoweringFlags.None;
            if (ignoreAccessibility && !dataType.IsVisible)
                flags |= LoweringFlags.PrivateRenderMethod;

            return new LoweringRequest
            (
                dataTypeSyntax,
                templatePath is not null
                    ? CreateDeterministicGeneratedTypeName(templatePath, dataTypeSyntax)
                    : CreateRandomGeneratedTypeName(),
                dataProperties,
                codeGenerationOptions ?? CodeGenerationOptions.Default,
                languageVersion ?? CompilationOptions.Default.ParsedLanguageVersion,
                templatePath,
                flags
            );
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

            TypeSyntax dataTypeSyntax = SyntaxFactory.ParseTypeName
            (
                dataType.ToFullyQualifiedName()
            );

            return new LoweringRequest
            (
                dataTypeSyntax,
                CreateDeterministicGeneratedTypeName(templatePath, dataTypeSyntax),
                dataType.GetProperties().ToDictionary
                (
                    static property => property.Name,
                    property => new DataProperty
                    (
                        SyntaxFactory.ParseTypeName
                        (
                            property.Type.ToFullyQualifiedName()
                        ),
                        dataType.GetPropertyReceiverType(property) is not { } receiverType ? null : SyntaxFactory.ParseTypeName
                        (
                            receiverType.ToFullyQualifiedName()
                        ),
                        DataPropertyFlags.For(property)
                    ),
                    StringComparer.Ordinal
                ),
                codeGenerationOptions ?? CodeGenerationOptions.Default,
                languageVersion ?? CompilationOptions.Default.ParsedLanguageVersion,
                templatePath,
                LoweringFlags.RequiresSerializableOutput
            );
        }
    }
}
