/********************************************************************************
* ProgramTests.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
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

        private Mock<TextWriter> _errors = null!;

        private Mock<Func<SourceDocument, TextReader>> _sourceFactory = null!;

        private Program _program = null!;

        private static string TestDirectory => TestContext.CurrentContext.TestDirectory;

        private static string TemplatePath => Path.Combine(TestDirectory, "page.pug");

        private void ExpectOutput(ReadOnlySpan<byte> output)
        {
            string destination = Path.Combine(TestDirectory, "page.html");
            byte[] expected = output.ToArray();
            _writeOutput
                .Setup(write => write(destination, expected))
                .Verifiable(Times.Once);
        }

        private Task<int> RunWithTemplateAsync(string source, params string[] options)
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

            return _program.RunAsync(["--root", TestDirectory, "--template", TemplatePath, "--output-directory", TestDirectory, .. options]);
        }

        [SetUp]
        public void SetUp()
        {
            _writeOutput = new Mock<Action<string, byte[]>>(MockBehavior.Strict);
            _loadAssembly = new Mock<Func<string, Assembly>>(MockBehavior.Strict);
            _errors = new Mock<TextWriter>(MockBehavior.Loose);
            _sourceFactory = new Mock<Func<SourceDocument, TextReader>>(MockBehavior.Strict);
            _program = new Program
            (
                (path, bytes) => _writeOutput.Object
                (
                    path,
                    bytes.ToArray()
                ),
                _loadAssembly.Object,
                _errors.Object,
                _sourceFactory.Object
            );
        }

        [Test]
        public async Task RunAsync_ShouldWriteRenderedTemplate()
        {
            ExpectOutput("<p>Hello</p>"u8);

            int result = await RunWithTemplateAsync("p Hello")
                .ConfigureAwait(false);

            Assert.That(result, Is.Zero);
            _writeOutput.Verify();
            _errors.VerifyNoOtherCalls();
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
            int result = await _program
                .RunAsync([supplied, "."])
                .ConfigureAwait(false);

            Assert.That(result, Is.Not.Zero);
            _errors.Verify
            (
                errors => errors.WriteLine
                (
                    It.IsRegex(missing)
                ),
                Times.Once()
            );
        }

        [Test]
        public async Task RunAsync_ShouldReportCompilationFailures()
        {
            int result = await RunWithTemplateAsync("p= MissingValue")
                .ConfigureAwait(false);

            Assert.That(result, Is.EqualTo(-1));
            _errors.Verify
            (
                errors => errors.WriteLine
                (
                    It.IsRegex("CS0103:.*MissingValue")
                ),
                Times.Once()
            );
            _errors.Verify
            (
                errors => errors.WriteAsync($"{TemplatePath}: {Resources.CompilationFailed}"),
                Times.Once()
            );
        }
    }
}
