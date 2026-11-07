/********************************************************************************
* TemplateCompilerTests.RawIncludes.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    internal static partial class TemplateCompilerTests
    {
        [TestCase("Partial.html", "<strong title=\"A & B\">#{Missing} !{Missing} #[b Missing]</strong>")]
        [TestCase("Partial.css", "h1 { color: red; }\n  p::before { content: \"<&>\"; }\n")]
        [TestCase("Partial.js", "if (a < b && b > 0) {\r\n\tconsole.log(\"#{Missing}\");\r\n}\r\n")]
        [TestCase("Partial.txt", "\r\n  first\rsecond\n\tlast  ")]
        [TestCase("Partial.txt", "")]
        [TestCase("Partial.txt", "using Missing.Namespace\nextends Missing.pug\ninclude Missing.pug\nblock content\n  p #{Missing}")]
        [TestCase("Partial.template", "p This stays literal")]
        [TestCase("Partial.pug.txt", "p This stays literal")]
        [TestCase("Partial.PUG", "p This stays literal")]
        public static async Task CompileFile_NonPugIncludeShouldPreserveLiteralContent(string fileName, string content)
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = $"main\n  include {fileName}\n  p After\np Outside",
                [fileName] = content
            };
            TemplateCompiler compiler = new(CreateOptions(sources, out _));

            string html = await compiler.CompileFile<EmptyModel>("Entry.pug").RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo($"<main>{content}<p>After</p></main><p>Outside</p>"));
        }

        [TestCase("Partial")]
        [TestCase("Partial.pug")]
        public static async Task CompileFile_PugIncludeShouldRenderTemplate(string reference)
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = $"include {reference}",
                ["Partial.pug"] = "p Parsed"
            };
            TemplateCompiler compiler = new(CreateOptions(sources, out _));

            string html = await compiler.CompileFile<EmptyModel>("Entry.pug").RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Parsed</p>"));
        }

        [Test]
        public static async Task CompileFile_NonPugEntryAndLayoutShouldRenderTemplates()
        {
            Dictionary<string, string> sources = new()
            {
                ["Entry.template"] = "extends Layout.txt\nblock content\n  p Parsed",
                ["Layout.txt"] = "main\n  block content"
            };
            TemplateCompiler compiler = new(CreateOptions(sources, out _));

            string html = await compiler.CompileFile<EmptyModel>("Entry.template").RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<main><p>Parsed</p></main>"));
        }
    }
}
