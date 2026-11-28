/********************************************************************************
* RenderBatchTests.Plan.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.CommandLine;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compiler.Tests
{
    using Compilation;
    using Properties;

    internal sealed partial class RenderBatchTests
    {
        private RenderBatch PlanBatch(string root, string output, TextWriter diagnostics, params string[] arguments)
        {
            RootCommand command = new()
            {
                Repeated("--template"),
                Repeated("--name"),
                Repeated("--model-json"),
                Repeated("--model-file"),
                new Option<string>("--reference"),
                new Option<bool>("--prettify")
            };
            return RenderBatch.Plan
            (
                command.Parse(arguments).Tokens,
                root,
                output,
                diagnostics,
                // Capture the bytes so the mock can verify them after the callback returns.
                (destination, bytes) => _flushOutput.Object
                (
                    destination,
                    bytes.ToArray()
                )
            );

            static Option<string[]> Repeated(string name) => new(name) { Arity = ArgumentArity.ZeroOrMore };
        }

        [Test]
        public void Plan_ShouldDeferInputReadsAndOutputCreation()
        {
            string
                output = Path.Combine(Root, "output"),
                template = Path.Combine(Root, "views", "missing.pug"),
                model = Path.Combine(Root, "missing.json");

            PlanBatch(Root, output, TextWriter.Null, "--template", template, "--model-file", model);

            _flushOutput.VerifyNoOtherCalls();
        }

        [Test]
        public async Task Plan_ShouldBindEachModelAndNameToItsRender()
        {
            string
                output = Path.Combine(Root, "output"),
                next = Path.Combine(Root, "posts", "page.pug"),
                relativeTemplate = Path.GetRelativePath(Environment.CurrentDirectory, Template);

            RenderBatch batch = PlanBatch
            (
                Root,
                output,
                TextWriter.Null,
                "--template",
                relativeTemplate,
                "--model-json",
                """{"name":"Ada"}""",
                "--prettify",
                "--name",
                "inline",
                "--model-json",
                """{"name":"Lin"}""",
                "--reference",
                "library.dll",
                "--name",
                "second.txt",
                "--template",
                next
            );
            TemplateCompiler compiler = new
            (
                CompilationOptions.Default with
                {
                    SourceFactory = document => new StringReader(document.FilePath == Template ? "p= JsonData.name" : "h1 Posts")
                }
            );
            await batch.RenderAsync(compiler, RenderOptions.Default, default).ConfigureAwait(false);

            VerifyOutput(output, "inline.html", "<p>Ada</p>");
            VerifyOutput(output, "second.txt", "<p>Lin</p>");
            VerifyOutput(output, "posts/page.html", "<h1>Posts</h1>");
            _flushOutput.VerifyNoOtherCalls();
        }

        [TestCase("--template")]
        [TestCase("--template", "--prettify")]
        public void Plan_ShouldRequireAnOptionValue(params string[] arguments)
        {
            string expected = string.Format(Resources.Culture, Resources.MissingValue, "--template");
            Assert.That
            (
                () => PlanBatch(Root, Root, TextWriter.Null, arguments),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected)
            );
        }

        [TestCase("--name")]
        [TestCase("--model-json")]
        [TestCase("--model-file")]
        public void Plan_ShouldRequireAPrecedingTemplate(string option)
        {
            string expected = string.Format(Resources.Culture, Resources.RequiresTemplate, option);
            Assert.That
            (
                () => PlanBatch(Root, Root, TextWriter.Null, option, "value"),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected)
            );
        }

        [Test]
        public void Plan_ShouldRejectTwoNamesForOneRender() => Assert.That
        (
            () => Plan("--name", "first", "--name", "second"),
            Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(Resources.DuplicateName)
        );

        [TestCase("--model-json")]
        [TestCase("--model-file")]
        public void Plan_ShouldRejectAModelAfterAModelFreeName(string option) => Assert.That
        (
            () => Plan("--model-json", "{}", "--template", Template, "--name", "first", option, "value"),
            Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(Resources.ModelAfterName)
        );

        [TestCase(" ")]
        [TestCase("folder/file")]
        [TestCase(@"folder\file")]
        public void Plan_ShouldRejectInvalidOutputNames(string name)
        {
            string expected = string.Format(Resources.Culture, Resources.InvalidName, name);
            Assert.That
            (
                () => Plan("--name", name),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected)
            );
        }

        [Test]
        public void Plan_ShouldRejectTemplatesOutsideTheRoot()
        {
            string
                root = Path.Combine(Root, "views"),
                expected = string.Format(Resources.Culture, Resources.OutsideRoot, Template, root);
            Assert.That
            (
                () => PlanBatch(root, Root, TextWriter.Null, "--template", Template),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected)
            );
        }

        [Test]
        public void Plan_ShouldRejectDuplicateOutputPaths()
        {
            string
                destination = Path.Combine(Root, "page.html"),
                expected = string.Format(Resources.Culture, Resources.OutputCollision, destination);
            Assert.That
            (
                // Plan already includes page.pug, so passing it again gives both renders the default output page.html.
                () => Plan("--template", Template),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected)
            );
        }
    }
}
