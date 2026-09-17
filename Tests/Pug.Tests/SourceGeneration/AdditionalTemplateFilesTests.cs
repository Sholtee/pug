/********************************************************************************
* AdditionalTemplateFilesTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Composition;
    using Lexer;

    [TestFixture]
    internal sealed class AdditionalTemplateFilesTests
    {
        private sealed class MemoryAdditionalText(string path, string content) : AdditionalText
        {
            public override string Path { get; } = path;

            public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(content);
        }

        [Test]
        public static void RelativeAdditionalTextPaths_ShouldResolveNestedIncludesFromProjectDirectory()
        {
            string projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests", Guid.NewGuid().ToString("N"));
            ImmutableArray<AdditionalText> files =
            [
                new MemoryAdditionalText("Views/Entry.pug", "include Shared/Child.pug\n"),
                new MemoryAdditionalText("Views/Shared/Child.pug", "include Nested/Leaf.pug\n"),
                new MemoryAdditionalText("Views/Shared/Nested/Leaf.pug", "p done\n")
            ];

            AdditionalTemplateFiles sources = new(files, projectDirectory, CancellationToken.None);
            Assert.That(sources.TryGet("Views/Entry.pug", out AdditionalTemplateFile entry), Is.True);

            using TextReader reader = new SourceTextReader(entry.Text!);
            ComposedTemplate template = TemplateComposer.Compose(reader, sources.Open, new SourceDocument("Views/Entry.pug", entry.FullPath));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(entry.FullPath, Is.EqualTo(Path.Combine(projectDirectory, "Views", "Entry.pug")));
                    Assert.That
                    (
                        template.Tokens.OfType<TagToken>().Single().SourceSpan.Document!.FilePath,
                        Is.EqualTo(Path.Combine(projectDirectory, "Views", "Shared", "Nested", "Leaf.pug"))
                    );
                }
            );
        }
    }
}
