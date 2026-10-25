/********************************************************************************
* SyntaxFactoryHelpersTests.cs                                                  *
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

        private DependencyCollector _dependencyCollector = null!;

        private static string Normalize(SyntaxNode node) => node.NormalizeWhitespace(eol: Environment.NewLine).ToFullString();
        #endregion

        public static IEnumerable<TestCaseData> CreateLiteralTestCases
        {
            get
            {
                yield return new((LiteralValue) (string?) null, "null");
                yield return new(default(LiteralValue), "null");
                yield return new((LiteralValue) 1986, "1986");
                yield return new((LiteralValue) 1986.1, "1986.1");
                yield return new((LiteralValue) true, "true");
                yield return new((LiteralValue) false, "false");
                yield return new((LiteralValue) "pug", "\"pug\"");
                yield return new((LiteralValue) (BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.Instance), "(global::System.Reflection.BindingFlags)22");
                yield return new((LiteralValue) (byte) 42, "42");
                yield return new((LiteralValue) 1.5F, "1.5");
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
                yield return [typeof(List<>), "global::System.Collections.Generic.List<T>"];
                yield return [typeof(List<int>), "global::System.Collections.Generic.List<global::System.Int32>"];
                yield return [typeof(Dictionary<string, int>), "global::System.Collections.Generic.Dictionary<global::System.String, global::System.Int32>"];
                yield return [typeof(Nested), "global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.Nested"];
                yield return [typeof(GrandParent<>.Parent<>.Child), "global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.GrandParent<T>.Parent<TValue>.Child"];
                yield return [typeof(GrandParent<int>.Parent<string>.Child), "global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.GrandParent<global::System.Int32>.Parent<global::System.String>.Child"];
            }
        }

        [SetUp]
        public void Setup() => _dependencyCollector = new DependencyCollector(new AssemblyReferenceProvider());

        [TestCaseSource(nameof(CreateTypeTestCases))]
        public void CreateType_ShouldCreateEquivalentSyntax(Type type, string expected) =>
            Assert.That(Normalize(SyntaxFactoryHelpers.CreateType(_dependencyCollector, type)), Is.EqualTo(expected));

        [Test]
        public void CreateType_ShouldSpecializeGenericType()
        {
            TypeSyntax actual = SyntaxFactoryHelpers.CreateType
            (
                _dependencyCollector,
                typeof(KeyValuePair<,>),
                ParseTypeName("int"),
                IdentifierName("PageData")
            );

            Assert.That(Normalize(actual), Is.EqualTo("global::System.Collections.Generic.KeyValuePair<int, PageData>"));
        }

        [Test]
        public void CreateType_ShouldRegisterDeclaringAssembly()
        {
            SyntaxFactoryHelpers.CreateType(_dependencyCollector, typeof(Nested));

            Assert.That(_dependencyCollector.MetadataReferences.Select(static reference => reference.Display), Does.Contain(typeof(Nested).Assembly.Location).IgnoreCase);
        }

        [Test]
        public void CreateType_ShouldRegisterType()
        {
            SyntaxFactoryHelpers.CreateType(_dependencyCollector, typeof(Nested));

            Assert.That(_dependencyCollector.Types, Does.Contain(typeof(Nested)));
        }

        [Test]
        public void CreateType_ShouldNotRequireDependencyCollector() => Assert.That
        (
            Normalize(SyntaxFactoryHelpers.CreateType(null, typeof(Nested))),
            Is.EqualTo("global::Pug.CodeAnalysis.Tests.SyntaxFactoryHelpersTests.Nested")
        );

        [Test]
        public void Qualify_NameSegmentsShouldCreateQualifiedName()
        {
            NameSyntax actual = SyntaxFactoryHelpers.Qualify
            (
                IdentifierName("System"),
                IdentifierName("Collections"),
                IdentifierName("Generic")
            );

            Assert.That(Normalize(actual), Is.EqualTo("System.Collections.Generic"));
        }

        [TestCaseSource(nameof(CreateLiteralTestCases))]
        public void CreateLiteral_ShouldCreateEquivalentSyntax(LiteralValue literal, string expected) =>
            Assert.That(Normalize(SyntaxFactoryHelpers.CreateLiteral(_dependencyCollector, literal)), Is.EqualTo(expected));

        [Test]
        public void CreateLiteral_ShouldRegisterEnumType()
        {
            _ = SyntaxFactoryHelpers.CreateLiteral(_dependencyCollector, BindingFlags.Public);

            Assert.That(_dependencyCollector.Types, Does.Contain(typeof(BindingFlags)));
        }

        [Test]
        public void CreateArray_ShouldCreateEquivalentSyntax()
        {
            ArrayCreationExpressionSyntax actual = SyntaxFactoryHelpers.CreateArray
            (
                _dependencyCollector,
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
            _ = SyntaxFactoryHelpers.CreateArray(_dependencyCollector, typeof(Nested), []);

            Assert.That(_dependencyCollector.Types, Does.Contain(typeof(Nested)));
        }

        [Test]
        public void CreateAttribute_ShouldCreateConstructorArguments()
        {
            AttributeSyntax actual = SyntaxFactoryHelpers.CreateAttribute(_dependencyCollector, typeof(ObsoleteAttribute), ["message"]);

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute(\"message\")"));
        }

        [Test]
        public void CreateAttribute_DependencyCollectorShouldRegisterAttributeType()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            _ = SyntaxFactoryHelpers.CreateAttribute(dependencyCollector, typeof(ObsoleteAttribute));

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(ObsoleteAttribute)));
        }

        [Test]
        public void CreateAttribute_WithoutArgumentsShouldOmitArgumentList()
        {
            AttributeSyntax actual = SyntaxFactoryHelpers.CreateAttribute(dependencyCollector: null, typeof(ObsoleteAttribute));

            Assert.That(Normalize(actual), Is.EqualTo("global::System.ObsoleteAttribute"));
        }

        [Test]
        public void CreateAttribute_ShouldCreateNamedArguments()
        {
            AttributeSyntax actual = SyntaxFactoryHelpers.CreateAttribute
            (
                _dependencyCollector,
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
            ExpressionSyntax actual = SyntaxFactoryHelpers.CreateObject(_dependencyCollector, typeof(List<int>), [LiteralExpression(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NumericLiteralExpression, Literal(4))]);

            Assert.That(Normalize(actual), Is.EqualTo("new global::System.Collections.Generic.List<global::System.Int32>(4)"));
        }

        [Test]
        public void CreateObject_ShouldCreateInitializerExpressions()
        {
            ExpressionSyntax actual = SyntaxFactoryHelpers.CreateObject
            (
                _dependencyCollector,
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
