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
        public void ContainsIndent_ShouldRecognizeRoot()
        {
            Assert.That(_context.ContainsIndent(0), Is.True);
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(6)]
        [TestCase(10)]
        public void ContainsIndent_ShouldRecognizeActiveLevels(int indents)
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
        public void ContainsIndent_ShouldRejectUnknownLevels(int indents)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);

            Assert.That(_context.ContainsIndent(indents), Is.False);
        }

        [TestCase(6)]
        [TestCase(10)]
        public void ContainsIndent_ShouldForgetExitedLevels(int indents)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);
            _context.PopIndent();
            _context.PopIndent();

            Assert.That(_context.ContainsIndent(indents), Is.False);
        }

        [TestCase(0)]
        [TestCase(2)]
        public void ContainsIndent_ShouldKeepActiveLevelsAfterPop(int indents)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PopIndent();

            Assert.That(_context.ContainsIndent(indents), Is.True);
        }

        [TestCase(1, 0, 2)]
        [TestCase(3, 2, 6)]
        [TestCase(5, 2, 6)]
        [TestCase(7, 6, 10)]
        [TestCase(9, 6, 10)]
        public void GetIndentBounds_ShouldReturnAdjacentLevels(int indents, int lower, int upper)
        {
            _context.PushIndent(2);
            _context.PushIndent(6);
            _context.PushIndent(10);

            Assert.That(_context.GetIndentBounds(indents), Is.EqualTo((lower, upper)));
        }

        [Test]
        public void GetIndentBounds_ShouldExcludeExitedLevels()
        {
            _context.PushIndent(6);
            _context.PushIndent(10);
            _context.PopIndent();
            _context.PushIndent(14);

            Assert.That(_context.GetIndentBounds(10), Is.EqualTo((6, 14)));
        }
    }
}
