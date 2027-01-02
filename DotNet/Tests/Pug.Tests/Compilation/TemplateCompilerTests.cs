/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    [TestFixture]
    internal static partial class TemplateCompilerTests
    {
        #region Private
        private const string c_entryFile = "Entry.pug";

        // Default-option scenarios share metadata while referenced sources remain unchanged.
        private static readonly TemplateCompiler s_compiler = new(TestCompilationOptions.Default);

        private static CompilationOptions CreateOptions(Dictionary<string, string> sources, out Mock<Func<SourceDocument, TextReader>> sourceFactory)
        {
            sourceFactory = new Mock<Func<SourceDocument, TextReader>>(MockBehavior.Strict);
            sourceFactory
                .Setup
                (
                    factory => factory(It.IsAny<SourceDocument>())
                )
                .Returns
                (
                    (SourceDocument document) => new StringReader
                    (
                        sources[Path.GetFileName(document.FilePath!)]
                    )
                );

            return TestCompilationOptions.Default with
            {
                SourceFactory = sourceFactory.Object
            };
        }

        private static CompilationOptions CreateEntryOptions(string source) => CreateOptions
        (
            new Dictionary<string, string>
            {
                [c_entryFile] = source
            },
            out _
        );

        private static Mock<IAssemblyLoader> CreateLoaderMock()
        {
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader
                .Setup
                (
                    instance => instance.Resolve
                    (
                        It.IsAny<Assembly>(),
                        It.IsAny<AssemblyName>()
                    )
                )
                .Returns
                (
                    (Assembly context, AssemblyName name) => TestCompilationOptions.Default.AssemblyLoader.Resolve(context, name)
                );
            return loader;
        }

        private static TemplateDiagnostics Query<TModel>(TemplateCompiler compiler, string source, EntryPoint entryPoint, CancellationToken cancellationToken = default)
            where TModel : notnull
        {
            SourceDocument document = new
            (
                c_entryFile,
                Path.GetFullPath(c_entryFile)
            );
            using MemoryStream input = new
            (
                Encoding.UTF8.GetBytes(source)
            );
            using StringReader reader = new(source);

            return entryPoint switch
            {
                EntryPoint.Stream => compiler.GetDiagnostics<TModel>(input, document, cancellationToken),
                EntryPoint.File => compiler.GetDiagnosticsFile<TModel>(document.FilePath!, cancellationToken),
                EntryPoint.Reader => compiler.GetDiagnostics<TModel>(reader, document, cancellationToken),
                _ => compiler.GetDiagnosticsText<TModel>(source, document, cancellationToken)
            };
        }
        #endregion

        internal enum EntryPoint
        {
            Text,
            Stream,
            File,
            Reader
        }

        [TestCase("svg", true, ".svg")]
        [TestCase("doctype plist", true, ".plist")]
        [TestCase("plist", true, ".plist")]
        [TestCase("doctype xml\nplist", true, ".plist")]
        [TestCase("p", true, ".html")]
        [TestCase("svg#first#second", false, null)]
        [TestCase("svg= Missing", false, null)]
        public static void CompileText_ShouldReportOutputExtensionOnlyOnSuccess(string source, bool success, string? expected)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(source);

            Assert.That(result.IsSuccess, Is.EqualTo(success));
            Assert.That(result.OutputExtension, Is.EqualTo(expected));
        }

        [Test]
        public static void TemplateChecking_ShouldValidateFilePathBeforeCancellation([Values] bool diagnosticsOnly)
        {
            CancellationToken cancellation = new(canceled: true);

            Assert.Throws<ArgumentException>(() =>
            {
                _ = diagnosticsOnly switch
                {
                    true => s_compiler.GetDiagnosticsFile<EmptyModel>(string.Empty, cancellation),
                    false => s_compiler.CompileFile<EmptyModel>(string.Empty, cancellation)
                };
            });
        }

        [Test]
        public static void Compile_ShouldPropagateCancellation([Values] EntryPoint entryPoint)
        {
            const string c_source = "p Text";
            CancellationToken cancellationToken = new(canceled: true);
            TemplateCompiler compiler = new
            (
                CreateOptions([], out Mock<Func<SourceDocument, TextReader>> sourceFactory)
            );
            using MemoryStream source = new
            (
                Encoding.UTF8.GetBytes(c_source)
            );
            using StringReader reader = new(c_source);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() =>
            {
                _ = entryPoint switch
                {
                    EntryPoint.Stream => compiler.Compile<EmptyModel>(source, cancellationToken: cancellationToken),
                    EntryPoint.File => compiler.CompileFile<EmptyModel>(c_entryFile, cancellationToken),
                    EntryPoint.Reader => compiler.Compile<EmptyModel>(reader, cancellationToken: cancellationToken),
                    _ => compiler.CompileText<EmptyModel>(c_source, cancellationToken: cancellationToken)
                };
            })!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void GetDiagnostics_ShouldPropagateCancellation([Values] EntryPoint entryPoint)
        {
            const string c_source = "p Text";
            CancellationToken cancellationToken = new(canceled: true);
            TemplateCompiler compiler = new
            (
                CreateOptions([], out Mock<Func<SourceDocument, TextReader>> sourceFactory)
            );

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => Query<EmptyModel>(compiler, c_source, entryPoint, cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
            sourceFactory.VerifyNoOtherCalls();
        }
    }
}
