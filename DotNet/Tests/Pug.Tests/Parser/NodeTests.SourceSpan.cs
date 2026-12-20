/********************************************************************************
* NodeTests.SourceSpan.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    [TestFixture]
    internal sealed class SourceSpanTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldUseTokenSourceSpan()
        {
            Document document = ParseDocument("\n\ndoctype html");
            DoctypeNode node = AssertSingle<DoctypeNode>(document.Body);

            Assert.That(node.Source, Is.EqualTo(Source(3, 1, 13)));
        }
    }
}
