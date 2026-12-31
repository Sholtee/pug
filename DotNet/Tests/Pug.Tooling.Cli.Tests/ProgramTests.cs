/********************************************************************************
* ProgramTests.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tooling.Cli.Tests
{
    using Properties;

    using static Tooling.Tests.FilterProviderTypes;

    [TestFixture]
    internal sealed class ProgramTests
    {
        private Mock<Func<string, byte[], int, Task>> _writeOutput = null!;

        private Mock<Func<string, Assembly>> _loadAssembly = null!;

        private Mock<Func<SourceDocument, TextReader>> _sourceFactory = null!;

        private static string TestDirectory => TestContext.CurrentContext.TestDirectory;

        private static string TemplatePath => Path.Combine(TestDirectory, "page.pug");

        private Program CreateProgram(TextWriter stdout, TextWriter errors) => new
        (
            _writeOutput.Object,
            _loadAssembly.Object,
            stdout,
            errors,
            _sourceFactory.Object
        );

        private void ExpectOutput(ReadOnlySpan<byte> output)
        {
            string destination = Path.Combine(TestDirectory, "page.html");
            byte[] expected = output.ToArray();
            _writeOutput
                .Setup
                (
                    write => write
                    (
                        destination,
                        It.Is<byte[]>(buffer => buffer.Take(expected.Length).SequenceEqual(expected)),
                        expected.Length
                    )
                )
                .Returns(Task.CompletedTask)
                .Verifiable(Times.Once);
        }

        private void SetUpSource(string path, string source) => _sourceFactory
            .Setup
            (
                open => open
                (
                    It.Is<SourceDocument>(document => document.FilePath == path)
                )
            )
            .Returns(() => new StringReader(source));

        private Task<int> RunWithTemplateAsync(Program program, string source, params string[] options)
        {
            SetUpSource(TemplatePath, source);
            return program.RunAsync(["--root", TestDirectory, "--template", TemplatePath, "--output-directory", TestDirectory, .. options]);
        }

        [SetUp]
        public void SetUp()
        {
            _writeOutput = new Mock<Func<string, byte[], int, Task>>(MockBehavior.Strict);
            _loadAssembly = new Mock<Func<string, Assembly>>(MockBehavior.Strict);
            _sourceFactory = new Mock<Func<SourceDocument, TextReader>>(MockBehavior.Strict);
        }

        [Test]
        public async Task RunAsync_ShouldWriteRenderedTemplate()
        {
            using StringWriter
                stdout = new(CultureInfo.InvariantCulture),
                errors = new(CultureInfo.InvariantCulture);

            ExpectOutput("<p>Hello</p>"u8);

            int result = await RunWithTemplateAsync
            (
                CreateProgram(stdout, errors),
                "p Hello"
            )
            .ConfigureAwait(false);

            Assert.That(result, Is.Zero);
            _writeOutput.Verify();
            Assert.That
            (
                stdout.ToString(),
                Is.EqualTo
                (
                    $"{Spinner.SuccessMarker} Compiling '{TemplatePath}'{stdout.NewLine}" +
                    $"{Spinner.SuccessMarker} Rendering '{Path.Combine(TestDirectory, "page.html")}'{stdout.NewLine}"
                )
            );
            Assert.That(errors.ToString(), Is.Empty);
        }

        // The reference is a real assembly. Only the provider path is resolved by the injected loader.
        [Test]
        public async Task RunAsync_ShouldRenderWithTheSpecifiedProviderAndReference()
        {
            string provider = Path.Combine(TestDirectory, "provider.dll");
            _loadAssembly
                .Setup(load => load(provider))
                .Returns(typeof(UpperProvider).Assembly);

            ExpectOutput("  MIXED<p>Assert</p>"u8);

            int result = await RunWithTemplateAsync
            (
                CreateProgram(TextWriter.Null, TextWriter.Null),
                ":upper\n  mixed\np= nameof(NUnit.Framework.Assert)",
                "--reference",
                typeof(Assert).Assembly.Location,
                "--filter-provider",
                $"{provider}, {typeof(UpperProvider).FullName}"
            )
            .ConfigureAwait(false);

            Assert.That(result, Is.Zero);
            _writeOutput.Verify();
        }

        [TestCase("--template", "--output-directory")]
        [TestCase("--output-directory", "--template")]
        public async Task RunAsync_ShouldReportMissingRequiredOption(string supplied, string missing)
        {
            using StringWriter errors = new(CultureInfo.InvariantCulture);

            int result = await CreateProgram(TextWriter.Null, errors)
                .RunAsync([supplied, "."])
                .ConfigureAwait(false);

            Assert.That(result, Is.Not.Zero);
            Assert.That(errors.ToString(), Does.Contain(missing));
        }

        [Test]
        public async Task RunAsync_ShouldReportCancellationBeforePlanning()
        {
            using StringWriter errors = new(CultureInfo.InvariantCulture);
            CancellationToken cancellation = new(canceled: true);

            // Planning would reject two names for the same render.
            int result = await CreateProgram(TextWriter.Null, errors)
                .RunAsync
                (
                    [
                        "--root", TestDirectory,
                        "--template", TemplatePath,
                        "--name", "first",
                        "--name", "second",
                        "--output-directory", TestDirectory
                    ],
                    cancellation
                )
                .ConfigureAwait(false);

            Assert.That(result, Is.EqualTo(-1));
            Assert.That(errors.ToString(), Is.EqualTo(new OperationCanceledException(cancellation).Message));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task RunAsync_ShouldReportCancellationAsAnError(bool cancelCommand)
        {
            using CancellationTokenSource cancellation = new();
            OperationCanceledException error = new("Template source canceled.", cancellation.Token);
            using StringWriter errors = new(CultureInfo.InvariantCulture);
            _sourceFactory
                .Setup
                (
                    open => open(It.IsAny<SourceDocument>())
                )
                .Callback(cancellation.Cancel)
                .Throws(error);

            int result = await CreateProgram(TextWriter.Null, errors)
                .RunAsync
                (
                    [
                        "--template", TemplatePath,
                        "--output-directory", TestDirectory
                    ],
                    cancelCommand ? cancellation.Token : CancellationToken.None
                )
                .ConfigureAwait(false);

            Assert.That(result, Is.EqualTo(-1));
            Assert.That(errors.ToString(), Is.EqualTo(error.Message));
        }

        [Test]
        public async Task RunAsync_ShouldReportCompilationFailures()
        {
            using StringWriter
                stdOut = new(CultureInfo.InvariantCulture),
                stdErr = new(CultureInfo.InvariantCulture);

            SetUpSource
            (
                Path.Combine(TestDirectory, "layout.pug"),
                "include partial.pug"
            );
            SetUpSource
            (
                Path.Combine(TestDirectory, "partial.pug"),
                "p= FirstMissing\np= SecondMissing"
            );

            int result = await RunWithTemplateAsync
            (
                CreateProgram(stdOut, stdErr),
                "extends layout.pug",
                "--model-json",
                "{}"
            )
            .ConfigureAwait(false);

            string[] lines = stdOut
                .ToString()
                .Split(stdOut.NewLine, StringSplitOptions.RemoveEmptyEntries);

            Assert.That(result, Is.EqualTo(-1));
            Assert.That(lines, Has.Length.EqualTo(3));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lines[0], Is.EqualTo($"{Spinner.FailureMarker} Compiling '{TemplatePath}'"));
                    Assert.That(lines[1], Does.StartWith("    - partial.pug(1,4): Error CS0103:").And.Contain("FirstMissing"));
                    Assert.That(lines[2], Does.StartWith("    - partial.pug(2,4): Error CS0103:").And.Contain("SecondMissing"));
                    Assert.That(stdErr.ToString().TrimEnd(), Is.EqualTo($"{TemplatePath}: {Resources.CompilationFailed}"));
                }
            );
        }
    }
}
