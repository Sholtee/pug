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

        private static TemplateDeclaration CreateInvalidDeclaration(string id, DiagnosticSeverity severity, string message)
        {
            DiagnosticDescriptor descriptor = new(id, "Title", "{0}", "Tests", DiagnosticSeverity.Error, true);
            return new TemplateDeclaration
            (
                null,
                null,
                null,
                Location.None,
                [Diagnostic.Create(descriptor, Location.None, severity, null, null, message)]
            );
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

        [TestCase(nameof(TemplateDeclaration.DataType))]
        [TestCase(nameof(TemplateDeclaration.TemplatePath))]
        [TestCase(nameof(TemplateDeclaration.MemberName))]
        [TestCase(nameof(TemplateDeclaration.Location))]
        [TestCase(nameof(TemplateDeclaration.Diagnostics))]
        public static void With_ChangedInputShouldRecomputeCachedKeys(string input)
        {
            TemplateDeclaration original = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(string), \"Home\")]").Single();

            string originalKey = original.GenerationKey;
            int originalHashCode = original.GetHashCode();

            TemplateDeclaration changed = input switch
            {
                nameof(TemplateDeclaration.DataType) => original with { DataType = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(int), \"Home\")]").Single().DataType },
                nameof(TemplateDeclaration.TemplatePath) => original with { TemplatePath = "Views/Other.pug" },
                nameof(TemplateDeclaration.MemberName) => original with { MemberName = "Landing" },
                nameof(TemplateDeclaration.Location) => original with { Location = Location.None },
                _ => original with { Diagnostics = CreateInvalidDeclaration("TEST001", DiagnosticSeverity.Error, "Changed").Diagnostics }
            };

            TemplateDeclaration expected = new
            (
                changed.DataType,
                changed.TemplatePath,
                changed.MemberName,
                changed.Location,
                changed.Diagnostics
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(changed.GenerationKey, Is.EqualTo(expected.GenerationKey));
                    Assert.That(changed, Is.EqualTo(expected));
                    Assert.That(changed.GetHashCode(), Is.EqualTo(expected.GetHashCode()));
                    Assert.That(changed, Is.Not.EqualTo(original));
                    Assert.That(original.GenerationKey, Is.EqualTo(originalKey));
                    Assert.That(original.GetHashCode(), Is.EqualTo(originalHashCode));
                }
            );
        }

        [Test]
        public static void With_UnchangedCopyShouldPreserveDeclarationInputs()
        {
            TemplateDeclaration original = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(string), \"Home\")]").Single() with
            {
                Diagnostics = CreateInvalidDeclaration("TEST001", DiagnosticSeverity.Error, "Original").Diagnostics
            };

            string originalKey = original.GenerationKey;
            int originalHashCode = original.GetHashCode();

            TemplateDeclaration copy = original with { };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(copy.GenerationKey, Is.EqualTo(originalKey));
                    Assert.That(copy, Is.EqualTo(original));
                    Assert.That(copy.GetHashCode(), Is.EqualTo(originalHashCode));
                }
            );
        }

        [Test]
        public static void Equals_EquivalentDeclarationsFromDifferentCompilationsShouldHaveEqualHashes()
        {
            const string c_source = "[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(string), \"Home\")]";

            TemplateDeclaration
                first = ReadDeclarations(c_source).Single(),
                second = ReadDeclarations(c_source).Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first, Is.EqualTo(second));
                    Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                }
            );
        }

        [Test]
        public static void Equals_DifferentExportNamesShouldShareGenerationKeyButRemainUnequal()
        {
            TemplateDeclaration
                first = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]").Single(),
                second = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Away\")]").Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.GenerationKey, Is.EqualTo(second.GenerationKey));
                    Assert.That(first, Is.Not.EqualTo(second));
                }
            );
        }

        [Test]
        public static void Equals_MovedDeclarationShouldShareGenerationKeyButRemainUnequal()
        {
            const string c_source = "[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]";

            TemplateDeclaration
                first = ReadDeclarations(c_source).Single(),
                second = ReadDeclarations("\n" + c_source).Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.GenerationKey, Is.EqualTo(second.GenerationKey));
                    Assert.That(first, Is.Not.EqualTo(second));
                }
            );
        }

        [TestCase("Views/Other.pug", "Model", "string Name")]
        [TestCase("Views/Home.pug", "OtherModel", "string Name")]
        [TestCase("Views/Home.pug", "Model", "string OtherName")]
        [TestCase("Views/Home.pug", "Model", "int Name")]
        public static void GenerationKey_ChangedLoweringInputShouldProduceDifferentKey(string templatePath, string typeName, string property)
        {
            TemplateDeclaration
                first = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(Model), \"Home\")] public class Model { public string Name { get; } }").Single(),
                second = ReadDeclarations($"[assembly: Pug.PugTemplate(\"{templatePath}\", typeof({typeName}), \"Home\")] public class {typeName} {{ public {property} {{ get; }} }}").Single();

            Assert.That(first.GenerationKey, Is.Not.EqualTo(second.GenerationKey));
        }

        [Test]
        public static void Equals_EquivalentDiagnosticContentsShouldHaveEqualHashes()
        {
            TemplateDeclaration
                first = CreateInvalidDeclaration("TEST001", DiagnosticSeverity.Error, "Original"),
                second = CreateInvalidDeclaration("TEST001", DiagnosticSeverity.Error, "Original");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first, Is.EqualTo(second));
                    Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                }
            );
        }

        [TestCase("TEST002", DiagnosticSeverity.Error, "Original")]
        [TestCase("TEST001", DiagnosticSeverity.Warning, "Original")]
        [TestCase("TEST001", DiagnosticSeverity.Error, "Changed")]
        public static void Equals_ChangedDiagnosticContentShouldBeUnequal(string id, DiagnosticSeverity severity, string message)
        {
            TemplateDeclaration
                first = CreateInvalidDeclaration("TEST001", DiagnosticSeverity.Error, "Original"),
                second = CreateInvalidDeclaration(id, severity, message);

            Assert.That(first, Is.Not.EqualTo(second));
        }

        [Test]
        public static void Equals_NullAndEmptyDiagnosticsShouldBeUnequal()
        {
            TemplateDeclaration
                first = new(null, null, null, Location.None, null),
                second = new(null, null, null, Location.None, []);

            Assert.That(first, Is.Not.EqualTo(second));
        }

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
