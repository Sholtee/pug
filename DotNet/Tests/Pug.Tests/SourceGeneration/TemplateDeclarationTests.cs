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
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;
    using Properties;

    [TestFixture]
    internal sealed class TemplateDeclarationTests : SourceGenerationTestsBase
    {
        #region Private
        private static readonly string
            s_projectDirectory = Path.Combine
            (
                Path.GetTempPath(),
                "PugTests",
                Guid.NewGuid()
                    .ToString("N")
            ),
            s_sourcePath = Path.Combine(s_projectDirectory, "Pages", "Home.cs");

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

        private static TemplateDeclaration CreateInvalidDeclaration() => new
        (
            null,
            null,
            null,
            Location.None,
            [RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, Location.None, "invalid")]
        );

        private static TemplateDeclaration CreateDeclaration(string? sourcePath, string templatePath, string memberName = "Page")
        {
            Location location = sourcePath is null ? Location.None : CSharpSyntaxTree
                .ParseText("class Page {}", path: sourcePath)
                .GetRoot()
                .GetLocation();

            return new TemplateDeclaration
            (
                null,
                templatePath,
                memberName,
                location,
                null
            );
        }

        private static RoslynDiagnostic AssertDiagnostic(TemplateDeclaration declaration, string id, string message) =>
            AssertDiagnostic(declaration, id, message, declaration.Location);
        #endregion

        [TestCase("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]")]
        [TestCase("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Away\")]")]
        [TestCase("\n[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]")]
        public static void GenerationKey_ShouldSurviveExportOrLocationChanges(string source)
        {
            TemplateDeclaration
                original = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]")
                    .Single(),
                updated = ReadDeclarations(source)
                    .Single();

            Assert.That(updated.GenerationKey, Is.EqualTo(original.GenerationKey));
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
        public static void CreateProvider_ShouldDefaultToEmptyModel()
        {
            TemplateDeclaration declaration = ReadDeclarations("[assembly: Pug.PugTemplate(\"Views/Home.pug\", \"Home\")]").Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(declaration.IsValid, Is.True);
                    Assert.That(declaration.DataType!.ToDisplayString(), Is.EqualTo("Pug.EmptyModel"));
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
        [TestCase("\"Views/Home.pug\", \"class\"")]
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

        [TestCase(@"..\Templates\Home.pug", "Templates/Home.pug")]
        [TestCase("../Views/Cafe\u0301.pug", "Views/Caf\u00e9.pug")]
        public static void ResolvePath_ShouldReturnNormalizedProjectRelativePath(string path, string expected)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_sourcePath, path);

            Assert.That(declaration.ResolvePath(s_projectDirectory).TemplatePath, Is.EqualTo(expected));
        }

        [TestCase(@"..\..\Outside.pug")]
        [TestCase("../..")]
        [TestCase("../../pug-sibling/Page.pug")]
        public static void ResolvePath_PathOutsideProjectShouldReturnInvalidDeclaration(string templatePath)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_sourcePath, templatePath);

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [TestCase(@"C:Other.pug")]
        [TestCase("")]
        [TestCase("bad\0path.pug")]
        public static void ResolvePath_InvalidTemplatePathShouldReturnInvalidDeclaration(string templatePath)
        {
            TemplateDeclaration declaration = CreateDeclaration(s_sourcePath, templatePath);

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolvePath_AbsoluteTemplatePathShouldReturnInvalidDeclaration()
        {
            TemplateDeclaration declaration = CreateDeclaration
            (
                s_sourcePath,
                Path.Combine(s_projectDirectory, "Templates", "Home.pug")
            );

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolvePath_ProjectRootWithTrailingSeparatorShouldBeRejected()
        {
            TemplateDeclaration declaration = CreateDeclaration(s_sourcePath, "../");

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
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
            TemplateDeclaration declaration = CreateDeclaration(sourcePath, "Page.pug");

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolvePath_SourceAtFileSystemRootShouldReturnDiagnostic()
        {
            string sourcePath = Path.Combine(Path.GetPathRoot(s_projectDirectory)!, "Page.cs");
            TemplateDeclaration declaration = CreateDeclaration(sourcePath, "Page.pug");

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
            TemplateDeclaration declaration = CreateDeclaration(sourcePath, "Page.pug");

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
            TemplateDeclaration declaration = CreateDeclaration("bad\0file.cs", "Page.pug");

            AssertDiagnostic(declaration.ResolvePath(s_projectDirectory), "PUG901", Resources.SourceGenerator_InvalidPath);
        }

        [Test]
        public static void ResolveAll_InvalidOptionsShouldPreserveDeclarationsWithoutResolving()
        {
            ImmutableArray<TemplateDeclaration> declarations = [CreateDeclaration(s_sourcePath, "../Page.pug")];
            GeneratorOptions options = new()
            {
                Diagnostics = CreateInvalidDeclaration().Diagnostics
            };

            Assert.That(TemplateDeclaration.ResolveAll(declarations, options, new CancellationToken(true)), Is.EqualTo(declarations));
        }

        [Test]
        public static void ResolveAll_ShouldPreserveInvalidDeclarationWhileResolvingValidDeclaration()
        {
            TemplateDeclaration
                invalid = CreateInvalidDeclaration(),
                valid = CreateDeclaration(s_sourcePath, "../Page.pug");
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

        [TestCase("Page")]
        [TestCase("get_Page")]
        public static void ResolveAll_InvalidPathShouldLeaveExportNamesAvailable(string memberName)
        {
            TemplateDeclaration
                invalid = CreateDeclaration(s_sourcePath, "/invalid.pug", "Page"),
                valid = CreateDeclaration(s_sourcePath, "Entry.pug", memberName);
            GeneratorOptions options = new() { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix };

            ImmutableArray<TemplateDeclaration> resolved = TemplateDeclaration.ResolveAll([invalid, valid], options, CancellationToken.None);

            AssertDiagnostic(resolved[0], "PUG901", Resources.SourceGenerator_InvalidPath);
            Assert.That(resolved[1].IsValid, Is.True);
        }

        [TestCase("Page", "Page")]
        [TestCase("Page", "get_Page")]
        [TestCase("get_Page", "Page")]
        public static void ResolveAll_ShouldReportNameConflictAtLaterDeclaration(string firstName, string secondName)
        {
            TemplateDeclaration
                first = CreateDeclaration(s_sourcePath, "../First.pug", firstName),
                duplicate = CreateDeclaration(s_sourcePath, "../Second.pug", secondName);
            GeneratorOptions options = new() { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix };

            ImmutableArray<TemplateDeclaration> resolved = TemplateDeclaration.ResolveAll([first, duplicate], options, CancellationToken.None);
            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                resolved[1],
                "PUG904",
                string.Format(Resources.Culture, Resources.SourceGenerator_DuplicateExport, secondName)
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
                first = CreateDeclaration(s_sourcePath, "../Page.pug"),
                distinct = CreateDeclaration(s_sourcePath, "../Page.pug", "page");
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
                [CreateDeclaration(s_sourcePath, "Page.pug")],
                new GeneratorOptions { ProjectDirectory = s_projectDirectory, InternalVariableNamePrefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix },
                new CancellationToken(true)
            )
        );
    }
}
