/********************************************************************************
* LoweringRequest.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    using Compilation;
    using Properties;

    /// <summary>
    /// Contains immutable caller-supplied inputs for one lowering operation.
    /// </summary>
    /// <param name="DataType">The template data type used by the generated render method.</param>
    /// <param name="GeneratedTypeName">The collision-resistant generated holder type name.</param>
    /// <param name="DataProperties">The public readable instance properties available to generated template code.</param>
    /// <param name="CodeGeneration">The code-generation options snapshot.</param>
    /// <param name="RequiresSerializableOutput">Whether the lowered tree must round-trip through generated C# text.</param>
    /// <param name="TemplatePath">The normalized logical template path, or <see langword="null"/> for an anonymous template.</param>
    internal sealed record LoweringRequest
    (
        TypeSyntax DataType,
        string GeneratedTypeName,
        IReadOnlyDictionary<string, TypeSyntax> DataProperties,
        CodeGenerationOptions CodeGeneration,
        bool RequiresSerializableOutput,
        string? TemplatePath
    );

    /// <summary>
    /// Creates lowering requests from reflection-backed types or Roslyn symbols.
    /// </summary>
    internal sealed class LoweringRequestFactory : SyntaxFactoryBase
    {
        #region Private
        private const string c_generatedTypePrefix = "Template_";

        [ExcludeFromCodeCoverage]
        private LoweringRequestFactory()
        {
        }

        private static string NormalizeDocumentName(string documentName) => documentName
            .Replace('\\', '/')
            // Prevent visually identical Unicode paths from producing different hashes
            // For example, é may be represented as:
            // - U+00E9 — one composed character
            // - U + 0065 U+0301 — e plus a combining accent
            .Normalize(NormalizationForm.FormC);

        private static string CreateDeterministicGeneratedTypeName(string documentName, TypeSyntax dataType)
        {
            const int c_hashByteCount = 16;

            byte[] input = Encoding.UTF8.GetBytes
            (
                string.Concat
                (
                    documentName,
                    "\0",
                    dataType.NormalizeWhitespace().ToFullString()
                )
            );

            using SHA256 algorithm = SHA256.Create();
            byte[] hash = algorithm.ComputeHash(input);
            char[] name = new char[c_generatedTypePrefix.Length + c_hashByteCount * 2];

            c_generatedTypePrefix.CopyTo(0, name, 0, c_generatedTypePrefix.Length);

            for (int sourceIndex = 0, targetIndex = c_generatedTypePrefix.Length; sourceIndex < c_hashByteCount; sourceIndex++)
            {
                name[targetIndex++] = GetHexValue(hash[sourceIndex] / c_hashByteCount);
                name[targetIndex++] = GetHexValue(hash[sourceIndex] % c_hashByteCount);
            }

            return new string(name);

            static char GetHexValue(int value) => (char) (value < 10 ? value + '0' : value - 10 + 'A');
        }

        private static string CreateRandomGeneratedTypeName() => string.Concat(c_generatedTypePrefix, Guid.NewGuid().ToString("N").ToUpperInvariant());
        #endregion

        /// <summary>
        /// Creates a runtime request for a reflection-backed data type and registers it for compilation.
        /// </summary>
        /// <param name="dataType">The reflection-backed template data type.</param>
        /// <param name="documentName">The machine-independent logical document name, or <see langword="null"/> for an anonymous template.</param>
        /// <param name="dependencyCollector">The collector for runtime compilation dependencies.</param>
        /// <param name="requiresSerializableOutput">Whether the lowered tree must round-trip through generated C# text.</param>
        /// <param name="codeGenerationOptions">The code-generation options, or <see langword="null"/> to use the defaults.</param>
        /// <remarks>
        /// A document with a non-empty logical name produces a deterministic generated type name. Otherwise a random name
        /// is created because anonymous runtime templates have no stable identity. The physical file path is not part of
        /// the identity because it may differ between machines.
        /// </remarks>
        public static LoweringRequest CreateForRuntime
        (
            Type dataType,
            string? documentName,
            DependencyCollector dependencyCollector,
            bool requiresSerializableOutput = false,
            CodeGenerationOptions? codeGenerationOptions = null
        )
        {
            TypeSyntax dataTypeSyntax = CreateType(dependencyCollector, dataType);
            string? templatePath = documentName is { Length: > 0 }
                ? NormalizeDocumentName(documentName)
                : null;

            return new LoweringRequest
            (
                dataTypeSyntax,
                templatePath is not null
                    ? CreateDeterministicGeneratedTypeName(templatePath, dataTypeSyntax)
                    : CreateRandomGeneratedTypeName(),
                CreateRuntimeDataProperties(dataType, dependencyCollector),
                codeGenerationOptions ?? CodeGenerationOptions.Default,
                requiresSerializableOutput,
                templatePath
            );

            static IReadOnlyDictionary<string, TypeSyntax> CreateRuntimeDataProperties(Type dataType, DependencyCollector dependencyCollector) => dataType
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(static property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length is 0)
                .GroupBy(static property => property.Name, StringComparer.Ordinal)
                .ToDictionary
                (
                    static group => group.Key,
                    group => CreateType(dependencyCollector, group.First().PropertyType),
                    StringComparer.Ordinal
                );
        }

        /// <summary>
        /// Creates a deterministic source-generation request.
        /// </summary>
        /// <param name="dataType">The semantic symbol of the template data type.</param>
        /// <param name="documentName">The machine-independent logical document name.</param>
        /// <param name="codeGenerationOptions">The code-generation options, or <see langword="null"/> to use the defaults.</param>
        /// <exception cref="ArgumentException"><paramref name="documentName"/> is empty or whitespace.</exception>
        public static LoweringRequest CreateForSourceGeneration(ITypeSymbol dataType, string documentName, CodeGenerationOptions? codeGenerationOptions = null)
        {
            if (string.IsNullOrWhiteSpace(documentName))
                throw new ArgumentException(Resources.LoweringRequest_MissingDocumentName, nameof(documentName));

            TypeSyntax dataTypeSyntax = ParseType(dataType);
            string templatePath = NormalizeDocumentName(documentName);

            return new LoweringRequest
            (
                dataTypeSyntax,
                CreateDeterministicGeneratedTypeName(templatePath, dataTypeSyntax),
                CreateSourceDataProperties(dataType),
                codeGenerationOptions ?? CodeGenerationOptions.Default,
                true,
                templatePath
            );

            static IReadOnlyDictionary<string, TypeSyntax> CreateSourceDataProperties(ITypeSymbol dataType)
            {
                Dictionary<string, TypeSyntax> result = new(StringComparer.Ordinal);

                if (dataType is not INamedTypeSymbol namedDataType)
                    return result;

                AddProperties(namedDataType);

                for (INamedTypeSymbol? baseType = namedDataType.BaseType; baseType is not null; baseType = baseType.BaseType)
                    AddProperties(baseType);

                if (namedDataType.TypeKind is TypeKind.Interface)
                    foreach (INamedTypeSymbol @interface in namedDataType.AllInterfaces)
                        AddProperties(@interface);

                return result;

                void AddProperties(INamedTypeSymbol type)
                {
                    foreach (IPropertySymbol property in type.GetMembers().OfType<IPropertySymbol>())
                    {
                        if (property is not { DeclaredAccessibility: Accessibility.Public, IsIndexer: false, IsStatic: false, GetMethod.DeclaredAccessibility: Accessibility.Public })
                            continue;

                        if (result.ContainsKey(property.Name))
                            continue;

                        result.Add
                        (
                            property.Name,
                            ParseType(property.Type)
                        );
                    }
                }
            }

            static TypeSyntax ParseType(ITypeSymbol type) => SyntaxFactory.ParseTypeName(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }
    }
}
