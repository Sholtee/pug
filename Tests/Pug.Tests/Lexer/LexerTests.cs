/********************************************************************************
* LexerTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Nodes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;

    [TestFixture]
    internal sealed class LexerTests
    {
        #region Private
        private const string c_typeName = "$type";

        private static readonly JsonSerializerOptions s_serializerOptions = CreateOptions();

        private sealed class SyntaxNodeConverter<TNode> : JsonConverter<TNode> where TNode : CSharpSyntaxNode
        {
            public override TNode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                throw new NotSupportedException();

            public override void Write(Utf8JsonWriter writer, TNode value, JsonSerializerOptions options) =>
                writer.WriteStringValue(value.ToFullString());
        }

        private sealed class CSharpSyntaxConverter<TNode>(bool includeFullText) : JsonConverter<CSharpSyntax<TNode>> where TNode : CSharpSyntaxNode
        {
            public override CSharpSyntax<TNode> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                throw new NotSupportedException();

            public override void Write(Utf8JsonWriter writer, CSharpSyntax<TNode> value, JsonSerializerOptions options)
            {
                if (ReferenceEquals(value, CSharpSyntax.Empty))
                    writer.WriteNullValue();
                else
                    writer.WriteStringValue(includeFullText ? value.Syntax.ToFullString() : value.Syntax.ToString());
            }
        }

        private sealed class SyntaxListConverter<TNode> : JsonConverter<SyntaxList<TNode>> where TNode : CSharpSyntaxNode
        {
            public override SyntaxList<TNode> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                throw new NotSupportedException();

            public override void Write(Utf8JsonWriter writer, SyntaxList<TNode> value, JsonSerializerOptions options)
            {
                writer.WriteStartArray();

                foreach (TNode node in value)
                    writer.WriteStringValue(node.ToString());

                writer.WriteEndArray();
            }
        }

        private static JsonSerializerOptions CreateOptions()
        {
            DefaultJsonTypeInfoResolver resolver = new();

            resolver.Modifiers.Add(typeInfo =>
            {
                if (typeof(Token).IsAssignableFrom(typeInfo.Type))
                {
                    JsonPropertyInfo sourceSpan = typeInfo.Properties.Single(static property => property.Name == nameof(Token.SourceSpan));
                    typeInfo.Properties.Remove(sourceSpan);

                    JsonPropertyInfo start = typeInfo.CreateJsonPropertyInfo(typeof(SourceLocation), nameof(SourceSpan.Start));
                    start.Get = static instance => ((Token) instance).SourceSpan.Start;
                    typeInfo.Properties.Add(start);

                    JsonPropertyInfo end = typeInfo.CreateJsonPropertyInfo(typeof(SourceLocation), nameof(SourceSpan.End));
                    end.Get = static instance => ((Token) instance).SourceSpan.End;
                    typeInfo.Properties.Add(end);
                }

                if (typeInfo.Type != typeof(Token))
                    return;

                typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
                {
                    TypeDiscriminatorPropertyName = c_typeName
                };

                foreach (Type derivedType in typeof(Token)
                    .Assembly
                    .GetTypes()
                    .Where(static type => !type.IsAbstract && typeof(Token).IsAssignableFrom(type)))
                {
                    typeInfo.PolymorphismOptions.DerivedTypes.Add
                    (
                        new JsonDerivedType
                        (
                            derivedType,
                            derivedType.FullName!
                        )
                    );
                }
            });

            return new JsonSerializerOptions
            {
                Converters =
                {
                    new CSharpSyntaxConverter<ExpressionSyntax>(includeFullText: true),
                    new CSharpSyntaxConverter<StatementSyntax>(includeFullText: false),
                    new SyntaxNodeConverter<ArgumentListSyntax>(),
                    new SyntaxNodeConverter<ExpressionSyntax>(),
                    new SyntaxNodeConverter<NameSyntax>(),
                    new SyntaxNodeConverter<ParameterListSyntax>(),
                    new SyntaxNodeConverter<VariableDeclarationSyntax>(),
                    new SyntaxListConverter<StatementSyntax>()
                },
                TypeInfoResolver = resolver,
                WriteIndented = true
            };
        }

        private static JsonNode? CreateSnapshot(string pugFile)
        {
            using TextReader reader = new StreamReader(pugFile);

            using SourceReader source = new(reader);
            List<Token> tokens;

            try
            {
                tokens = Lexer.Tokenize(source).ToList();
            }
#pragma warning disable CA1031
            catch (Exception e)
#pragma warning restore CA1031
            {
                JsonObject jsonObject = new()
                {
                    [c_typeName] = e.GetType().FullName,
                    [nameof(Exception.Message)] = e.Message,
                };

                if (e is SourceException sourceException)
                {
                    jsonObject[nameof(Exception.Message)] = sourceException.Diagnostics[0].Message;
                    jsonObject[nameof(SourceDiagnostic.Location)] = JsonSerializer.SerializeToNode(sourceException.Diagnostics[0].Location, s_serializerOptions);
                }

                return jsonObject;
            }

            return JsonSerializer.SerializeToNode(tokens, s_serializerOptions);
        }
        #endregion

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                foreach (string pugFile in Directory.GetFiles(Path.Combine(Environment.CurrentDirectory, "Lexer", "PugFiles"), "*.pug"))
                    yield return new TestCaseData(pugFile).SetName(nameof(Tokenize) + $"({Path.GetFileName(pugFile)})");
            }
        }

        [Test]
        public static void Tokenize_CanceledTokenShouldStopTokenization()
        {
            CancellationToken cancellationToken = new(canceled: true);
            using SourceReader source = new(new StringReader("p Text"));

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => Lexer.Tokenize(source, cancellationToken: cancellationToken).ToArray()
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [TestCaseSource(nameof(Cases))]
        public void Tokenize(string pugFile)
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
                () => $"Actual snapshot:{Environment.NewLine}{actual?.ToJsonString(s_serializerOptions)}"
            );
        }
    }
}
