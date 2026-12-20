/********************************************************************************
* SourceLocationTests.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class SourceLocationTests
    {
        [TestCase("", 3, 5)]
        [TestCase("\U0001F600", 3, 7)]
        [TestCase("\r", 3, 6)]
        [TestCase("x\n", 4, 1)]
        [TestCase("\n\r\nab", 5, 3)]
        public static void Advance_ShouldReturnPositionAfterText(string text, int line, int column)
        {
            SourceLocation start = new(3, 5);

            Assert.That(start.Advance(text), Is.EqualTo(new SourceLocation(line, column)));
        }
    }
}
