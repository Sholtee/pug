/********************************************************************************
* ParserTests.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Composition;
    using Lexer;

    [TestFixture]
    internal sealed partial class ParserTests
    {
        #region Private
        private const string c_typeName = "$type";

        // These are the declared item types of Block.Nodes, FilterNode.Content and ElementNode.Attributes.
        // Register each for polymorphic serialization so snapshots include $type and derived properties.
        private static readonly HashSet<Type> s_polymorphicBaseTypes =
        [
            typeof(Node),
            typeof(TextBodyNode),
            typeof(ElementAttributeItem)
        ];
        private static readonly JsonSerializerOptions s_serializerOptions = CreateOptions();

        private sealed class CustomJsonConverter<T>(Action<Utf8JsonWriter, T, JsonSerializerOptions> write) : JsonConverter<T>
        {
            public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                throw new NotSupportedException();

            public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => write(writer, value, options);
        }

        private static CustomJsonConverter<TNode> CreateSyntaxNodeConverter<TNode>() where TNode : CSharpSyntaxNode => new
        (
            static (writer, value, _) => writer.WriteStringValue(value.ToFullString())
        );

        private static CustomJsonConverter<CSharpSyntax<TNode>> CreateSourceSyntaxConverter<TNode>() where TNode : CSharpSyntaxNode => new
        (
            static (writer, value, _) => writer.WriteStringValue(value.Syntax.ToFullString())
        );

        private static JsonSerializerOptions CreateOptions()
        {
            DefaultJsonTypeInfoResolver resolver = new();

            resolver.Modifiers.Add(static typeInfo =>
            {
                if (!s_polymorphicBaseTypes.Contains(typeInfo.Type))
                    return;

                typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
                {
                    TypeDiscriminatorPropertyName = c_typeName
                };

                foreach (Type derivedType in typeof(Node)
                    .Assembly
                    .GetTypes()
                    .Where(type => !type.IsAbstract && typeInfo.Type.IsAssignableFrom(type)))
                {
                    typeInfo.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(derivedType, derivedType.Name));
                }
            });

            return new JsonSerializerOptions
            {
                Converters =
                {
                    new CustomJsonConverter<Block>
                    (
                        static (writer, value, options) => JsonSerializer.Serialize(writer, value.Nodes, options)
                    ),
                    new CustomJsonConverter<SourceSpan>
                    (
                        static (writer, value, _) => writer.WriteStringValue
                        (
                            $"{value.Document?.Name}@{value.Start.Line}:{value.Start.Column}-{value.End.Line}:{value.End.Column}"
                        )
                    ),
                    new CustomJsonConverter<SourceDocument>
                    (
                        static (writer, value, _) => writer.WriteStringValue(value.Name)
                    ),
                    CreateSourceSyntaxConverter<ExpressionSyntax>(),
                    CreateSourceSyntaxConverter<ArgumentSyntax>(),
                    CreateSourceSyntaxConverter<ParameterSyntax>(),
                    new CustomJsonConverter<CSharpSyntax<StatementSyntax>>
                    (
                        static (writer, value, _) => writer.WriteStringValue(value.Syntax.ToString())
                    ),
                    CreateSyntaxNodeConverter<ArgumentListSyntax>(),
                    CreateSyntaxNodeConverter<NameSyntax>(),
                    CreateSyntaxNodeConverter<ParameterListSyntax>(),
                    CreateSyntaxNodeConverter<VariableDeclarationSyntax>()
                },
                TypeInfoResolver = resolver,
                WriteIndented = true
            };
        }

        private static JsonNode? CreateSnapshot(string pugFile)
        {
            DiagnosticBag diagnostics = new();
            ComposedTemplate composition = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference
                    (
                        new SourceDocument
                        (
                            Path.GetFileName(pugFile),
                            Path.GetFullPath(pugFile)
                        )
                    ),
                    diagnostics
                )
            );
            if (!Parser.TryParse(composition, diagnostics, out Document? document))
            {
                Assert.That(document, Is.Null);
                Assert.That(diagnostics.HasErrors, Is.True);
                return JsonSerializer.SerializeToNode
                (
                    diagnostics.Select
                    (
                        static diagnostic => new
                        {
                            diagnostic.Message,
                            Severity = diagnostic.Severity.ToString(),
                            Origin = diagnostic.Origin.ToString(),
                            diagnostic.Location,
                            diagnostic.Document
                        }
                    ),
                    s_serializerOptions
                );
            }

            Assert.That(document, Is.Not.Null);
            Assert.That(diagnostics.HasErrors, Is.False);
            return JsonSerializer.SerializeToNode(document, s_serializerOptions);
        }

        private static string Serialize(JsonNode? snapshot) => snapshot?.ToJsonString(s_serializerOptions) ?? "null";
        #endregion

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                foreach (string pugFile in Directory.GetFiles(Path.Combine(Environment.CurrentDirectory, "Parser", "PugFiles"), "*.pug").OrderBy(static file => file, StringComparer.Ordinal))
                {
                    yield return new TestCaseData(pugFile).SetName(nameof(TryParse_ShouldMatchSnapshot) + $"({Path.GetFileName(pugFile)})");
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void TryParse_ShouldMatchSnapshot(string pugFile)
        {
            JsonNode?
                actual = CreateSnapshot(pugFile),
                expected = JsonNode.Parse
                (
                    File.ReadAllText
                    (
                        Path.ChangeExtension(pugFile, ".json")
                    )
                );

            Assert.That
            (
                JsonNode.DeepEquals(actual, expected),
                Is.True,
                () => $"Actual snapshot:{Environment.NewLine}{Serialize(actual)}"
            );
        }
    }
}
