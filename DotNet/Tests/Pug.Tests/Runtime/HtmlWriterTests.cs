/********************************************************************************
* HtmlWriterTests.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Text;
using System.Threading;
using System.Xml;

using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed class HtmlWriterTests
    {
        private static string Render(Action<HtmlWriter> render)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("element");
                render(htmlWriter);
                htmlWriter.WriteFullEndElement();
            }

            return Encoding.UTF8.GetString(output.ToArray());
        }

        public static IEnumerable<TestCaseData> ReportedOutputFailureCases
        {
            get
            {
                yield return Create
                (
                    nameof(HtmlWriter.WriteRaw),
                    static writer => writer.WriteRaw
                    (
                        new string('x', 8192)
                    ),
                    stream => stream.Write
                    (
                        It.IsAny<byte[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                );
                yield return Create
                (
                    nameof(HtmlWriter.Flush),
                    static writer => writer.Flush(),
                    stream => stream.Flush()
                );

                static TestCaseData Create(string operation, Action<HtmlWriter> invoke, Expression<Action<Stream>> failureOperation) => new TestCaseData(invoke, failureOperation)
                    .SetName($"{nameof(Close_ShouldNotRethrowReportedOutputFailure)}({operation})");
            }
        }

        // Fail during a regular write or flush before closing. Cleanup must neither replay the reported
        // exception nor retry output, including when the using scope disposes the already closed writer.
        [TestCaseSource(nameof(ReportedOutputFailureCases))]
        public static void Close_ShouldNotRethrowReportedOutputFailure(Action<HtmlWriter> invoke, Expression<Action<Stream>> failureOperation)
        {
            IOException expected = new();
            Mock<Stream> output = new();
            output
                .SetupGet(stream => stream.CanWrite)
                .Returns(true);
            output
                .Setup(failureOperation)
                .Throws(expected);
            using HtmlWriter writer = new(output.Object);

            IOException actual = Assert.Throws<IOException>(() => invoke(writer))!;
            Assert.That(actual, Is.SameAs(expected));
            output.Invocations.Clear();

            Assert.DoesNotThrow(writer.Close);

            output.Verify
            (
                stream => stream.Write
                (
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>()
                ),
                Times.Never
            );
            output.Verify
            (
                stream => stream.Flush(),
                Times.Never
            );
        }

        // Flush the opening markup first. The long closing tag then forces an output write inside
        // XmlTextWriter.Close's element completion, whose exception would otherwise be swallowed.
        [Test]
        public static void Close_ShouldRethrowOutputFailureDuringElementCompletion()
        {
            IOException expected = new();
            Mock<Stream> output = new();
            output
                .SetupGet(stream => stream.CanWrite)
                .Returns(true);
            using HtmlWriter writer = new(output.Object);
            writer.WriteStartElement
            (
                new string('p', 8192)
            );
            writer.WriteString("buffered");
            writer.Flush();
            output.Invocations.Clear();
            output
                .SetupSequence
                (
                    stream => stream.Write
                    (
                        It.IsAny<byte[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                )
                .Throws(expected)
                .Pass();

            IOException actual = Assert.Throws<IOException>(writer.Close)!;

            Assert.That(actual, Is.SameAs(expected));
            output.Verify
            (
                stream => stream.Write
                (
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>()
                ),
                Times.Once
            );
            output.Verify
            (
                stream => stream.Flush(),
                Times.Never
            );
        }

        public static IEnumerable<TestCaseData> InvocationCancellationCases
        {
            get
            {
                yield return Create
                (
                    nameof(HtmlWriter.WriteString),
                    static writer => writer.WriteString("text")
                );
                yield return Create
                (
                    nameof(HtmlWriter.WriteRaw),
                    static writer => writer.WriteRaw("<p>raw</p>")
                );
                yield return Create
                (
                    nameof(HtmlWriter.WriteChars),
                    static writer => writer.WriteChars(['t'], 0, 1)
                );
                yield return Create
                (
                    nameof(HtmlWriter.WriteStartElement),
                    static writer => writer.WriteStartElement("p")
                );
                yield return Create
                (
                    nameof(HtmlWriter.WriteComment),
                    static writer => writer.WriteComment("comment")
                );
                yield return Create
                (
                    nameof(HtmlWriter.WriteHtmlComment),
                    static writer => writer.WriteHtmlComment(" menu -- desktop")
                );

                static TestCaseData Create(string operation, Action<HtmlWriter> write) => new TestCaseData(write)
                    .SetName($"{nameof(Write_ShouldObserveInvocationCancellation)}({operation})");
            }
        }

        [TestCaseSource(nameof(InvocationCancellationCases))]
        public static void Write_ShouldObserveInvocationCancellation(Action<HtmlWriter> write)
        {
            CancellationToken token = new(true);
            using MemoryStream output = new();
            using HtmlWriter writer = new(output, token);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => write(writer))!;
            writer.Abort();

            Assert.That(exception.CancellationToken, Is.EqualTo(token));
        }

        // Cancel while text is still buffered: Dispose must report the invocation's cancellation,
        // discard pending output, and leave the caller-owned stream open.
        [Test]
        public static void Dispose_ShouldDiscardBufferedOutputAfterCancellation()
        {
            using CancellationTokenSource source = new();
            using MemoryStream output = new();
            using HtmlWriter writer = new(output, source.Token);

            writer.WriteRaw("buffered");
            source.Cancel();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(writer.Dispose)!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(source.Token));
                    Assert.That(output.Length, Is.Zero);
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }

        public static IEnumerable<TestCaseData> CleanupCases
        {
            get
            {
                yield return Create
                (
                    nameof(HtmlWriter.Dispose),
                    static writer => writer.Dispose()
                );
                yield return Create
                (
                    nameof(HtmlWriter.Close),
                    static writer => writer.Close()
                );

                static TestCaseData Create(string operation, Action<HtmlWriter> cleanup) => new TestCaseData(cleanup)
                    .SetName($"{nameof(Abort_ShouldDeferClosingUntilCleanup)}({operation})");
            }
        }

        [TestCaseSource(nameof(CleanupCases))]
        public static void Abort_ShouldDeferClosingUntilCleanup(Action<HtmlWriter> cleanup)
        {
            using MemoryStream output = new();
            using HtmlWriter writer = new(output);

            writer.WriteStartElement("p");
            writer.WriteString("buffered");
            writer.Abort();

            Assert.That(writer.WriteState, Is.Not.EqualTo(WriteState.Closed));

            cleanup(writer);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(writer.WriteState, Is.EqualTo(WriteState.Closed));
                    Assert.That(output.Length, Is.Zero);
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }

        [Test]
        public static void Abort_ShouldDiscardRedirectedWritesAfterCancellation()
        {
            using CancellationTokenSource source = new();
            using MemoryStream output = new();
            using HtmlWriter writer = new(output, source.Token);

            writer.WriteStartElement("br");
            source.Cancel();
            writer.Abort();

            writer.WriteEmptyElement(terse: true);
            writer.WriteHtmlComment(" menu -- desktop");
            writer.Close();

            Assert.That(output.Length, Is.Zero);
        }

        // Match generated rendering scopes: a failure aborts output before the using scope disposes the writer.
        [Test]
        public static void Dispose_ShouldPreserveRenderingFailureAfterAbort()
        {
            using CancellationTokenSource source = new();
            using MemoryStream output = new();
            InvalidOperationException expected = new();

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>
            (
                () =>
                {
                    using HtmlWriter writer = new(output, source.Token);
                    writer.WriteStartElement("p");
                    writer.WriteString("buffered");

                    try
                    {
                        source.Cancel();
                        throw expected;
                    }
                    catch
                    {
                        writer.Abort();
                        throw;
                    }
                }
            )!;

            Assert.That(actual, Is.SameAs(expected));
        }

        [TestCase("data-key", true)]
        [TestCase("(click)", true)]
        [TestCase("emoji\U0001F600", true)]
        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("data key", false)]
        [TestCase("data\tkey", false)]
        [TestCase("data\"key", false)]
        [TestCase("data'key", false)]
        [TestCase("data>key", false)]
        [TestCase("data/key", false)]
        [TestCase("data=key", false)]
        [TestCase("emoji\U0001F600/", false)]
        [TestCase("name\uFDD0", false)]
        [TestCase("name\uFDEF", false)]
        [TestCase("name\U0001FFFD", true)]
        [TestCase("name\U0001FFFE", false)]
        [TestCase("name\U0001FFFF", false)]
        public static void IsValidAttributeName_ShouldApplyHtmlNameRules(string? name, bool expected) =>
            Assert.That(HtmlWriter.IsValidAttributeName(name!), Is.EqualTo(expected));

        // Construct malformed UTF-16 at runtime to keep unpaired surrogates out of test metadata.
        [TestCase(0xD800, "")]
        [TestCase(0xD800, "x")]
        [TestCase(0xDC00, "")]
        public static void IsValidAttributeName_ShouldRejectUnpairedSurrogates(int codeUnit, string suffix)
        {
            string name = string.Concat("name", (char) codeUnit, suffix);

            Assert.That(HtmlWriter.IsValidAttributeName(name), Is.False);
        }

        [TestCase("@click")]
        [TestCase(":prop")]
        [TestCase("#default")]
        [TestCase("@[event]")]
        [TestCase(":[attribute]")]
        [TestCase("{...props}")]
        [TestCase("emoji\U0001F600")]
        public static void WriteStartAttribute_ShouldAcceptHtmlAttributeNames(string name) =>
            Assert.That(
                Render(htmlWriter =>
                {
                    htmlWriter.WriteStartAttribute(null, name, null);
                    htmlWriter.WriteString("value");
                    htmlWriter.WriteEndAttribute();
                }),
                Is.EqualTo($"<element {name}=\"value\"></element>"));

        [TestCase("")]
        [TestCase("invalid name")]
        [TestCase("invalid\"name")]
        [TestCase("invalid'name")]
        [TestCase("invalid>name")]
        [TestCase("invalid/name")]
        [TestCase("invalid=name")]
        [TestCase("invalid\u0001name", TestName = "WriteStartAttribute_ShouldRejectControlCharacters")]
        [TestCase("invalid\uFDD0name")]
        [TestCase("invalid\U0001FFFFname")]
        public static void WriteStartAttribute_ShouldRejectInvalidHtmlAttributeNames(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteStartAttribute(null, name, null))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        // Use code units so test metadata and result files do not contain unpaired surrogates.
        [TestCase(0xD800, "")]
        [TestCase(0xD800, "name")]
        [TestCase(0xDC00, "name")]
        public static void WriteStartAttribute_ShouldRejectUnpairedSurrogates(int codeUnit, string suffix)
        {
            string name = string.Concat("invalid", (char) codeUnit, suffix);
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteStartAttribute(null, name, null))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        [TestCase("element")]
        [TestCase("namespace:element")]
        public static void WriteStartElement_ShouldWriteValidXmlQualifiedNames(string name)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement(null, name, null);
                htmlWriter.WriteFullEndElement();
            }

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo($"<{name}></{name}>"));
        }

        [TestCase("invalid name")]
        [TestCase("a:b:c")]
        public static void WriteStartElement_ShouldRetainStructuredNameValidation(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);

            Assert.Throws<XmlException>(() => htmlWriter.WriteStartElement(null, name, null));
        }

        [Test]
        public static void WriteStartElement_ShouldRejectExplicitPrefix()
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);

            Assert.Throws<ArgumentException>(() => htmlWriter.WriteStartElement("namespace", "element", null));
        }

        [TestCase(false, "<element/>")]
        [TestCase(true, "<element>")]
        public static void WriteEmptyElement_ShouldWriteRequestedSyntax(bool terse, string expected)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("element");
                htmlWriter.WriteEmptyElement(terse);
            }

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo(expected));
        }

        [Test]
        public static void WriteEmptyElement_ShouldRestoreWriterStateAndOutput()
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("parent");
                htmlWriter.WriteStartElement("element");
                htmlWriter.WriteEmptyElement(false);
                htmlWriter.WriteString("content");
                htmlWriter.WriteFullEndElement();
            }

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<parent><element/>content</parent>"));
        }

        [Test]
        public static void WriteEmptyElement_ShouldObserveCancellationBeforeCompletingTheElement()
        {
            using CancellationTokenSource source = new();
            using MemoryStream output = new();
            using HtmlWriter writer = new(output, source.Token);
            writer.WriteStartElement("br");
            source.Cancel();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => writer.WriteEmptyElement(terse: true))!;
            writer.Abort();

            // Cancellation during the XML close must not leave the writer reporting a completed element.
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Error));
            Assert.That(exception.CancellationToken, Is.EqualTo(source.Token));
        }

        [Test]
        public static void WriteHtmlComment_ShouldKeepTheNextCommentSeparate()
        {
            string html = Render
            (
                static writer =>
                {
                    writer.WriteHtmlComment(" menu -- desktop");
                    writer.WriteComment(" links");
                }
            );

            Assert.That(html, Is.EqualTo("<element><!-- menu -- desktop--><!-- links--></element>"));
        }

        [Test]
        public static void WriteHtmlComment_ShouldPreserveCustomIndentationAcrossEmptyElements()
        {
            string html = Render
            (
                static writer =>
                {
                    writer.Formatting = Formatting.Indented;
                    writer.Indentation = 1;
                    writer.IndentChar = '\t';
                    writer.WriteHtmlComment(" menu -- desktop");
                    writer.WriteStartElement("br");
                    writer.WriteEmptyElement(true);
                    writer.WriteHtmlComment(" links");
                }
            );

            const string c_expected = "<element>\n\t<!-- menu -- desktop-->\n\t<br>\n\t<!-- links-->\n</element>";
            Assert.That(html.NormalizeLineEndings(), Is.EqualTo(c_expected));
        }

        [Test]
        public static void WriteHtmlComment_ShouldPreserveWhitespaceInMixedContent()
        {
            string html = Render
            (
                static writer =>
                {
                    writer.Formatting = Formatting.Indented;
                    writer.WriteString("Before");
                    writer.WriteHtmlComment(" menu -");
                    writer.WriteElementString("nav", "Links");
                }
            );

            Assert.That(html, Is.EqualTo("<element>Before<!-- menu ---><nav>Links</nav></element>"));
        }

        [TestCase("disabled")]
        [TestCase("@click")]
        [TestCase("{...props}")]
        public static void WriteValuelessAttribute_ShouldWriteHtmlEmptyAttributeSyntax(string name)
        {
            Assert.That(
                Render(htmlWriter => htmlWriter.WriteValuelessAttribute(name)),
                Is.EqualTo($"<element {name}></element>"));
        }

        [TestCase("")]
        [TestCase("invalid name")]
        [TestCase("invalid\"name")]
        [TestCase("invalid'name")]
        [TestCase("invalid>name")]
        [TestCase("invalid/name")]
        [TestCase("invalid=name")]
        [TestCase("invalid\u0001name", TestName = "WriteValuelessAttribute_ShouldRejectControlCharacters")]
        [TestCase("invalid\uFDD0name")]
        public static void WriteValuelessAttribute_ShouldRejectInvalidHtmlAttributeNames(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteValuelessAttribute(name))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        [Test]
        public static void BaseStream_ShouldWriteToOutput()
        {
            using MemoryStream output = new();
            using HtmlWriter writer = new(output);
            byte[] bytes = [1, 2, 3];

            writer.BaseStream!.Write(bytes, 0, bytes.Length);

            Assert.That(output.ToArray(), Is.EqualTo(bytes));
        }

        [Test]
        public static void Dispose_ShouldLeaveOutputOpen()
        {
            using MemoryStream output = new();

            using (HtmlWriter htmlWriter = new(output))
                htmlWriter.WriteStartElement("element");

            Assert.That(output.CanWrite, Is.True);
        }
    }
}
