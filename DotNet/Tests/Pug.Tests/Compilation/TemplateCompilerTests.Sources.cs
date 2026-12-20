/********************************************************************************
* TemplateCompilerTests.Sources.cs                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Text;

using Moq;
using Moq.Protected;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        [Test]
        public static void GetDiagnosticsText_ShouldRejectNullSource()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                s_compiler.GetDiagnosticsText<EmptyModel>(null!);
            });
        }

        [Test]
        public static void GetDiagnostics_ShouldRejectNullStream()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                s_compiler.GetDiagnostics<EmptyModel>((Stream) null!);
            });
        }

        // An unconfigured stream mock reports CanRead = false, exercising validation before any read.
        [Test]
        public static void GetDiagnostics_ShouldRejectUnreadableStream()
        {
            Mock<Stream> source = new();

            Assert.Throws<ArgumentException>(() =>
            {
                s_compiler.GetDiagnostics<EmptyModel>(source.Object);
            });
        }

        [Test]
        public static void TemplateChecking_ShouldRejectNullReader([Values] bool diagnosticsOnly)
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            {
                _ = diagnosticsOnly switch
                {
                    true => s_compiler.GetDiagnostics<EmptyModel>((TextReader) null!),
                    false => s_compiler.Compile<EmptyModel>((TextReader) null!)
                };
            })!;

            Assert.That(exception.ParamName, Is.EqualTo("source"));
        }

        [TestCase(null, typeof(ArgumentNullException))]
        [TestCase("", typeof(ArgumentException))]
        public static void GetDiagnosticsFile_ShouldRejectInvalidPath(string? path, Type exceptionType)
        {
            Assert.Throws(exceptionType, () =>
            {
                s_compiler.GetDiagnosticsFile<EmptyModel>(path!);
            });
        }

        [Test]
        public static void Compile_StreamShouldCompileAndLeaveSourceOpen()
        {
            using MemoryStream source = new
            (
                Encoding.UTF8.GetBytes("p Stream")
            );

            AsyncRenderDelegate<EmptyModel> render = s_compiler.Compile<EmptyModel>(source).RenderDelegate!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(render, Is.Not.Null);
                    Assert.That(source.CanRead, Is.True);
                }
            );
        }

        // Duplicate IDs cause a template error without a stream failure, so CanRead checks whether
        // the caller's stream remains open on the diagnostic-failure path.
        [Test]
        public static void GetDiagnostics_ShouldLeaveSourceOpenForInvalidTemplate()
        {
            using MemoryStream source = new
            (
                Encoding.UTF8.GetBytes("div#first#second")
            );

            TemplateDiagnostics result = s_compiler.GetDiagnostics<EmptyModel>(source);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(source.CanRead, Is.True);
            });
        }

        // Both valid input and a duplicate-ID error must leave the caller's reader open.
        // Peek returns -1 for an open reader at EOF, but throws if the compiler disposed it.
        [Test]
        public static void TemplateChecking_ShouldLeaveCallerReaderOpen([Values] bool invalidTemplate, [Values] bool diagnosticsOnly)
        {
            using StringReader source = new(invalidTemplate ? "div#first#second" : "p Text");

            TemplateDiagnostics result = diagnosticsOnly switch
            {
                true => s_compiler.GetDiagnostics<EmptyModel>(source),
                false => s_compiler.Compile<EmptyModel>(source)
            };

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.EqualTo(!invalidTemplate));
                Assert.That(source.Peek(), Is.EqualTo(-1));
            });
        }

        // The caller skips the invalid "?" line before passing the stream or reader to the compiler.
        // Success proves that only the remaining valid template is read.
        [Test]
        public static void TemplateChecking_ShouldReadFromCurrentSourcePosition([Values] bool diagnosticsOnly, [Values] bool streamSource)
        {
            const string c_template = "?\np Text";
            using MemoryStream stream = new(Encoding.UTF8.GetBytes(c_template));
            using StringReader reader = new(c_template);
            stream.Position = 2;
            reader.ReadLine();

            TemplateDiagnostics result = (diagnosticsOnly, streamSource) switch
            {
                (true, true) => s_compiler.GetDiagnostics<EmptyModel>(stream),
                (false, true) => s_compiler.Compile<EmptyModel>(stream),
                (true, false) => s_compiler.GetDiagnostics<EmptyModel>(reader),
                _ => s_compiler.Compile<EmptyModel>(reader)
            };

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
        }

        // File entry points acquire the reader through SourceFactory, making the compiler responsible
        // for disposing it after either a successful check or a duplicate-ID error.
        [Test]
        public static void TemplateChecking_ShouldDisposeOwnedFileReader([Values] bool invalidTemplate, [Values] bool diagnosticsOnly)
        {
            Mock<StringReader> reader = new(invalidTemplate ? "div#first#second" : "p Text") { CallBase = true };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup
                (
                    factory => factory(It.IsAny<SourceDocument>())
                )
                .Returns(reader.Object);
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    SourceFactory = sourceFactory.Object
                }
            );

            TemplateDiagnostics result = diagnosticsOnly switch
            {
                true => compiler.GetDiagnosticsFile<EmptyModel>("Entry.pug"),
                false => compiler.CompileFile<EmptyModel>("Entry.pug")
            };

            Assert.That(result.IsSuccess, Is.EqualTo(!invalidTemplate));
            reader
                .Protected()
                .Verify
                (
                    "Dispose",
                    Times.Once(),
                    true,
                    true
                );
        }

        [Test]
        public static void TemplateChecking_ShouldPropagateEntryFileFailure([Values] bool diagnosticsOnly)
        {
            IOException expected = new("Source unavailable");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup
                (
                    factory => factory(It.IsAny<SourceDocument>())
                )
                .Throws(expected);
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    SourceFactory = sourceFactory.Object
                }
            );

            IOException actual = Assert.Throws<IOException>(() =>
            {
                if (diagnosticsOnly)
                    compiler.GetDiagnosticsFile<EmptyModel>("Entry.pug");
                else
                    compiler.CompileFile<EmptyModel>("Entry.pug");
            })!;

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void TemplateChecking_ShouldPropagateStreamReadFailure([Values] bool diagnosticsOnly)
        {
            IOException expected = new("Source unavailable");
            Mock<Stream> source = new() { CallBase = true };
            source
                .SetupGet(stream => stream.CanRead)
                .Returns(true);
            source
                .Setup
                (
                    stream => stream.Read
                    (
                        It.IsAny<byte[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                )
                .Throws(expected);

            IOException actual = Assert.Throws<IOException>(() =>
            {
                if (diagnosticsOnly)
                    s_compiler.GetDiagnostics<EmptyModel>(source.Object);
                else
                    s_compiler.Compile<EmptyModel>(source.Object);
            })!;

            Assert.That(actual, Is.SameAs(expected));
        }
    }
}
