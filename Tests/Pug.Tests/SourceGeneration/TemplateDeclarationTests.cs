/********************************************************************************
* TemplateDeclarationTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;
    using Properties;

    [TestFixture]
    internal sealed class TemplateDeclarationTests : SourceGenerationTestsBase
    {
        #region Private
        private static List<TemplateDeclaration> ReadDeclarations(string source)
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            dependencies.AddType(typeof(PugTemplateAttribute));

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                "TemplateDeclarationTests",
                [CSharpSyntaxTree.ParseText(source, path: "Pages/Home.cs")],
                dependencies.MetadataReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );

            CollectingGenerator<TemplateDeclaration> collector = new
            (
                context => TemplateDeclaration.CreateProvider(context, GeneratorOptions.CreateProvider(context)).SelectMany
                (
                    static (declarations, _) => declarations
                )
            );

            CreateDriver(collector).RunGenerators(compilation);

            return collector.Results;
        }

        private static TemplateDeclaration CreateInvalidDeclaration(string id, RoslynDiagnosticSeverity severity, string message)
        {
            DiagnosticDescriptor descriptor = new(id, "Title", "{0}", "Tests", RoslynDiagnosticSeverity.Error, true);
            return new TemplateDeclaration
            (
                null,
                null,
                null,
                Location.None,
                [RoslynDiagnostic.Create(descriptor, Location.None, severity, null, null, message)]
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

        private static RoslynDiagnostic AssertDiagnostic(TemplateDeclaration declaration, string id, string message) =>
            AssertDiagnostic(declaration, id, message, declaration.Location);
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
                _ => original with { Diagnostics = CreateInvalidDeclaration("TEST001", RoslynDiagnosticSeverity.Error, "Changed").Diagnostics }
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
                Diagnostics = CreateInvalidDeclaration("TEST001", RoslynDiagnosticSeverity.Error, "Original").Diagnostics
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
                first = CreateInvalidDeclaration("TEST001", RoslynDiagnosticSeverity.Error, "Original"),
                second = CreateInvalidDeclaration("TEST001", RoslynDiagnosticSeverity.Error, "Original");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first, Is.EqualTo(second));
                    Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                }
            );
        }

        [TestCase("TEST002", RoslynDiagnosticSeverity.Error, "Original")]
        [TestCase("TEST001", RoslynDiagnosticSeverity.Warning, "Original")]
        [TestCase("TEST001", RoslynDiagnosticSeverity.Error, "Changed")]
        public static void Equals_ChangedDiagnosticContentShouldBeUnequal(string id, RoslynDiagnosticSeverity severity, string message)
        {
            TemplateDeclaration
                first = CreateInvalidDeclaration("TEST001", RoslynDiagnosticSeverity.Error, "Original"),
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
        public static void CreateProvider_ValidAttributeShouldCaptureDeclaration()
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
        public static void CreateProvider_AttributeWithoutDataTypeShouldUseObject()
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
        public static void CreateProvider_ShouldReturnOneDeclarationPerAttribute()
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
        public static void CreateProvider_PublicGenericTypeWithArrayArgumentShouldBeValid()
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                "[assembly: Pug.PugTemplate(\"Views/Home.pug\", typeof(System.Collections.Generic.Dictionary<string, int[]>), \"Home\")]"
            ).Single();

            Assert.That(declaration.IsValid, Is.True);
        }

        [TestCase("null, typeof(string), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(string), null")]
        public static void CreateProvider_MissingRequiredAttributeArgumentShouldReturnDiagnostic(string arguments)
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                $"[assembly: Pug.PugTemplate({arguments})]\ninternal class Hidden {{}}"
            ).Single();

            AssertDiagnostic(declaration, "PUG901", Resources.SourceGenerator_InvalidDeclaration);
        }

        [TestCase("\"  \", typeof(string), \"Home\"")]
        public static void CreateProvider_InvalidTemplatePathShouldReturnDiagnostic(string arguments)
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                $"[assembly: Pug.PugTemplate({arguments})]\ninternal class Hidden {{}}"
            ).Single();

            AssertDiagnostic(declaration, "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [TestCase("\"Views/Home.pug\", typeof(string), \"bad-name\"")]
        [TestCase("\"Views/Home.pug\", typeof(string), \"Templates\"")]
        public static void CreateProvider_InvalidExportNameShouldReturnDiagnostic(string arguments)
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                $"[assembly: Pug.PugTemplate({arguments})]\ninternal class Hidden {{}}"
            ).Single();

            AssertDiagnostic(declaration, "PUG901", Resources.SourceGenerator_InvalidMemberName);
        }

        [TestCase("\"Views/Home.pug\", null, \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(MissingType), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(void), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(Hidden), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Collections.Generic.List<Hidden>), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Collections.Generic.List<>), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Math), \"Home\"")]
        [TestCase("\"Views/Home.pug\", typeof(System.Span<int>), \"Home\"")]
        public static void CreateProvider_InvalidDataTypeShouldReturnDiagnostic(string arguments)
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                $"[assembly: Pug.PugTemplate({arguments})]\ninternal class Hidden {{}}"
            ).Single();

            AssertDiagnostic(declaration, "PUG901", Resources.SourceGenerator_InvalidDataType);
        }

        private static readonly string s_projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests", Guid.NewGuid().ToString("N"));

        [Test]
        public static void ResolvePath_ShouldReturnProjectRelativeForwardSlashPath()
        {

            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, @"..\Templates\Home.pug");

            Assert.That(declaration.ResolvePath(s_projectDirectory).TemplatePath, Is.EqualTo("Templates/Home.pug"));
        }

        [TestCase(@"..\..\Outside.pug")]
        [TestCase("../..")]
        [TestCase("../../pug-sibling/Page.pug")]
        public static void ResolvePath_PathOutsideProjectShouldReturnInvalidDeclaration(string templatePath)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, templatePath);

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [TestCase(@"C:Other.pug")]
        [TestCase("")]
        [TestCase("bad\0path.pug")]
        public static void ResolvePath_InvalidTemplatePathShouldReturnInvalidDeclaration(string templatePath)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, templatePath);

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolvePath_AbsoluteTemplatePathShouldReturnInvalidDeclaration()
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, Path.Combine(s_projectDirectory, "Templates", "Home.pug"));

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void Equals_NullShouldBeUnequal() => Assert.That
        (
            CreateDeclaration(s_projectDirectory, "Page.pug").Equals(null),
            Is.False
        );

        [Test]
        public static void Equals_SameInstanceShouldBeEqual()
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, "Page.pug");
            Assert.That(declaration.Equals(declaration), Is.True);
        }

        [Test]
        public static void ResolvePath_ProjectRootWithTrailingSeparatorShouldBeRejected()
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, "../");

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [TestCase("path")]
        [TestCase("span")]
        [TestCase("line")]
        public static void Equals_ChangedLocationComponentShouldInvalidateOnlyEquality(string component)
        {
            TemplateDeclaration original = CreateDeclaration(s_projectDirectory, "Page.pug") with
            {
                Location = Location.Create("Page.cs", new TextSpan(0, 2), new LinePositionSpan(new(0, 0), new(0, 2)))
            };
            _ = original.GetHashCode();

            TemplateDeclaration changed = original with
            {
                Location = Location.Create
                (
                    component is "path" ? "Other.cs" : "Page.cs",
                    component is "span" ? new TextSpan(1, 2) : new TextSpan(0, 2),
                    component is "line" ? new LinePositionSpan(new(1, 0), new(1, 2)) : new LinePositionSpan(new(0, 0), new(0, 2))
                )
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(changed.GenerationKey, Is.EqualTo(original.GenerationKey));
                    Assert.That(changed.Equals(original), Is.False);
                }
            );
        }

        [TestCase("private int Hidden { get; }")]
        [TestCase("public static int Static { get; }")]
        [TestCase("public int WriteOnly { set {} }")]
        [TestCase("public int HiddenGetter { private get; set; }")]
        public static void GenerationKey_UnexposedModelPropertiesShouldNotInvalidateKey(string property)
        {
            const string c_attribute = "[assembly: Pug.PugTemplate(\"Page.pug\", typeof(Model), \"Page\")]";
            TemplateDeclaration
                original = ReadDeclarations(c_attribute + "public class Model { public int Value { get; } }").Single(),
                changed = ReadDeclarations(c_attribute + $"public class Model {{ public int Value {{ get; }} {property} }}").Single();

            Assert.That(changed.GenerationKey, Is.EqualTo(original.GenerationKey));
        }

        [TestCase("")]
        [TestCase("1")]
        [TestCase("1, 2, 3, 4")]
        public static void CreateProvider_UnexpectedConstructorArityShouldReturnDiagnostic(string arguments)
        {
            TemplateDeclaration declaration = ReadDeclarations
            (
                $"[assembly: Pug.PugTemplate({arguments})]" +
                "namespace Pug { public sealed class PugTemplateAttribute : System.Attribute {" +
                "public PugTemplateAttribute() {} public PugTemplateAttribute(int value) {} " +
                "public PugTemplateAttribute(int a, int b, int c, int d) {} } }"
            ).Single();

            AssertDiagnostic(declaration, "PUG901", Resources.SourceGenerator_InvalidDeclaration);
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase(null)]
        public static void ResolvePath_MissingSourcePathShouldReturnDiagnostic(string? sourcePath)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, "Page.pug") with
            {
                Location = sourcePath is null ? Location.None : CSharpSyntaxTree.ParseText("class Page {}", path: sourcePath).GetRoot().GetLocation()
            };

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolvePath_SourceAtFileSystemRootShouldReturnDiagnostic()
        {
            string sourcePath = Path.Combine(Path.GetPathRoot(s_projectDirectory)!, "Page.cs");
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, "Page.pug") with
            {
                Location = CSharpSyntaxTree.ParseText("class Page {}", path: sourcePath).GetRoot().GetLocation()
            };

            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                declaration.ResolvePath(s_projectDirectory),
                "PUG901",
                Resources.SourceGenerator_InvalidPath
            );

            Assert.That(diagnostic.Location.SourceTree!.FilePath, Is.EqualTo(sourcePath));
        }

        [Test]
        public static void ResolvePath_SourcePathNamingFileSystemRootShouldReturnDiagnostic()
        {
            string sourcePath = Path.GetPathRoot(s_projectDirectory)!;
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, "Page.pug") with
            {
                Location = CSharpSyntaxTree.ParseText("class Page {}", path: sourcePath).GetRoot().GetLocation()
            };

            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                declaration.ResolvePath(s_projectDirectory),
                "PUG901",
                Resources.SourceGenerator_InvalidPath
            );

            Assert.That(diagnostic.Location.SourceTree!.FilePath, Is.EqualTo(sourcePath));
        }

        [Test]
        public static void ResolvePath_InvalidSourcePathShouldReturnDiagnostic()
        {
            TemplateDeclaration declaration = CreateDeclaration(s_projectDirectory, "Page.pug") with
            {
                Location = CSharpSyntaxTree.ParseText("class Page {}", path: "bad\0file.cs").GetRoot().GetLocation()
            };

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolveAll_InvalidOptionsShouldPreserveDeclarationsWithoutResolving()
        {
            ImmutableArray<TemplateDeclaration> declarations = [CreateDeclaration(s_projectDirectory, "../Page.pug")];
            GeneratorOptions options = new() { Diagnostics = CreateInvalidDeclaration("TEST", RoslynDiagnosticSeverity.Error, "invalid").Diagnostics };

            Assert.That(TemplateDeclaration.ResolveAll(declarations, options, new CancellationToken(true)), Is.EqualTo(declarations));
        }

        [Test]
        public static void ResolveAll_ShouldPreserveInvalidDeclarationWhileResolvingValidDeclaration()
        {
            TemplateDeclaration
                invalid = CreateInvalidDeclaration("TEST", RoslynDiagnosticSeverity.Error, "invalid"),
                valid = CreateDeclaration(s_projectDirectory, "../Page.pug") with { MemberName = "Page" };
            GeneratorOptions options = new() { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix };

            ImmutableArray<TemplateDeclaration> resolved = TemplateDeclaration.ResolveAll([invalid, valid], options, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(resolved, Has.Length.EqualTo(2));
                    Assert.That(resolved[0], Is.SameAs(invalid));
                    Assert.That(resolved[1].TemplatePath, Is.EqualTo("Page.pug"));
                    Assert.That(resolved[1].IsValid, Is.True);
                }
            );
        }

        [Test]
        public static void ResolveAll_ShouldReportDuplicateAtLaterDeclaration()
        {
            TemplateDeclaration
                first = CreateDeclaration(s_projectDirectory, "../First.pug") with { MemberName = "Page" },
                duplicate = ReadDeclarations("[assembly: Pug.PugTemplate(\"Second.pug\", \"Page\")]").Single();
            GeneratorOptions options = new() { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix };

            ImmutableArray<TemplateDeclaration> resolved = TemplateDeclaration.ResolveAll([first, duplicate], options, CancellationToken.None);
            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                resolved[1],
                "PUG904",
                string.Format(Resources.Culture, Resources.SourceGenerator_DuplicateExport, "Page")
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(resolved[0].IsValid, Is.True);
                    Assert.That(diagnostic.Location, Is.SameAs(duplicate.Location));
                }
            );
        }

        [Test]
        public static void ResolveAll_ShouldTreatExportNamesAsCaseSensitive()
        {
            TemplateDeclaration
                first = CreateDeclaration(s_projectDirectory, "../Page.pug") with { MemberName = "Page" },
                distinct = first with { MemberName = "page" };
            GeneratorOptions options = new() { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix };

            ImmutableArray<TemplateDeclaration> resolved = TemplateDeclaration.ResolveAll([first, distinct], options, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(resolved.Select(static declaration => declaration.IsValid), Is.All.True);
                    Assert.That(resolved.Select(static declaration => declaration.MemberName), Is.EqualTo(new[] { "Page", "page" }));
                }
            );
        }

        [Test]
        public static void ResolveAll_CancellationShouldPropagate() => Assert.Throws<OperationCanceledException>
        (
            () => TemplateDeclaration.ResolveAll
            (
                [CreateDeclaration(s_projectDirectory, "Page.pug")],
                new GeneratorOptions { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix },
                new CancellationToken(true)
            )
        );
    }
}
