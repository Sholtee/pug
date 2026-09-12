/********************************************************************************
* NodeTests.SourceSpan.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Compilation;
    using Composition;
    using Lexer;

    [TestFixture]
    internal sealed class SourceSpanTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldUseTokenSourceSpan()
        {
            DoctypeToken token = new()
            {
                SourceSpan = new
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 4)
                ),
                Value = "html"
            };

            using StringReader source = new("");
            Parser parser = new(TemplateComposer.Compose(source, CompilationOptions.Default.SourceFactory));

            Assert.That(DoctypeNode.Parse(parser, token).Source, Is.EqualTo(Source(2, 3, 4)));
        }
    }
}
