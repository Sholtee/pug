/********************************************************************************
* IndentationContextTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class IndentationContextTests
    {
        private IndentationContext _context = null!;

        [SetUp]
        public void SetUp() => _context = new();

        [Test]
        public void ContainsIndent_ShouldRecognizeTheRootLevelBeforeAnyBlockIsEntered()
        {
            Assert.That(_context.ContainsIndent(0), Is.True);
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(6)]
        [TestCase(10)]
        public void ContainsIndent_ShouldRecognizeEveryActiveLevel(int indents)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);

            Assert.That(_context.ContainsIndent(indents), Is.True);
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(8)]
        [TestCase(12)]
        public void ContainsIndent_ShouldRejectWidthsThatDoNotBelongToAnActiveLevel(int indents)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);

            Assert.That(_context.ContainsIndent(indents), Is.False);
        }

        [Test]
        public void ContainsIndent_ShouldForgetExitedLevelsWhilePreservingActiveLevels()
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);
            _context.PopIndent();
            _context.PopIndent();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(_context.ContainsIndent(0), Is.True);
                    Assert.That(_context.ContainsIndent(2), Is.True);
                    Assert.That(_context.ContainsIndent(6), Is.False);
                    Assert.That(_context.ContainsIndent(10), Is.False);
                }
            );
        }

        [TestCase(1, 0, 2)]
        [TestCase(3, 2, 6)]
        [TestCase(5, 2, 6)]
        [TestCase(7, 6, 10)]
        [TestCase(9, 6, 10)]
        public void GetIndentBounds_ShouldReturnTheNearestActiveLevelsSurroundingAnUnrecognizedWidth(int indents, int lower, int upper)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);

            Assert.That(_context.GetIndentBounds(indents), Is.EqualTo((lower, upper)));
        }

        [Test]
        public void GetIndentBounds_ShouldExcludeExitedLevelsAfterEnteringAnotherBlock()
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);
            _context.PopIndent();
            _context.PushIndent(14);

            Assert.That(_context.GetIndentBounds(10), Is.EqualTo((6, 14)));
        }
    }
}
