/********************************************************************************
* TemplateCompilerTests.Readers.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        [Test]
        public static void TemplateChecking_ShouldRejectNullReader([Values] bool diagnosticsOnly)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);

            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            {
                _ = diagnosticsOnly switch
                {
                    true => compiler.GetDiagnostics<EmptyModel>((TextReader) null!),
                    false => compiler.Compile<EmptyModel>((TextReader) null!)
                };
            })!;

            Assert.That(exception.ParamName, Is.EqualTo("source"));
        }

        // Both valid input and a duplicate-ID error must leave the caller's reader open.
        // Peek returns -1 for an open reader at EOF, but throws if the compiler disposed it.
        [Test]
        public static void TemplateChecking_ShouldLeaveCallerReaderOpen([Values] bool invalidTemplate, [Values] bool diagnosticsOnly)
        {
            using StringReader source = new(invalidTemplate ? "div#first#second" : "p Text");
            TemplateCompiler compiler = new(TestCompilationOptions.Default);

            TemplateDiagnostics result = diagnosticsOnly switch
            {
                true => compiler.GetDiagnostics<EmptyModel>(source),
                false => compiler.Compile<EmptyModel>(source)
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
            TemplateCompiler compiler = new(TestCompilationOptions.Default);

            TemplateDiagnostics result = (diagnosticsOnly, streamSource) switch
            {
                (true, true) => compiler.GetDiagnostics<EmptyModel>(stream),
                (false, true) => compiler.Compile<EmptyModel>(stream),
                (true, false) => compiler.GetDiagnostics<EmptyModel>(reader),
                _ => compiler.Compile<EmptyModel>(reader)
            };

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
        }
    }
}
