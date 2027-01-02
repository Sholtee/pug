/********************************************************************************
* TemplateCompilerTests.CompositionCache.cs                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        private static CompilationResult<EmptyModel> CompileWithSource(TemplateCompiler compiler, Dictionary<string, string> sources, string file, string content)
        {
            sources[file] = content;
            return compiler.CompileFile<EmptyModel>(c_entryFile);
        }

        // Both compilations finish before rendering so the first output catches any changes caused by the second compilation.
        private static async Task<(string First, string Second)> RenderBothAsync(CompilationResult<EmptyModel> first, CompilationResult<EmptyModel> second, RenderOptions options)
        {
            return
            (
                await first.RenderDelegate!
                    .RenderStringAsync(EmptyModel.Instance, options)
                    .ConfigureAwait(false),
                await second.RenderDelegate!
                    .RenderStringAsync(EmptyModel.Instance, options)
                    .ConfigureAwait(false)
            );
        }

        [Test]
        public static async Task Compile_RepeatedCompilationShouldUseCurrentSource([Values] bool named)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);
            SourceDocument? document = named ? new SourceDocument("Template.pug") : null;

            Assert.That(compiler.CompileText<EmptyModel>("p First", document).IsSuccess, Is.True);

            Assert.That
            (
                await compiler
                    .CompileText<EmptyModel>("p Second", document)
                    .RenderDelegate!
                    .RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                    .ConfigureAwait(false),
                Is.EqualTo("<p>Second</p>")
            );
        }

        [Test]
        public static async Task CompileFile_ReusedCompilerShouldReadEntryAgainAndReuseIncludedSource()
        {
            Dictionary<string, string> sources = new()
            {
                ["Shared.pug"] = "p Original\n"
            };
            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out Mock<Func<SourceDocument, TextReader>> sourceFactory)
            );

            Assert.That
            (
                await RenderBothAsync
                (
                    CompileWithSource(compiler, sources, c_entryFile, "section\n  include Shared.pug\n"),
                    CompileWithSource(compiler, sources, c_entryFile, "article\n  include Shared.pug\n"),
                    RenderOptions.Default
                ).ConfigureAwait(false),
                Is.EqualTo(("<section><p>Original</p></section>", "<article><p>Original</p></article>"))
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Entry.pug")),
                Times.Exactly(2)
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Shared.pug")),
                Times.Once
            );
        }

        [Test]
        public static async Task CompileFile_RepeatedBlockOverridesShouldLeaveCachedLayoutReusable()
        {
            TemplateCompiler compiler = new
            (
                CreateOptions
                (
                    new Dictionary<string, string>
                    {
                        ["Entry.pug"] = "extends Layout.pug\nblock content\n  p Child\nappend content\n  p Added",
                        ["Other.pug"] = "extends Layout.pug",
                        ["Layout.pug"] = "header\n  block content\n    p Header\nmain\n  block content\n    p Main"
                    },
                    out Mock<Func<SourceDocument, TextReader>> sourceFactory
                )
            );

            Assert.That
            (
                await RenderBothAsync
                (
                    compiler.CompileFile<EmptyModel>("Entry.pug"),
                    compiler.CompileFile<EmptyModel>("Other.pug"),
                    RenderOptions.Default
                ).ConfigureAwait(false),
                Is.EqualTo
                (
                    (
                        "<header><p>Child</p><p>Added</p></header><main><p>Child</p><p>Added</p></main>",
                        "<header><p>Header</p></header><main><p>Main</p></main>"
                    )
                )
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Layout.pug")),
                Times.Once
            );
        }

        [Test]
        public static async Task CompileFile_NewCompilerShouldReadChangedIncludedSource()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Shared.pug\n"
            };
            CompilationOptions options = CreateOptions(sources, out Mock<Func<SourceDocument, TextReader>> sourceFactory);

            Assert.That
            (
                await RenderBothAsync
                (
                    CompileWithSource
                    (
                        new TemplateCompiler(options),
                        sources,
                        "Shared.pug",
                        "p Original\n"
                    ),
                    CompileWithSource
                    (
                        new TemplateCompiler(options),
                        sources,
                        "Shared.pug",
                        "p Changed\n"
                    ),
                    RenderOptions.Default
                ).ConfigureAwait(false),
                Is.EqualTo(("<p>Original</p>", "<p>Changed</p>"))
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Shared.pug")),
                Times.Exactly(2)
            );
        }

        [TestCase("include:identity")]
        [TestCase("include")]
        public static async Task CompileFile_CachedIncludeShouldReuseLiteral(string directive)
        {
            TemplateCompiler compiler = new
            (
                CreateOptions
                (
                    new Dictionary<string, string>
                    {
                        ["Entry.pug"] = "include Shared.pug\n",
                        ["Other.pug"] = "include Shared.pug\n",
                        ["Shared.pug"] = $"{directive} Message.txt\n",
                        ["Message.txt"] = "Shared literal"
                    },
                    out Mock<Func<SourceDocument, TextReader>> sourceFactory
                )
            );

            Assert.That
            (
                await RenderBothAsync
                (
                    compiler.CompileFile<EmptyModel>("Entry.pug"),
                    compiler.CompileFile<EmptyModel>("Other.pug"),
                    RenderOptions.Default.WithFilter
                    (
                        "identity",
                        static request => new ValueTask<string>(request.Content)
                    )
                ).ConfigureAwait(false),
                Is.EqualTo(("Shared literal", "Shared literal"))
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Shared.pug")),
                Times.Once
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Message.txt")),
                Times.Once
            );
        }

        [Test]
        public static async Task CompileFile_NewCompilerShouldReadChangedFilteredLiteral()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Shared.pug\n",
                ["Shared.pug"] = "include:identity Message.txt\n"
            };
            CompilationOptions options = CreateOptions(sources, out Mock<Func<SourceDocument, TextReader>> sourceFactory);

            Assert.That
            (
                await RenderBothAsync
                (
                    CompileWithSource
                    (
                        new TemplateCompiler(options),
                        sources,
                        "Message.txt",
                        "Original literal"
                    ),
                    CompileWithSource
                    (
                        new TemplateCompiler(options),
                        sources,
                        "Message.txt",
                        "Changed literal"
                    ),
                    RenderOptions.Default.WithFilter
                    (
                        "identity",
                        static request => new ValueTask<string>(request.Content)
                    )
                ).ConfigureAwait(false),
                Is.EqualTo(("Original literal", "Changed literal"))
            );
            sourceFactory.Verify
            (
                factory => factory(It.Is<SourceDocument>(document => document.Name == "Message.txt")),
                Times.Exactly(2)
            );
        }
    }
}
