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
        private static RenderBatch PlanBatch(string root, string output, TextWriter diagnostics, params string[] arguments)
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
                diagnostics
            );

            static Option<string[]> Repeated(string name) => new(name) { Arity = ArgumentArity.ZeroOrMore };
        }

        [Test]
        public void Plan_ShouldDeferInputReadsAndOutputCreation()
        {
            string
                output = Path.Combine(_workspace.FullName, "output"),
                template = Path.Combine(_workspace.FullName, "views", "missing.pug"),
                model = Path.Combine(_workspace.FullName, "missing.json");

            PlanBatch(_workspace.FullName, output, TextWriter.Null, "--template", template, "--model-file", model);

            Assert.That(Directory.Exists(output), Is.False);
        }

        [Test]
        public async Task Plan_ShouldBindEachModelAndNameToItsRender()
        {
            DirectoryInfo posts = _workspace.CreateSubdirectory("posts");
            string
                output = Path.Combine(_workspace.FullName, "output"),
                model = Path.Combine(_workspace.FullName, "model.json"),
                next = Path.Combine(posts.FullName, "page.pug"),
                relativeTemplate = Path.GetRelativePath
                (
                    Directory.GetCurrentDirectory(),
                    Template
                );
            await File.WriteAllTextAsync(Template, "p= JsonData.name").ConfigureAwait(false);
            await File.WriteAllTextAsync(model, """{"name":"Lin"}""").ConfigureAwait(false);
            await File.WriteAllTextAsync(next, "h1 Posts").ConfigureAwait(false);

            RenderBatch batch = PlanBatch
            (
                _workspace.FullName,
                output,
                TextWriter.Null,
                "--template",
                relativeTemplate,
                "--model-json",
                """{"name":"Ada"}""",
                "--prettify",
                "--name",
                "inline",
                "--model-file",
                model,
                "--reference",
                "library.dll",
                "--name",
                "from-file.txt",
                "--template",
                next
            );
            TemplateCompiler compiler = new(CompilationOptions.Default);
            await batch.RenderAsync(compiler, RenderOptions.Default, default).ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(await ReadOutput(output, "inline.html").ConfigureAwait(false), Is.EqualTo("<p>Ada</p>"));
                Assert.That(await ReadOutput(output, "from-file.txt").ConfigureAwait(false), Is.EqualTo("<p>Lin</p>"));
                Assert.That(await ReadOutput(output, "posts/page.html").ConfigureAwait(false), Is.EqualTo("<h1>Posts</h1>"));
            }

            static Task<string> ReadOutput(string directory, string name) => File.ReadAllTextAsync
            (
                Path.Combine(directory, name)
            );
        }

        [TestCase("--template")]
        [TestCase("--template", "--prettify")]
        public void Plan_ShouldRequireAnOptionValue(string[] arguments)
        {
            string expected = string.Format(Resources.Culture, Resources.MissingValue, "--template");
            Assert.That
            (
                () => PlanBatch(_workspace.FullName, _workspace.FullName, TextWriter.Null, arguments),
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
                () => PlanBatch(_workspace.FullName, _workspace.FullName, TextWriter.Null, option, "value"),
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
                root = Path.Combine(_workspace.FullName, "views"),
                expected = string.Format(Resources.Culture, Resources.OutsideRoot, Template, root);
            Assert.That
            (
                () => PlanBatch(root, _workspace.FullName, TextWriter.Null, "--template", Template),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected)
            );
        }

        [Test]
        public void Plan_ShouldRejectDuplicateOutputPaths()
        {
            string
                destination = Path.Combine(_workspace.FullName, "page.html"),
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
