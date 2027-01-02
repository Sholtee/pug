/********************************************************************************
* AdditionalTemplateFilesTests.cs                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using CodeAnalysis;
    using Composition;
    using Lexer;

    [TestFixture]
    internal sealed class AdditionalTemplateFilesTests : SourceGenerationTestsBase
    {
        private static readonly string s_projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests", Guid.NewGuid().ToString("N"));

        [TestCase("p changed", "Views/Page.pug")]
        [TestCase("p original", "Views/Other.pug")]
        [TestCase(null, "Views/Page.pug")]
        public static void Fingerprint_ChangedTextOrPathShouldProduceDifferentValue(string? content, string path)
        {
            AdditionalTemplateFile
                original = new
                (
                    SourceText.From("p original"),
                    "Views/Page.pug"
                ),
                changed = new
                (
                    content is null ? null : SourceText.From(content),
                    path
                );

            Assert.That(changed.Fingerprint, Is.Not.EqualTo(original.Fingerprint));
        }

        [Test]
        public static void Fingerprint_EquivalentSnapshotsShouldHaveTheSameValue()
        {
            AdditionalTemplateFile
                first = new
                (
                    SourceText.From("p same"),
                    "Views/Page.pug"
                ),
                second = new
                (
                    SourceText.From("p same"),
                    "Views/Page.pug"
                );

            Assert.That(first.Fingerprint, Is.EqualTo(second.Fingerprint));
        }

        [Test]
        public static void Fingerprint_ShouldPreserveTheSourceChecksum()
        {
            SourceText text = SourceText.From("p Home");
            ImmutableArray<byte> checksum = text.GetChecksum();
            byte[] expected = [.. checksum];

            _ = new AdditionalTemplateFile(text, "Page.pug").Fingerprint;

            Assert.That(checksum, Is.EqualTo(expected));
        }

        [Test]
        public static void Fingerprint_UnavailableTextShouldUseEmptyChecksumBytes() => Assert.That
        (
            new AdditionalTemplateFile(null, "Page.pug").Fingerprint,
            Is.EqualTo(Fingerprint.Create((byte[]) [], "Page.pug"))
        );

        [Test]
        public static void AdditionalTemplateFiles_ShouldLoadTextOnlyOnce()
        {
            SourceText source = SourceText.From("p cached");
            Mock<AdditionalText> input = new(MockBehavior.Strict);
            input
                .SetupGet(static file => file.Path)
                .Returns("Views/Page.pug");
            input
                .Setup(static file => file.GetText(It.IsAny<CancellationToken>()))
                .Returns(source);
            AdditionalTemplateFiles files = new([input.Object], s_projectDirectory, CancellationToken.None);

            files.TryGet("Views/Page.pug", out AdditionalTemplateFile first);
            files.TryGet("Views/Page.pug", out AdditionalTemplateFile second);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.Text, Is.SameAs(source));
                    Assert.That(second.Text, Is.SameAs(source));
                }
            );
            input.Verify(static file => file.GetText(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public static void AdditionalTemplateFiles_ShouldHonorCancellationWithNoFiles()
        {
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => new AdditionalTemplateFiles([], s_projectDirectory, cancellation)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        [Test]
        public static void AdditionalTemplateFiles_ShouldHonorCancellationWhileIndexing() => Assert.Throws<OperationCanceledException>
        (
            () => new AdditionalTemplateFiles
            (
                [new MemoryAdditionalText("Page.pug", "p Hello")],
                s_projectDirectory,
                new CancellationToken(canceled: true)
            )
        );

        public static IEnumerable<TestCaseData> TryGet_ShouldResolveAbsoluteAndNormalizedPaths_Cases
        {
            get
            {
                yield return new TestCaseData(Path.Combine(s_projectDirectory, "Views", "cafe\u0301.pug"), true);
                yield return new TestCaseData("Views\\cafe\u0301.pug", true);
                yield return new TestCaseData("Views/../Views/cafe\u0301.pug", true);
                yield return new TestCaseData("views/CAF\u00c9.pug", Path.DirectorySeparatorChar is '\\');
                yield return new TestCaseData("Views/Missing.pug", false);
            }
        }

        [TestCaseSource(nameof(TryGet_ShouldResolveAbsoluteAndNormalizedPaths_Cases))]
        public static void TryGet_ShouldResolveAbsoluteAndNormalizedPaths(string path, bool exist)
        {
            AdditionalTemplateFiles files = new
            (
                [new MemoryAdditionalText("Views/caf\u00e9.pug", "p found")],
                s_projectDirectory,
                CancellationToken.None
            );

            Assert.That(files.TryGet(path, out _), Is.EqualTo(exist));
        }

        [Test]
        public static void Open_ShouldReadRegisteredTemplateText()
        {
            AdditionalTemplateFiles files = new([new MemoryAdditionalText("Views/Page.pug", "p page")], s_projectDirectory, CancellationToken.None);

            using TextReader reader = files.Open(new SourceDocument("Page", "Views/Page.pug"));

            Assert.That(reader.ReadToEnd(), Is.EqualTo("p page"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Open_MissingOrUnavailableTextShouldThrow(bool registered)
        {
            AdditionalTemplateFiles files = new
            (
                registered ? [new MemoryAdditionalText("Views/Page.pug", null)] : [],
                s_projectDirectory,
                CancellationToken.None
            );

            FileNotFoundException? exception = Assert.Throws<FileNotFoundException>
            (
                () => files.Open(new SourceDocument("Page", "Views/Page.pug"))
            );

            Assert.That(exception!.FileName, Is.EqualTo("Views/Page.pug"));
        }

        [TestCase("abc\nxy", 1, 1, 0, 0, 0)]
        [TestCase("abc\nxy", 2, 2, 1, 1, 5)]
        [TestCase("a\rb", 1, 3, 1, 0, 2)]
        [TestCase("a\u2028b\u2029c\r\nxy", 2, 2, 3, 1, 8)]
        public static void GetLocation_ValidCoordinatesShouldMapToZeroBasedPosition
        (
            string content,
            int line,
            int column,
            int expectedLine,
            int expectedColumn,
            int expectedOffset
        )
        {
            AdditionalTemplateFiles files = new([new MemoryAdditionalText("Views/Page.pug", content)], s_projectDirectory, CancellationToken.None);
            Diagnostic diagnostic = new("TEST001", "error", DiagnosticSeverity.Error, new SourceLocation(line, column), new SourceDocument("Page", "Views/Page.pug"));

            Location location = files.GetLocation(diagnostic, Location.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(expectedLine));
                    Assert.That(location.GetLineSpan().StartLinePosition.Character, Is.EqualTo(expectedColumn));
                    Assert.That(location.SourceSpan, Is.EqualTo(new TextSpan(expectedOffset, 0)));
                    Assert.That(location.SourceTree, Is.Null);
                    Assert.That(location.GetLineSpan().Path, Is.EqualTo(Path.Combine(s_projectDirectory, "Views", "Page.pug")));
                }
            );
        }

        [Test]
        public static void GetLocation_UnknownDocumentShouldUseFallback()
        {
            AdditionalTemplateFiles files = new([], s_projectDirectory, CancellationToken.None);
            Location fallback = Location.Create("declaration.cs", new TextSpan(0, 0), new LinePositionSpan());
            Diagnostic diagnostic = new("TEST001", "error", DiagnosticSeverity.Error, new SourceLocation(1, 1), new SourceDocument("Missing", "missing.pug"));

            Assert.That(files.GetLocation(diagnostic, fallback), Is.SameAs(fallback));
        }

        [Test]
        public static void GetLocation_UnavailableTextShouldUseFallback()
        {
            AdditionalTemplateFiles files = new([new MemoryAdditionalText("Views/Page.pug", null)], s_projectDirectory, CancellationToken.None);
            Diagnostic diagnostic = new("TEST001", "error", DiagnosticSeverity.Error, new SourceLocation(1, 1), new SourceDocument("Page", "Views/Page.pug"));

            Assert.That(files.GetLocation(diagnostic, Location.None), Is.SameAs(Location.None));
        }

        [TestCase("Shared/Child.pug")]
        [TestCase(@"Shared\Child.pug")]
        public static void RelativeAdditionalTextPaths_ShouldResolveNestedIncludesFromProjectDirectory(string childPath)
        {
            ImmutableArray<AdditionalText> files =
            [
                new MemoryAdditionalText("Views/Entry.pug", $"include {childPath}\n"),
                new MemoryAdditionalText("Views/Shared/Child.pug", "include Nested/Leaf.pug\n"),
                new MemoryAdditionalText("Views/Nested/Leaf.pug", "p wrong\n"),
                new MemoryAdditionalText("Views/Shared/Nested/Leaf.pug", "p done\n")
            ];

            AdditionalTemplateFiles sources = new(files, s_projectDirectory, CancellationToken.None);
            Assert.That(sources.TryGet("Views/Entry.pug", out AdditionalTemplateFile entry), Is.True);

            using TextReader reader = new SourceTextReader(entry.Text!);
            ComposedTemplate template = TemplateComposer.Compose
            (
                new CompositionContext(sources.Open, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference
                    (
                        new SourceDocument("Views/Entry.pug", entry.FullPath)
                    ),
                    new DiagnosticBag()
                )
                {
                    SourceReader = reader
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(entry.FullPath, Is.EqualTo(Path.Combine(s_projectDirectory, "Views", "Entry.pug")));
                    Assert.That
                    (
                        template.Tokens!.OfType<TagToken>().Single().SourceSpan.Document!.FilePath,
                        Is.EqualTo(Path.Combine(s_projectDirectory, "Views", "Shared", "Nested", "Leaf.pug"))
                    );
                }
            );
        }

        [Test]
        public static void Fingerprint_UnavailableTextShouldDifferFromEmptyText() => Assert.That
        (
            new AdditionalTemplateFile(null, "Page.pug").Fingerprint,
            Is.Not.EqualTo(new AdditionalTemplateFile(SourceText.From(string.Empty), "Page.pug").Fingerprint)
        );

        [Test]
        public static void GetFingerprint_RegisteredFileShouldReturnFileFingerprint()
        {
            const string c_content = "p content";

            AdditionalTemplateFiles files = new([new MemoryAdditionalText("Page.pug", c_content)], s_projectDirectory, CancellationToken.None);
            AdditionalTemplateFile expected = new(SourceText.From(c_content, Encoding.UTF8), Path.Combine(s_projectDirectory, "Page.pug"));

            Assert.That(files.GetFingerprint("Page.pug"), Is.EqualTo(expected.Fingerprint));
        }

        [Test]
        public static void GetFingerprint_MissingPathShouldBeStableAcrossNormalizedSpellings()
        {
            AdditionalTemplateFiles files = new([], s_projectDirectory, CancellationToken.None);

            Assert.That(files.GetFingerprint("Views/../Page.pug"), Is.EqualTo(files.GetFingerprint("Page.pug")));
        }

        [TestCase(null)]
        [TestCase("")]
        public static void GetFingerprint_RegisteringMissingFileShouldChangeFingerprint(string? content)
        {
            AdditionalTemplateFiles
                missing = new([], s_projectDirectory, CancellationToken.None),
                registered = new([new MemoryAdditionalText("Page.pug", content)], s_projectDirectory, CancellationToken.None);

            Assert.That(registered.GetFingerprint("Page.pug"), Is.Not.EqualTo(missing.GetFingerprint("Page.pug")));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void GetLocation_DocumentWithoutPathShouldUseFallback(bool hasDocument)
        {
            AdditionalTemplateFiles files = new([], s_projectDirectory, CancellationToken.None);
            Location fallback = Location.Create("declaration.cs", new TextSpan(3, 2), new LinePositionSpan());
            Diagnostic diagnostic = new
            (
                "TEST001",
                "error",
                DiagnosticSeverity.Error,
                new SourceLocation(1, 1),
                hasDocument ? new SourceDocument("In-memory") : null
            );

            Assert.That(files.GetLocation(diagnostic, fallback), Is.SameAs(fallback));
        }

        [Test]
        public static void GetLocation_EmptyTextShouldReturnStartOfFile()
        {
            AdditionalTemplateFiles files = new([new MemoryAdditionalText("Page.pug", string.Empty)], s_projectDirectory, CancellationToken.None);
            Diagnostic diagnostic = new("TEST001", "error", DiagnosticSeverity.Error, new SourceLocation(99, 99), new SourceDocument("Page", "Page.pug"));

            Location location = files.GetLocation(diagnostic, Location.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        location.GetLineSpan().Span,
                        Is.EqualTo
                        (
                            new LinePositionSpan
                            (
                                new LinePosition(0, 0),
                                new LinePosition(0, 0)
                            )
                        )
                    );
                    Assert.That(location.SourceSpan, Is.EqualTo(new TextSpan(0, 0)));
                }
            );
        }

        [TestCase("abc\nxy", 0, 0, 0, 0, 0)]
        [TestCase("abc\nxy", 99, 99, 1, 2, 6)]
        [TestCase("abc\r\n", 99, 99, 1, 0, 5)]
        [TestCase("abc\r\nxy", 1, 99, 0, 3, 3)]
        [TestCase("abc\r\nxy", -1, -1, 0, 0, 0)]
        public static void GetLocation_OutOfRangeCoordinatesShouldClampToValidSpan
        (
            string content,
            int line,
            int column,
            int expectedLine,
            int expectedColumn,
            int expectedOffset
        )
        {
            AdditionalTemplateFiles files = new([new MemoryAdditionalText("Page.pug", content)], s_projectDirectory, CancellationToken.None);
            Diagnostic diagnostic = new("TEST001", "error", DiagnosticSeverity.Error, new SourceLocation(line, column), new SourceDocument("Page", "Page.pug"));

            Location location = files.GetLocation(diagnostic, Location.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        location.GetLineSpan().Span,
                        Is.EqualTo
                        (
                            new LinePositionSpan
                            (
                                new LinePosition(expectedLine, expectedColumn),
                                new LinePosition(expectedLine, expectedColumn)
                            )
                        )
                    );
                    Assert.That(location.SourceSpan, Is.EqualTo(new TextSpan(expectedOffset, 0)));
                }
            );
        }

        [Test]
        public static void Open_DuplicateNormalizedPathsShouldBeUnreadable()
        {
            AdditionalTemplateFiles files = new
            (
                [new MemoryAdditionalText("Views/../Page.pug", "p one"), new MemoryAdditionalText("Page.pug", "p two")],
                s_projectDirectory,
                CancellationToken.None
            );
            SourceDocument document = new("Page", "Page.pug");

            Assert.Throws<FileNotFoundException>(() => files.Open(document));
        }
    }
}
