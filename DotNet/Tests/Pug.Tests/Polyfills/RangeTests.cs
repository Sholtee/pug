/********************************************************************************
* RangeTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
extern alias PugLibrary;

using System;

using NUnit.Framework;

using Index = PugLibrary::System.Index;
using Range = PugLibrary::System.Range;

namespace Pug.Polyfills.Tests
{
    [TestFixture]
    internal sealed class RangeTests
    {
        [Test]
        public void Constructor_ShouldPreserveEndpoints()
        {
            Range range = new(new Index(2), new Index(3, fromEnd: true));

            Assert.Multiple(() =>
            {
                Assert.That(range.Start, Is.EqualTo(new Index(2)));
                Assert.That(range.End, Is.EqualTo(new Index(3, fromEnd: true)));
            });
        }

        [TestCase(0)]
        [TestCase(10)]
        public void All_ShouldCoverEntireInput(int length) => Assert.That(Range.All.GetOffsetAndLength(length), Is.EqualTo((0, length)));

        [TestCase(false, 3, 7)]
        [TestCase(true, 7, 3)]
        public void StartAt_ShouldExtendToInputEnd(bool fromEnd, int offset, int length) =>
            Assert.That(Range.StartAt(new Index(3, fromEnd)).GetOffsetAndLength(10), Is.EqualTo((offset, length)));

        [TestCase(false, 3)]
        [TestCase(true, 7)]
        public void EndAt_ShouldBeginAtInputStart(bool fromEnd, int length) =>
            Assert.That(Range.EndAt(new Index(3, fromEnd)).GetOffsetAndLength(10), Is.EqualTo((0, length)));

        [TestCase(2, false, 7, false, 2, 5)]
        [TestCase(2, false, 3, true, 2, 5)]
        [TestCase(8, true, 7, false, 2, 5)]
        [TestCase(8, true, 3, true, 2, 5)]
        [TestCase(3, false, 3, false, 3, 0)]
        [TestCase(0, true, 0, true, 10, 0)]
        [TestCase(0, false, 0, false, 0, 0)]
        public void GetOffsetAndLength_ShouldResolveValidEndpoints
        (
            int start,
            bool startFromEnd,
            int end,
            bool endFromEnd,
            int expectedOffset,
            int expectedLength
        )
        {
            Range range = new(new Index(start, startFromEnd), new Index(end, endFromEnd));
            Assert.That(range.GetOffsetAndLength(10), Is.EqualTo((expectedOffset, expectedLength)));
        }

        [TestCase(0, false, 11, false)]
        [TestCase(0, false, 11, true)]
        [TestCase(11, true, 0, true)]
        [TestCase(8, false, 7, false)]
        [TestCase(3, true, 4, true)]
        [TestCase(11, false, 0, true)]
        public void GetOffsetAndLength_ShouldRejectInvalidEndpoints(int start, bool startFromEnd, int end, bool endFromEnd)
        {
            Range range = new(new Index(start, startFromEnd), new Index(end, endFromEnd));
            Assert.That(() => range.GetOffsetAndLength(10), Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("length"));
        }

        [TestCase(2, 7, false, true)]
        [TestCase(3, 7, false, false)]
        [TestCase(2, 8, false, false)]
        [TestCase(2, 7, true, false)]
        public void Equality_ShouldCompareBothEndpoints(int start, int end, bool endFromEnd, bool expected)
        {
            Range left = new(2, 7), right = new(new Index(start), new Index(end, endFromEnd));

            Assert.Multiple(() =>
            {
                Assert.That(left.Equals(right), Is.EqualTo(expected));
                Assert.That(left.Equals((object) right), Is.EqualTo(expected));
                Assert.That(left == right, Is.EqualTo(expected));
                Assert.That(left != right, Is.EqualTo(!expected));
            });
        }

        [TestCase(null)]
        [TestCase("2..7")]
        public void Equals_ShouldRejectOtherObjectTypes(object? other) => Assert.That(new Range(2, 7).Equals(other), Is.False);

        [Test]
        public void GetHashCode_ShouldAgreeForEqualValues() =>
            Assert.That(new Range(2, new Index(7, fromEnd: true)).GetHashCode(), Is.EqualTo(new Range(2, new Index(7, fromEnd: true)).GetHashCode()));

        [TestCase(false, "2..7")]
        [TestCase(true, "2..^7")]
        public void ToString_ShouldDescribeEndpoints(bool fromEnd, string expected) =>
            Assert.That(new Range(2, new Index(7, fromEnd)).ToString(), Is.EqualTo(expected));
    }
}
