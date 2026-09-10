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
    using Composition;
    using Exceptions;
    using Lexer;

    [TestFixture]
    internal sealed class ParserTests
    {
        #region Private
        private const string c_typeName = "$type";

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

        private static CustomJsonConverter<SyntaxList<TNode>> CreateSyntaxListConverter<TNode>() where TNode : CSharpSyntaxNode => new
        (
            static (writer, value, _) =>
            {
                writer.WriteStartArray();

                foreach (TNode node in value)
                    writer.WriteStringValue(node.ToString());

                writer.WriteEndArray();
            }
        );

        private static JsonSerializerOptions CreateOptions()
        {
            DefaultJsonTypeInfoResolver resolver = new();

            resolver.Modifiers.Add(typeInfo =>
            {
                if (typeInfo.Type != typeof(Node) && typeInfo.Type != typeof(ElementAttributeItem))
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
                    new CustomJsonConverter<CSharpSyntax<ExpressionSyntax>>
                    (
                        static (writer, value, _) => writer.WriteStringValue(value.Syntax.ToFullString())
                    ),
                    new CustomJsonConverter<CSharpSyntax<StatementSyntax>>
                    (
                        static (writer, value, _) => writer.WriteStringValue(value.Syntax.ToString())
                    ),
                    CreateSyntaxNodeConverter<ArgumentListSyntax>(),
                    CreateSyntaxNodeConverter<ExpressionSyntax>(),
                    CreateSyntaxNodeConverter<NameSyntax>(),
                    CreateSyntaxNodeConverter<ParameterListSyntax>(),
                    CreateSyntaxNodeConverter<VariableDeclarationSyntax>(),
                    CreateSyntaxListConverter<StatementSyntax>()
                },
                TypeInfoResolver = resolver,
                WriteIndented = true
            };
        }

        private static JsonNode? CreateSnapshot(string pugFile)
        {
            try
            {
                ComposedTemplate template = TemplateComposer.Compose(pugFile);
                return JsonSerializer.SerializeToNode(new Parser(template).Parse(), s_serializerOptions);
            }
#pragma warning disable CA1031
            catch (Exception exception)
#pragma warning restore CA1031
            {
                JsonObject result = new()
                {
                    [c_typeName] = exception.GetType().FullName,
                    [nameof(Exception.Message)] = exception.Message
                };

                if (exception is SourceException sourceException)
                {
                    SourceDiagnostic diagnostic = sourceException.Diagnostics[0];
                    result[nameof(Exception.Message)] = diagnostic.Message;
                    result[nameof(SourceDiagnostic.Location)] = JsonSerializer.SerializeToNode(diagnostic.Location, s_serializerOptions);
                    result[nameof(SourceDiagnostic.Document)] = JsonSerializer.SerializeToNode(diagnostic.Document, s_serializerOptions);
                }

                return result;
            }
        }

        private static string Serialize(JsonNode? snapshot) => snapshot?.ToJsonString(s_serializerOptions) ?? "null";
        #endregion

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                foreach (string pugFile in Directory.GetFiles(Path.Combine(Environment.CurrentDirectory, "Parser", "PugFiles"), "*.pug").OrderBy(static file => file, StringComparer.Ordinal))
                {
                    yield return new TestCaseData(pugFile).SetName(nameof(Parse) + $"({Path.GetFileName(pugFile)})");
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void Parse(string pugFile)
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
