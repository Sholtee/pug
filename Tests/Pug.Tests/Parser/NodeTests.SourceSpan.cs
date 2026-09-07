/********************************************************************************
* NodeTests.SourceSpan.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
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

            Assert.That(DoctypeNode.Parse(token).Source, Is.EqualTo(Source(2, 3, 4)));
        }
    }
}
