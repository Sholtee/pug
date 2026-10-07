/********************************************************************************
* TemplateCompilerTests.LanguageVersion.cs                                      *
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
    using Exceptions;
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        #region Private
        private const string c_statementTemplate = "- string text = new('x', 3);\np= text";

        private enum EntryPoint
        {
            Text,
            Stream,
            File
        }

        private static async Task<string> CompileAndRender(TemplateCompiler compiler, string source, EntryPoint entryPoint)
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using MemoryStream
                input = new(Encoding.UTF8.GetBytes(source)),
                output = new();

            RenderDelegate render = entryPoint switch
            {
                EntryPoint.Stream => compiler.Compile(input, document),
                EntryPoint.File => compiler.CompileFile(document.FilePath!),
                _ => compiler.CompileText(source, document)
            };
            await render(output, new RenderingOptions()).ConfigureAwait(false);

            return Encoding.UTF8.GetString(output.ToArray());
        }
        #endregion

        [TestCase(c_statementTemplate, "8.0", "9.0", "<p>xxx</p>")]
        [TestCase("p= 1 is > 0 ? \"yes\" : \"no\"", "8.0", "9.0", "<p>yes</p>")]
        [TestCase("p= \"\"\"xxx\"\"\"", "10.0", "11.0", "<p>xxx</p>")]
        public static async Task CompileText_FeatureShouldRequireItsLanguageVersion(string source, string olderVersion, string requiredVersion, string expected)
        {
            TemplateCompiler
                older = new(TestCompilationOptions.Default with { LanguageVersion = olderVersion }),
                supported = new(TestCompilationOptions.Default with { LanguageVersion = requiredVersion });

            Assert.ThrowsAsync<SourceException>(() => CompileAndRender(older, source, EntryPoint.Text));

            string html = await CompileAndRender(supported, source, EntryPoint.Text).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [Test]
        public static async Task CompileText_DefaultLanguageVersionShouldSupportModernSyntax()
        {
            string html = await CompileAndRender(new TemplateCompiler(TestCompilationOptions.Default), c_statementTemplate, EntryPoint.Text).ConfigureAwait(false);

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
            CompilationOptions options = TestCompilationOptions.Default with
            {
                LanguageVersion = "8.0",
                SourceFactory = document => new StringReader(sources[Path.GetFileName(document.FilePath!)])
            };

            Assert.ThrowsAsync<SourceException>(() => CompileAndRender(new TemplateCompiler(options), entry, EntryPoint.File));

            string html = await CompileAndRender(new TemplateCompiler(options with { LanguageVersion = "9.0" }), entry, EntryPoint.File).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }
    }
}
