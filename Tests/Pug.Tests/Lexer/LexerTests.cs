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
            DiagnosticBag diagnostics = new();
            List<Token> tokens = Lexer.Tokenize(source, diagnostics).ToList();

            if (diagnostics.HasErrors)
            {
                SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();

                return new JsonObject
                {
                    [nameof(SourceDiagnostic.Severity)] = diagnostic.Severity.ToString(),
                    [nameof(SourceDiagnostic.Message)] = diagnostic.Message,
                    [nameof(SourceDiagnostic.Location)] = JsonSerializer.SerializeToNode(diagnostic.Location, s_serializerOptions)
                };
            }

            return JsonSerializer.SerializeToNode(tokens, s_serializerOptions);
        }
        #endregion

        [TestCase("")]
        [TestCase("p Valid")]
        [TestCase("using System.Text\np Valid")]
        public static void Tokenize_ValidSourceShouldComplete(string input)
        {
            using SourceReader source = new(new StringReader(input));
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.HasErrors, Is.False);
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldReportErrorsDuringEnumeration()
        {
            using SourceReader source = new(new StringReader("?"));
            DiagnosticBag diagnostics = new();

            IEnumerable<Token> tokens = Lexer.Tokenize(source, diagnostics);

            Assert.That(diagnostics.Count, Is.Zero);
            Assert.That(tokens.ToArray(), Is.Empty);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
        }

        [Test]
        public static void Tokenize_NoMatchingRuleShouldReportExpectedTokensAtTheSourceLocation()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("?"), document);
            DiagnosticBag diagnostics = new();
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);

            Token[] tokens = Lexer.Tokenize(source, mode, diagnostics).ToArray();
            SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens, Is.Empty);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Properties.Resources.Culture, Properties.Resources.Token_Expected, nameof(IdToken))));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        [Test]
        public static void Tokenize_RuleErrorShouldPreserveEarlierTokensAndStopWithoutEndOfSource()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("p Valid\nif\np Unreachable"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Select(static token => token.GetType()), Is.EqualTo(new[] { typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(NewlineToken) }));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostic.Message, Is.EqualTo(Properties.Resources.ValueToken_InvalidExpression));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        [TestCase(SourceDiagnosticSeverity.Warning)]
        [TestCase(SourceDiagnosticSeverity.Error)]
        public static void Tokenize_ExistingDiagnosticsShouldNotPreventSuccessfulTokenization(SourceDiagnosticSeverity severity)
        {
            using SourceReader source = new(new StringReader("p Valid"));
            SourceDiagnostic existing = new("Earlier diagnostic", severity);
            DiagnosticBag diagnostics = new();
            diagnostics.Add(existing);

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                    Assert.That(diagnostics.ToReadOnlyList(), Is.EqualTo(new[] { existing }));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldAppendErrorsWithoutReplacingExistingDiagnostics()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("if"), document);
            SourceDiagnostic existing = new("Earlier diagnostic", SourceDiagnosticSeverity.Warning);
            DiagnosticBag diagnostics = new();
            diagnostics.Add(existing);

            Assert.That(Lexer.Tokenize(source, diagnostics).ToArray(), Is.Empty);

            IReadOnlyList<SourceDiagnostic> reported = diagnostics.ToReadOnlyList();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reported, Has.Count.EqualTo(2));
                    Assert.That(reported[0], Is.SameAs(existing));
                    Assert.That(reported[1].Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(reported[1].Document, Is.SameAs(document));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Tokenize_CancellationDuringEnumerationShouldNotReportSourceErrors()
        {
            using CancellationTokenSource cancellation = new();
            using SourceReader source = new(new StringReader("p Valid"));

            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, diagnostics, cancellationToken: cancellation.Token).GetEnumerator();

            Assert.That(tokens.MoveNext(), Is.True);
            cancellation.Cancel();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => tokens.MoveNext())!;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
                    Assert.That(diagnostics.Count, Is.Zero);
                }
            );
        }

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                foreach (string pugFile in Directory.GetFiles(Path.Combine(Environment.CurrentDirectory, "Lexer", "PugFiles"), "*.pug"))
                    yield return new TestCaseData(pugFile).SetName(nameof(Tokenize) + $"({Path.GetFileName(pugFile)})");
            }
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
