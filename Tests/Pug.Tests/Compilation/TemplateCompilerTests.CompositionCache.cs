/********************************************************************************
* TemplateCompilerTests.CompositionCache.cs                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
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

            AsyncRenderDelegate first = compiler.CompileFile("Entry.pug").RenderDelegate!;
            sources["Entry.pug"] = "article\n  include Shared.pug\n";
            sources["Shared.pug"] = "p Changed\n";
            AsyncRenderDelegate second = compiler.CompileFile("Entry.pug").RenderDelegate!;
            string
                firstHtml = await first.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false),
                secondHtml = await second.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false);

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
        public static async Task CompileFile_RepeatedBlockOverridesShouldLeaveCachedLayoutReusable()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "extends Layout.pug\nblock content\n  p Child\nappend content\n  p Added",
                ["Other.pug"] = "extends Layout.pug",
                ["Layout.pug"] = "header\n  block content\n    p Header\nmain\n  block content\n    p Main"
            };
            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out Dictionary<string, int> openCounts)
            );
            AsyncRenderDelegate first = compiler.CompileFile("Entry.pug").RenderDelegate!, second = compiler.CompileFile("Other.pug").RenderDelegate!;
            string
                firstHtml = await first.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false),
                secondHtml = await second.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstHtml, Is.EqualTo("<header><p>Child</p><p>Added</p></header><main><p>Child</p><p>Added</p></main>"));
                    Assert.That(secondHtml, Is.EqualTo("<header><p>Header</p></header><main><p>Main</p></main>"));
                    Assert.That(openCounts["Layout.pug"], Is.EqualTo(1));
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

            AsyncRenderDelegate first = new TemplateCompiler(options).CompileFile("Entry.pug").RenderDelegate!;
            sources["Shared.pug"] = "p Changed\n";
            AsyncRenderDelegate second = new TemplateCompiler(options).CompileFile("Entry.pug").RenderDelegate!;
            string
                firstHtml = await first.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false),
                secondHtml = await second.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false);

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

        [TestCase("include:identity")]
        [TestCase("include")]
        public static async Task CompileFile_CachedIncludeShouldReuseLiteral(string directive)
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Shared.pug\n",
                ["Other.pug"] = "include Shared.pug\n",
                ["Shared.pug"] = $"{directive} Message.txt\n",
                ["Message.txt"] = "Shared literal"
            };
            TemplateCompiler compiler = new(CreateOptions(sources, out Dictionary<string, int> openCounts));
            RenderingOptions renderingOptions = new RenderingOptions().WithFilter
            (
                "identity",
                static (content, _) => new ValueTask<string>(content)
            );

            AsyncRenderDelegate
                first = compiler.CompileFile("Entry.pug").RenderDelegate!,
                second = compiler.CompileFile("Other.pug").RenderDelegate!;
            string
                firstHtml = await first.RenderStringAsync(renderingOptions).ConfigureAwait(false),
                secondHtml = await second.RenderStringAsync(renderingOptions).ConfigureAwait(false);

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

            AsyncRenderDelegate first = new TemplateCompiler(options).CompileFile("Entry.pug").RenderDelegate!;
            sources["Message.txt"] = "Changed literal";
            AsyncRenderDelegate second = new TemplateCompiler(options).CompileFile("Entry.pug").RenderDelegate!;
            string
                firstHtml = await first.RenderStringAsync(renderingOptions).ConfigureAwait(false),
                secondHtml = await second.RenderStringAsync(renderingOptions).ConfigureAwait(false);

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
