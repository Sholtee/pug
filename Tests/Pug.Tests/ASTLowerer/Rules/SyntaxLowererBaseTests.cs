/********************************************************************************
* SyntaxLowererBaseTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Parser;
    using Properties;

    [TestFixture]
    internal sealed class SyntaxLowererBaseTests
    {
        #region Private
        private sealed class Nested;

        private sealed class GrandParent<T>
        {
            internal sealed class Parent<TValue>
            {
                internal sealed class Child;
            }
        }

        private LoweringContext _context = null!;

        private static string Normalize(SyntaxNode node) => node.NormalizeWhitespace(eol: Environment.NewLine).ToFullString();
        #endregion

        public static IEnumerable<object[]> CreateTypeTestCases
        {
            get
            {
                yield return [typeof(void), "void"];
                yield return [typeof(object), "global::System.Object"];
                yield return [typeof(IList), "global::System.Collections.IList"];
                yield return [typeof(object[]), "global::System.Object[]"];
                yield return [typeof(object[,]), "global::System.Object[, ]"];
                yield return [typeof(List<>), "global::System.Collections.Generic.List<T>"];
                yield return [typeof(List<int>), "global::System.Collections.Generic.List<global::System.Int32>"];
                yield return [typeof(Dictionary<string, int>), "global::System.Collections.Generic.Dictionary<global::System.String, global::System.Int32>"];
                yield return [typeof(Nested), "global::Pug.ASTLowerer.Tests.SyntaxLowererBaseTests.Nested"];
                yield return [typeof(GrandParent<>.Parent<>.Child), "global::Pug.ASTLowerer.Tests.SyntaxLowererBaseTests.GrandParent<T>.Parent<TValue>.Child"];
                yield return [typeof(GrandParent<int>.Parent<string>.Child), "global::Pug.ASTLowerer.Tests.SyntaxLowererBaseTests.GrandParent<global::System.Int32>.Parent<global::System.String>.Child"];
            }
        }

        [SetUp]
        public void Setup() => _context = new LoweringContext
        (
            new LoweringRuleSet(),
            LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.Data, "Views/Data.pug"),
            DependencyCollector.CreateDefault(),
            DocumentMode.NonTerse
        );

        [TestCaseSource(nameof(CreateTypeTestCases))]
        public void CreateType_ShouldCreateEquivalentSyntax(Type type, string expected) =>
            Assert.That(Normalize(SyntaxLowererBase.CreateType(_context, type)), Is.EqualTo(expected));

        [Test]
        public void CreateType_ShouldSpecializeGenericType()
        {
            TypeSyntax actual = SyntaxLowererBase.CreateType
            (
                _context,
                typeof(KeyValuePair<,>),
                ParseTypeName("int"),
                IdentifierName("PageData")
            );

            Assert.That(Normalize(actual), Is.EqualTo("global::System.Collections.Generic.KeyValuePair<int, PageData>"));
        }

        [Test]
        public void CreateType_ShouldRegisterDeclaringAssembly()
        {
            SyntaxLowererBase.CreateType(_context, typeof(Nested));

            Assert.That(_context.DependencyCollector!.References.Select(static reference => reference.Display), Does.Contain(typeof(Nested).Assembly.Location).IgnoreCase);
        }

        [Test]
        public void CreateType_ShouldRegisterType()
        {
            SyntaxLowererBase.CreateType(_context, typeof(Nested));

            Assert.That(_context.DependencyCollector!.Types, Does.Contain(typeof(Nested)));
        }

        [Test]
        public void CreateType_ShouldNotRequireDependencyCollector()
        {
            LoweringContext context = new
            (
                new LoweringRuleSet(),
                LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.Data, "Views/Data.pug"),
                null,
                DocumentMode.NonTerse
            );

            Assert.That(Normalize(SyntaxLowererBase.CreateType(context, typeof(Nested))), Is.EqualTo("global::Pug.ASTLowerer.Tests.SyntaxLowererBaseTests.Nested"));
        }

        [Test]
        public void Qualify_NameSegmentsShouldCreateQualifiedName()
        {
            NameSyntax actual = SyntaxFactoryBase.Qualify
            (
                IdentifierName("System"),
                IdentifierName("Collections"),
                IdentifierName("Generic")
            );

            Assert.That(Normalize(actual), Is.EqualTo("System.Collections.Generic"));
        }

        [TestCase(null, "null")]
        [TestCase(1986, "1986")]
        [TestCase(1986.1, "1986.1")]
        [TestCase(true, "true")]
        [TestCase(false, "false")]
        [TestCase("pug", "\"pug\"")]
        [TestCase(BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.Instance, "(global::System.Reflection.BindingFlags)22")]
        public void CreateLiteral_ShouldCreateEquivalentSyntax(object? literal, string expected) =>
            Assert.That(Normalize(SyntaxLowererBase.CreateLiteral(_context, literal)), Is.EqualTo(expected));

        [Test]
        public void CreateLiteral_ShouldRejectUnsupportedValues()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => SyntaxLowererBase.CreateLiteral(_context, typeof(string)))!;

            Assert.That(exception.Message, Is.EqualTo(new ArgumentException(Resources.SyntaxFactoryBase_UnsupportedLiteral, "value").Message));
        }

        [Test]
        public void CreateArray_ShouldCreateEquivalentSyntax()
        {
            ArrayCreationExpressionSyntax actual = SyntaxLowererBase.CreateArray
            (
                _context,
                typeof(object),
                [
                    LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NumericLiteralExpression, Literal(4)),
                    LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.StringLiteralExpression, Literal("pug"))
                ]
            );

            Assert.That
            (
                Normalize(actual),
                Is.EqualTo
                (
                    string.Join
                    (
                        Environment.NewLine,
                        "new global::System.Object[]",
                        "{",
                        "    4,",
                        "    \"pug\"",
                        "}"
                    )
                )
            );
        }

        [Test]
        public void CreateArray_ShouldRegisterElementType()
        {
            _ = SyntaxLowererBase.CreateArray(_context, typeof(Nested), []);

            Assert.That(_context.DependencyCollector!.Types, Does.Contain(typeof(Nested)));
        }

        [Test]
        public void CreateAttribute_ShouldCreateConstructorArguments()
        {
            AttributeSyntax actual = SyntaxLowererBase.CreateAttribute(_context, typeof(ObsoleteAttribute), ["message"]);

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute(\"message\")"));
        }

        [Test]
        public void CreateAttribute_DependencyCollectorShouldRegisterAttributeType()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            _ = SyntaxFactoryBase.CreateAttribute(dependencyCollector, typeof(ObsoleteAttribute));

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(ObsoleteAttribute)));
        }

        [Test]
        public void CreateAttribute_WithoutArgumentsShouldOmitArgumentList()
        {
            AttributeSyntax actual = SyntaxFactoryBase.CreateAttribute(dependencyCollector: null, typeof(ObsoleteAttribute));

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute"));
        }

        [Test]
        public void CreateAttribute_ShouldCreateNamedArguments()
        {
            AttributeSyntax actual = SyntaxLowererBase.CreateAttribute
            (
                _context,
                typeof(ObsoleteAttribute),
                initializers: new Dictionary<string, ExpressionSyntax>
                {
                    [nameof(ObsoleteAttribute.IsError)] = LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.TrueLiteralExpression)
                }
            );

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute(IsError = true)"));
        }

        [Test]
        public void CreateObject_ShouldCreateConstructorArguments()
        {
            ExpressionSyntax actual = SyntaxLowererBase.CreateObject(_context, typeof(List<int>), [LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NumericLiteralExpression, Literal(4))]);

            Assert.That(Normalize(actual), Is.EqualTo("new global::System.Collections.Generic.List<global::System.Int32>(4)"));
        }

        [Test]
        public void CreateObject_ShouldCreateInitializerExpressions()
        {
            ExpressionSyntax actual = SyntaxLowererBase.CreateObject
            (
                _context,
                typeof(List<int>),
                initializers: new Dictionary<string, ExpressionSyntax>
                {
                    ["Capacity"] = LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NumericLiteralExpression, Literal(4))
                }
            );

            Assert.That
            (
                Normalize(actual),
                Is.EqualTo
                (
                    string.Join
                    (
                        Environment.NewLine,
                        "new global::System.Collections.Generic.List<global::System.Int32>",
                        "{",
                        "    Capacity = 4",
                        "}"
                    )
                )
            );
        }
    }
}
