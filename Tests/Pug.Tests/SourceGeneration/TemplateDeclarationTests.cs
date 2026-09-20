/********************************************************************************
* TemplateDeclarationTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class TemplateDeclarationTests
    {
        #region Private
        private sealed class DeclarationCollector : IIncrementalGenerator
        {
            public List<TemplateDeclaration> Declarations { get; } = [];

            public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput
            (
                TemplateDeclaration.ReadAll(context),
                (_, declaration) => Declarations.Add(declaration)
            );
        }

        private static List<TemplateDeclaration> ReadDeclarations(string source)
        {
            DependencyCollector dependencies = DependencyCollector.CreateDefault();
            dependencies.AddType(typeof(PugTemplateAttribute));

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                "TemplateDeclarationTests",
                [CSharpSyntaxTree.ParseText(source, path: "Pages/Home.cs")],
                dependencies.References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );

            DeclarationCollector collector = new();

            CSharpGeneratorDriver.Create(collector.AsSourceGenerator()).RunGenerators(compilation);

            return collector.Declarations;
        }

        private static TemplateDeclaration CreateDeclaration(string projectDirectory, string templatePath)
        {
            Location location = CSharpSyntaxTree.ParseText
            (
                "class Page {}",
                path: Path.Combine(projectDirectory, "Pages", "Home.cs")
            ).GetRoot().GetLocation();

            return new TemplateDeclaration
            (
                null,
                templatePath,
                null,
                location,
                null
            );
        }
        #endregion

        [Test]
        public static void ReadAll_ValidAttributeShouldCaptureDeclaration()
        {
            TemplateDeclaration declaration = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(string), \"Home\")]").Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(declaration.IsValid, Is.True);
                    Assert.That(declaration.TemplatePath, Is.EqualTo("Views/Home.pug"));
                    Assert.That(declaration.MemberName, Is.EqualTo("Home"));
                    Assert.That(declaration.DataType!.SpecialType, Is.EqualTo(SpecialType.System_String));
                    Assert.That(declaration.Location.GetLineSpan().Path, Is.EqualTo("Pages/Home.cs"));
                    Assert.That(declaration.Diagnostics, Is.Null);
                }
            );
        }

        [Test]
        public static void ReadAll_AttributeWithoutDataTypeShouldUseObject()
        {
            TemplateDeclaration declaration = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]").Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(declaration.IsValid, Is.True);
                    Assert.That(declaration.DataType!.SpecialType, Is.EqualTo(SpecialType.System_Object));
                }
            );
        }

        [Test]
        public static void ReadAll_ShouldReturnOneDeclarationPerAttribute()
        {
            List<TemplateDeclaration> declarations = ReadDeclarations
            (
                "[assembly: Pug.PugTemplate(\"Views/First.pug\", typeof(string), \"First\")]\n" +
                "[assembly: Pug.PugTemplate(\"Views/Second.pug\", typeof(int), \"Second\")]"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(declarations, Has.Count.EqualTo(2));
                    Assert.That(declarations.Select(static declaration => declaration.MemberName), Does.Contain("First"));
                    Assert.That(declarations.Select(static declaration => declaration.MemberName), Does.Contain("Second"));
                }
            );
        }

        [Test]
        public static void ReadAll_PublicGenericTypeWithArrayArgumentShouldBeValid()
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                "[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(System.Collections.Generic.Dictionary<string, int[]>), \"Home\")]"
            ).Single();

            Assert.That(declaration.IsValid, Is.True);
        }

        [TestCase("null, typeof(string), \"Home\"")]
        [TestCase("\"  \", typeof(string), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(string), \"bad-name\"")]
        [TestCase("\"Views/Home.pug\", typeof(string), \"Templates\"")]
        [TestCase("\"Views/Home.pug\", typeof(void), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(Hidden), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Collections.Generic.List<Hidden>), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Collections.Generic.List<>), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Math), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Span<int>), \"Home\"")]
        public static void ReadAll_InvalidAttributeShouldCarryDeclarationDiagnostic(string arguments)
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                $"[assembly: Pug.PugTemplate({arguments})]\ninternal class Hidden {{}}"
            ).Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(declaration.IsValid, Is.False);
                    Assert.That(declaration.Diagnostics!.Single().Id, Is.EqualTo("PUG001"));
                    Assert.That(declaration.Diagnostics!.Single().Location, Is.EqualTo(declaration.Location));
                }
            );
        }

        private static readonly string s_projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests", Guid.NewGuid().ToString("N"));

        [Test]
        public static void ResolvePath_ShouldReturnProjectRelativeForwardSlashPath()
        {

            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, @"..\Templates\Home.pug");

            Assert.That(declaration.ResolvePath(s_projectDirectory).TemplatePath, Is.EqualTo("Templates/Home.pug"));
        }

        [TestCase(@"..\..\Outside.pug")]
        [TestCase(@"C:Other.pug")]
        [TestCase("")]
        public static void ResolvePath_InvalidOrOutsidePathShouldReturnInvalidDeclaration(string templatePath)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, templatePath);

            Assert.That(declaration.ResolvePath(s_projectDirectory).IsValid, Is.False);
        }

        [Test]
        public static void ResolvePath_AbsoluteTemplatePathShouldReturnInvalidDeclaration()
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, Path.Combine(s_projectDirectory, "Templates", "Home.pug"));

            Assert.That(declaration.ResolvePath(s_projectDirectory).IsValid, Is.False);
        }
    }
}
