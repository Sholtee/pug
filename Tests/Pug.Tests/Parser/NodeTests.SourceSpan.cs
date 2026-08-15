/********************************************************************************
* NodeTests.SourceSpan.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class SourceSpanTests : NodeTest
    {
        [Test]
        public static void From_ShouldCopyTokenSource()
        {
            StartTextToken token = new()
            {
                Document = TestDocument,
                Start = new SourceLocation(2, 3),
                End = new SourceLocation(2, 4)
            };

            Assert.That(SourceSpan.From(token), Is.EqualTo(Source(2, 3, 4)));
        }
    }
}
