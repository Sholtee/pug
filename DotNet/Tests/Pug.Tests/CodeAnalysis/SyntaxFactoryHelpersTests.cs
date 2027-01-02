/********************************************************************************
* SyntaxFactoryHelpersTests.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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

namespace Pug.CodeAnalysis.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class SyntaxFactoryHelpersTests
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

        private static string Normalize(SyntaxNode node) => node.NormalizeWhitespace(eol: Environment.NewLine).ToFullString();
        #endregion

        public static IEnumerable<TestCaseData> CreateLiteralTestCases
        {
            get
            {
                yield return new TestCaseData((LiteralValue) (string?) null, "null");
                yield return new TestCaseData(default(LiteralValue), "null");
                yield return new TestCaseData((LiteralValue) 1986, "1986");
                yield return new TestCaseData((LiteralValue) 1986.1, "1986.1");
                yield return new TestCaseData((LiteralValue) true, "true");
                yield return new TestCaseData((LiteralValue) false, "false");
                yield return new TestCaseData((LiteralValue) "pug", "\"pug\"");
                yield return new TestCaseData
                (
                    (LiteralValue) (BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.Instance),
                    "(global::System.Reflection.BindingFlags)22"
                );
                yield return new TestCaseData((LiteralValue) (byte) 42, "42");
                yield return new TestCaseData((LiteralValue) 1.5F, "1.5");
            }
        }

        public static IEnumerable<object[]> CreateTypeTestCases
        {
            get
            {
                yield return [typeof(void), "void"];
                yield return [typeof(object), "global::System.Object"];
                yield return [typeof(IList), "global::System.Collections.IList"];
                yield return [typeof(object[]), "global::System.Object[]"];
                yield return [typeof(object[,]), "global::System.Object[, ]"];
                yield return [typeof(object[][,]), "global::System.Object[][, ]"];
                yield return [typeof(List<>), "global::System.Collections.Generic.List<T>"];
                yield return [typeof(List<int>), "global::System.Collections.Generic.List<global::System.Int32>"];
                yield return [typeof(Dictionary<string, int>), "global::System.Collections.Generic.Dictionary<global::System.String, global::System.Int32>"];
                yield return [typeof(Nested), "global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.Nested"];
                yield return [typeof(GrandParent<>.Parent<>.Child), "global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.GrandParent<T>.Parent<TValue>.Child"];
                yield return [typeof(GrandParent<int>.Parent<string>.Child), "global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.GrandParent<global::System.Int32>.Parent<global::System.String>.Child"];
            }
        }

        [TestCaseSource(nameof(CreateTypeTestCases))]
        public static void CreateType_ShouldCreateEquivalentSyntax(Type type, string expected) =>
            Assert.That(Normalize(SyntaxFactoryHelpers.CreateType(null, type)), Is.EqualTo(expected));

        [Test]
        public static void CreateType_ShouldSpecializeGenericType()
        {
            TypeSyntax actual = SyntaxFactoryHelpers.CreateType
            (
                null,
                typeof(KeyValuePair<,>),
                ParseTypeName("int"),
                IdentifierName("PageData")
            );

            Assert.That(Normalize(actual), Is.EqualTo("global::System.Collections.Generic.KeyValuePair<int, PageData>"));
        }

        [Test]
        public static void CreateType_ShouldRegisterDeclaringAssembly()
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );

            SyntaxFactoryHelpers.CreateType(dependencyCollector, typeof(Nested));

            Assert.That(dependencyCollector.MetadataReferences.Select(static reference => reference.Display), Does.Contain(typeof(Nested).Assembly.Location).IgnoreCase);
        }

        [Test]
        public static void CreateType_ShouldRegisterType()
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );

            SyntaxFactoryHelpers.CreateType(dependencyCollector, typeof(Nested));

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(Nested)));
        }

        [Test]
        public static void Qualify_NameSegmentsShouldCreateQualifiedName()
        {
            NameSyntax actual = SyntaxFactoryHelpers.Qualify
            (
                IdentifierName("System"),
                IdentifierName("Collections"),
                IdentifierName("Generic")
            );

            Assert.That(Normalize(actual), Is.EqualTo("System.Collections.Generic"));
        }

        [TestCase("Templates", true)]
        [TestCase("where", true)]
        [TestCase("class", false)]
        [TestCase("Page.Name", false)]
        [TestCase("@Page", false)]
        [TestCase(@"\u0050age", false)]
        [TestCase("P\u200Dage", false)]
        public static void IsUnescapedIdentifier_ShouldRequireASingleIdentifierWithUnchangedSpelling(string text, bool expected) =>
            Assert.That(SyntaxFactoryHelpers.IsUnescapedIdentifier(text), Is.EqualTo(expected));

        [TestCaseSource(nameof(CreateLiteralTestCases))]
        public static void CreateLiteral_ShouldCreateEquivalentSyntax(LiteralValue literal, string expected) =>
            Assert.That(Normalize(SyntaxFactoryHelpers.CreateLiteral(null, literal)), Is.EqualTo(expected));

        [Test]
        public static void CreateLiteral_ShouldRegisterEnumType()
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );

            _ = SyntaxFactoryHelpers.CreateLiteral(dependencyCollector, BindingFlags.Public);

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(BindingFlags)));
        }

        [Test]
        public static void CreateArray_ShouldCreateEquivalentSyntax()
        {
            ExpressionSyntax actual = SyntaxFactoryHelpers.CreateArray
            (
                null,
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
        public static void CreateArray_WithoutElementsShouldCallArrayEmpty()
        {
            ExpressionSyntax actual = SyntaxFactoryHelpers.CreateArray(null, typeof(int), []);

            Assert.That(Normalize(actual), Is.EqualTo("global::System.Array.Empty<global::System.Int32>()"));
        }

        [TestCase(0, typeof(int), typeof(Array))]
        [TestCase(1, typeof(int))]
        public static void CreateArray_ShouldRegisterReferencedTypes(int elementCount, params Type[] expectedTypes)
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );

            _ = SyntaxFactoryHelpers.CreateArray
            (
                dependencyCollector,
                typeof(int),
                Enumerable.Repeat
                (
                    IdentifierName("value"),
                    elementCount
                )
            );

            Assert.That(dependencyCollector.Types, Is.EquivalentTo(expectedTypes));
        }

        [Test]
        public static void CreateAttribute_ShouldCreateConstructorArguments()
        {
            AttributeSyntax actual = SyntaxFactoryHelpers.CreateAttribute(null, typeof(ObsoleteAttribute), ["message"]);

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute(\"message\")"));
        }

        [Test]
        public static void CreateAttribute_DependencyCollectorShouldRegisterAttributeType()
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );

            _ = SyntaxFactoryHelpers.CreateAttribute(dependencyCollector, typeof(ObsoleteAttribute));

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(ObsoleteAttribute)));
        }

        [Test]
        public static void CreateAttribute_WithoutArgumentsShouldOmitArgumentList()
        {
            AttributeSyntax actual = SyntaxFactoryHelpers.CreateAttribute(dependencyCollector: null, typeof(ObsoleteAttribute));

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute"));
        }

        [Test]
        public static void CreateAttribute_ShouldCreateNamedArguments()
        {
            AttributeSyntax actual = SyntaxFactoryHelpers.CreateAttribute
            (
                null,
                typeof(ObsoleteAttribute),
                initializers: new Dictionary<string, ExpressionSyntax>
                {
                    [nameof(ObsoleteAttribute.IsError)] = LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.TrueLiteralExpression)
                }
            );

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute(IsError = true)"));
        }

        [Test]
        public static void CreateObject_ShouldCreateConstructorArguments()
        {
            ExpressionSyntax actual = SyntaxFactoryHelpers.CreateObject(null, typeof(List<int>), [LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NumericLiteralExpression, Literal(4))]);

            Assert.That(Normalize(actual), Is.EqualTo("new global::System.Collections.Generic.List<global::System.Int32>(4)"));
        }

        [Test]
        public static void CreateObject_ShouldCreateInitializerExpressions()
        {
            ExpressionSyntax actual = SyntaxFactoryHelpers.CreateObject
            (
                null,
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
