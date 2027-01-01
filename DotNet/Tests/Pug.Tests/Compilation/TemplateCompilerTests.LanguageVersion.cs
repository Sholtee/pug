/********************************************************************************
* TemplateCompilerTests.LanguageVersion.cs                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        private const string c_statementTemplate = "- string text = new('x', 3);\np= text";

        [TestCase(c_statementTemplate, "8.0", "9.0", "<p>xxx</p>")]
        [TestCase("p= 1 is > 0 ? \"yes\" : \"no\"", "8.0", "9.0", "<p>yes</p>")]
        [TestCase("p= \"\"\"xxx\"\"\"", "10.0", "11.0", "<p>xxx</p>")]
        [TestCase("p= \"\\e\".Length", "12.0", "13.0", "<p>1</p>")]
        [TestCase("- string text = \"\\e\";\np= text.Length", "12.0", "13.0", "<p>1</p>")]
        public static async Task Compile_FeatureShouldRequireItsLanguageVersion(string source, string olderVersion, string requiredVersion, string expected)
        {
            TemplateCompiler
                older = new(TestCompilationOptions.Default with { LanguageVersion = olderVersion }),
                supported = new(TestCompilationOptions.Default with { LanguageVersion = requiredVersion });

            Assert.That(older.CompileText<EmptyModel>(source).IsSuccess, Is.False);

            string html = await supported
                .CompileText<EmptyModel>(source)
                .RenderDelegate!
                .RenderStringAsync
                (
                    EmptyModel.Instance,
                    new RenderOptions()
                )
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        // The target-typed new expression requires C# 9.
        [Test]
        public static void GetDiagnostics_ShouldHonorLanguageVersion()
        {
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    LanguageVersion = "8.0"
                }
            );

            TemplateDiagnostics result = compiler.GetDiagnosticsText<EmptyModel>(c_statementTemplate);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS8400"));
            });
        }

        // Generated helper calls must compile before collection params were introduced in C# 13.
        [TestCase("8.0", false)]
        [TestCase("8.0", true)]
        [TestCase("12.0", false)]
        [TestCase("13.0", false)]
        public static async Task Compile_ShouldRenderRuntimeHelperCallsAcrossLanguageVersions(string languageVersion, bool ignoreAccessibility)
        {
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    LanguageVersion = languageVersion,
                    IgnoreAccessibility = ignoreAccessibility
                }
            );
            CompilationResult<JsonModel> result = compiler.CompileText<JsonModel>
            (
                "p(title=JsonData.value, @attributes=JsonData.attrs) Before #{JsonData.value} after !{JsonData.value}"
            );

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            string html = await result.RenderDelegate!
                .RenderStringAsync
                (
                    new JsonModel("""{"value":"<value>","attrs":{"id":"menu"}}"""),
                    new RenderOptions()
                )
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p title=\"&lt;value&gt;\" id=\"menu\">Before &lt;value&gt; after <value></p>"));
        }

        [Test]
        public static async Task Compile_DefaultLanguageVersionShouldSupportModernSyntax()
        {
            string html = await s_compiler
                .CompileText<EmptyModel>(c_statementTemplate)
                .RenderDelegate!
                .RenderStringAsync
                (
                    EmptyModel.Instance,
                    new RenderOptions()
                )
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>xxx</p>"));
        }

        [TestCase("include Shared.pug", c_statementTemplate, "<p>xxx</p>")]
        [TestCase("extends Shared.pug\nblock content\n  p Child", c_statementTemplate + "\nblock content", "<p>xxx</p><p>Child</p>")]
        public static async Task CompileFile_ReferencedTemplateShouldUseSelectedLanguageVersion(string entry, string referencedSource, string expected)
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = entry,
                ["Shared.pug"] = referencedSource
            };
            CompilationOptions options = CreateOptions(sources, out _) with
            {
                LanguageVersion = "8.0"
            };

            Assert.That(new TemplateCompiler(options).CompileFile<EmptyModel>("Entry.pug").IsSuccess, Is.False);

            TemplateCompiler supported = new
            (
                options with
                {
                    LanguageVersion = "9.0"
                }
            );
            string html = await supported
                .CompileFile<EmptyModel>("Entry.pug")
                .RenderDelegate!
                .RenderStringAsync
                (
                    EmptyModel.Instance,
                    new RenderOptions()
                )
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }
    }
}
