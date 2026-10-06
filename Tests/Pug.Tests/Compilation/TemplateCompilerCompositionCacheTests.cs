/********************************************************************************
* TemplateCompilerCompositionCacheTests.cs                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/

using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    [TestFixture]
    internal static class TemplateCompilerCompositionCacheTests
    {
        #region Private
        private static CompilationOptions CreateOptions(Dictionary<string, string> sources, out Dictionary<string, int> openCounts)
        {
            Dictionary<string, int> counts = openCounts = new();

            return TestCompilationOptions.Default with
            {
                SourceFactory = document =>
                {
                    string name = Path.GetFileName(document.FilePath!);
                    counts.TryGetValue(name, out int count);
                    counts[name] = count + 1;
                    return new StringReader(sources[name]);
                }
            };
        }

        private static async Task<string> Render(RenderDelegate template, RenderingOptions? options = null)
        {
            using MemoryStream output = new();
            await template(output, options ?? new RenderingOptions()).ConfigureAwait(false);
            return Encoding.UTF8.GetString(output.ToArray());
        }
        #endregion

        [Test]
        public static async Task CompileFile_ReusedCompilerShouldReadEntryAgainAndReuseIncludedSource()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "section\n  include Shared.pug\n",
                ["Shared.pug"] = "p Original\n"
            };
            TemplateCompiler compiler = new(CreateOptions(sources, out Dictionary<string, int> openCounts));

            RenderDelegate first = compiler.CompileFile("Entry.pug");
            sources["Entry.pug"] = "article\n  include Shared.pug\n";
            sources["Shared.pug"] = "p Changed\n";
            RenderDelegate second = compiler.CompileFile("Entry.pug");
            string
                firstHtml = await Render(first).ConfigureAwait(false),
                secondHtml = await Render(second).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstHtml, Is.EqualTo("<section><p>Original</p></section>"));
                    Assert.That(secondHtml, Is.EqualTo("<article><p>Original</p></article>"));
                    Assert.That(openCounts["Entry.pug"], Is.EqualTo(2));
                    Assert.That(openCounts["Shared.pug"], Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static async Task CompileFile_NewCompilerShouldReadChangedIncludedSource()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Shared.pug\n",
                ["Shared.pug"] = "p Original\n"
            };
            CompilationOptions options = CreateOptions(sources, out Dictionary<string, int> openCounts);

            RenderDelegate first = new TemplateCompiler(options).CompileFile("Entry.pug");
            sources["Shared.pug"] = "p Changed\n";
            RenderDelegate second = new TemplateCompiler(options).CompileFile("Entry.pug");
            string
                firstHtml = await Render(first).ConfigureAwait(false),
                secondHtml = await Render(second).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstHtml, Is.EqualTo("<p>Original</p>"));
                    Assert.That(secondHtml, Is.EqualTo("<p>Changed</p>"));
                    Assert.That(openCounts["Shared.pug"], Is.EqualTo(2));
                }
            );
        }

        [Test]
        public static async Task CompileFile_CachedIncludeShouldReuseFilteredLiteral()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Shared.pug\n",
                ["Other.pug"] = "include Shared.pug\n",
                ["Shared.pug"] = "include:identity Message.txt\n",
                ["Message.txt"] = "Shared literal"
            };
            TemplateCompiler compiler = new(CreateOptions(sources, out Dictionary<string, int> openCounts));
            RenderingOptions renderingOptions = new RenderingOptions().WithFilter
            (
                "identity",
                static (content, _) => new ValueTask<string>(content)
            );

            RenderDelegate
                first = compiler.CompileFile("Entry.pug"),
                second = compiler.CompileFile("Other.pug");
            string
                firstHtml = await Render(first, renderingOptions).ConfigureAwait(false),
                secondHtml = await Render(second, renderingOptions).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstHtml, Is.EqualTo("Shared literal"));
                    Assert.That(secondHtml, Is.EqualTo("Shared literal"));
                    Assert.That(openCounts["Shared.pug"], Is.EqualTo(1));
                    Assert.That(openCounts["Message.txt"], Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static async Task CompileFile_NewCompilerShouldReadChangedFilteredLiteral()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Shared.pug\n",
                ["Shared.pug"] = "include:identity Message.txt\n",
                ["Message.txt"] = "Original literal"
            };
            CompilationOptions options = CreateOptions(sources, out Dictionary<string, int> openCounts);
            RenderingOptions renderingOptions = new RenderingOptions().WithFilter
            (
                "identity",
                static (content, _) => new ValueTask<string>(content)
            );

            RenderDelegate first = new TemplateCompiler(options).CompileFile("Entry.pug");
            sources["Message.txt"] = "Changed literal";
            RenderDelegate second = new TemplateCompiler(options).CompileFile("Entry.pug");
            string
                firstHtml = await Render(first, renderingOptions).ConfigureAwait(false),
                secondHtml = await Render(second, renderingOptions).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstHtml, Is.EqualTo("Original literal"));
                    Assert.That(secondHtml, Is.EqualTo("Changed literal"));
                    Assert.That(openCounts["Message.txt"], Is.EqualTo(2));
                }
            );
        }
    }
}
