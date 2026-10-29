/********************************************************************************
* TemplateCompilerTests.Readers.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        [Test]
        public static void TemplateChecking_ShouldRejectNullReader([Values] bool diagnosticsOnly, [Values] bool generic)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);

            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            {
                _ = (diagnosticsOnly, generic) switch
                {
                    (true, true) => compiler.GetDiagnostics<TemplateData>((TextReader) null!),
                    (true, false) => compiler.GetDiagnostics((TextReader) null!),
                    (false, true) => compiler.Compile<TemplateData>((TextReader) null!),
                    _ => compiler.Compile((TextReader) null!)
                };
            })!;

            Assert.That(exception.ParamName, Is.EqualTo("source"));
        }

        // Both valid input and a duplicate-ID error must leave the caller's reader open.
        // Peek returns -1 for an open reader at EOF, but throws if the compiler disposed it.
        [Test]
        public static void TemplateChecking_ShouldLeaveCallerReaderOpen([Values] bool invalidTemplate, [Values] bool diagnosticsOnly, [Values] bool generic)
        {
            using StringReader source = new(invalidTemplate ? "div#first#second" : "p Text");
            TemplateCompiler compiler = new(TestCompilationOptions.Default);

            TemplateDiagnostics result = (diagnosticsOnly, generic) switch
            {
                (true, true) => compiler.GetDiagnostics<TemplateData>(source),
                (true, false) => compiler.GetDiagnostics(source),
                (false, true) => compiler.Compile<TemplateData>(source),
                _ => compiler.Compile(source)
            };

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.EqualTo(!invalidTemplate));
                Assert.That(source.Peek(), Is.EqualTo(-1));
            });
        }

        // The caller consumes the invalid "?" line before passing the reader to the compiler.
        // Success proves that only the remaining valid template is read.
        [Test]
        public static void TemplateChecking_ShouldReadFromCurrentReaderPosition([Values] bool diagnosticsOnly, [Values] bool generic)
        {
            using StringReader source = new("?\np Text");
            source.ReadLine();
            TemplateCompiler compiler = new(TestCompilationOptions.Default);

            TemplateDiagnostics result = (diagnosticsOnly, generic) switch
            {
                (true, true) => compiler.GetDiagnostics<TemplateData>(source),
                (true, false) => compiler.GetDiagnostics(source),
                (false, true) => compiler.Compile<TemplateData>(source),
                _ => compiler.Compile(source)
            };

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
        }
    }
}
