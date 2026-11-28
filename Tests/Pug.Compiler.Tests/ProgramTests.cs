/********************************************************************************
* ProgramTests.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compiler.Tests
{
    using Properties;

    using static Pug.Tests.FilterProviderTypes;

    [TestFixture]
    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "NUnit constructs the fixture.")]
    internal sealed class ProgramTests
    {
        private Mock<Action<string, byte[]>> _writeOutput = null!;

        private Mock<Func<string, Assembly>> _loadAssembly = null!;

        private Mock<Func<SourceDocument, TextReader>> _sourceFactory = null!;

        private static string TestDirectory => TestContext.CurrentContext.TestDirectory;

        private static string TemplatePath => Path.Combine(TestDirectory, "page.pug");

        private Program CreateProgram(TextWriter stdout, TextWriter errors) => new
        (
            (path, bytes) => _writeOutput.Object
            (
                path,
                bytes.ToArray()
            ),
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
                .Setup(write => write(destination, expected))
                .Verifiable(Times.Once);
        }

        private Task<int> RunWithTemplateAsync(Program program, string source, params string[] options)
        {
            _sourceFactory
                .Setup
                (
                    open => open
                    (
                        It.Is<SourceDocument>(document => document.FilePath == TemplatePath)
                    )
                )
                .Returns(() => new StringReader(source));

            return program.RunAsync(["--root", TestDirectory, "--template", TemplatePath, "--output-directory", TestDirectory, .. options]);
        }

        [SetUp]
        public void SetUp()
        {
            _writeOutput = new Mock<Action<string, byte[]>>(MockBehavior.Strict);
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
                    $"{Spinner.SuccessMarker} Compiling: \"{TemplatePath}\"{stdout.NewLine}" +
                    $"{Spinner.SuccessMarker} Rendering: \"{Path.Combine(TestDirectory, "page.html")}\"{stdout.NewLine}"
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
        public async Task RunAsync_ShouldReportCompilationFailures()
        {
            using StringWriter
                stdout = new(CultureInfo.InvariantCulture),
                stderr = new(CultureInfo.InvariantCulture);

            int result = await RunWithTemplateAsync
            (
                CreateProgram(stdout, stderr),
                "p= MissingValue"
            )
            .ConfigureAwait(false);

            Assert.That(result, Is.EqualTo(-1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(stdout.ToString(), Does.Match("CS0103:.*MissingValue"));
                    Assert.That(stderr.ToString().TrimEnd(), Is.EqualTo($"{TemplatePath}: {Resources.CompilationFailed}"));
                }
            );
        }
    }
}
