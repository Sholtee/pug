/********************************************************************************
* IndexTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
extern alias PugLibrary;

using System;

using NUnit.Framework;

using Index = PugLibrary::System.Index;

namespace Pug.Polyfills.Tests
{
    [TestFixture]
    internal sealed class IndexTests
    {
        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(int.MaxValue, false)]
        [TestCase(int.MaxValue, true)]
        public void Constructor_ShouldPreserveValueAndOrigin(int value, bool fromEnd)
        {
            Index index = new(value, fromEnd);

            Assert.Multiple(() =>
            {
                Assert.That(index.Value, Is.EqualTo(value));
                Assert.That(index.IsFromEnd, Is.EqualTo(fromEnd));
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Constructor_ShouldRejectNegativeValue(bool fromEnd) =>
            Assert.That(() => new Index(-1, fromEnd), Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("value"));

        [Test]
        public void Start_ShouldRepresentZeroFromStart() => Assert.That(Index.Start, Is.EqualTo(default(Index)));

        [Test]
        public void End_ShouldRepresentZeroFromEnd() => Assert.That(Index.End, Is.EqualTo(new Index(0, fromEnd: true)));

        [TestCase(0, false, 10, 0)]
        [TestCase(3, false, 10, 3)]
        [TestCase(3, true, 10, 7)]
        [TestCase(0, true, 10, 10)]
        [TestCase(10, true, 10, 0)]
        [TestCase(11, true, 10, -1)]
        [TestCase(11, false, 10, 11)]
        public void GetOffset_ShouldResolvePositionWithoutBoundsValidation(int value, bool fromEnd, int length, int expected) =>
            Assert.That(new Index(value, fromEnd).GetOffset(length), Is.EqualTo(expected));

        [TestCase(0)]
        [TestCase(3)]
        [TestCase(int.MaxValue)]
        public void ImplicitConversion_ShouldCreateIndexFromStart(int value)
        {
            Index index = value;
            Assert.That(index, Is.EqualTo(new Index(value)));
        }

        [TestCase(3, false, true)]
        [TestCase(3, true, false)]
        [TestCase(4, false, false)]
        public void Equality_ShouldCompareValueAndOrigin(int value, bool fromEnd, bool expected)
        {
            Index left = new(3), right = new(value, fromEnd);

            Assert.Multiple(() =>
            {
                Assert.That(left.Equals(right), Is.EqualTo(expected));
                Assert.That(left.Equals((object) right), Is.EqualTo(expected));
                Assert.That(left == right, Is.EqualTo(expected));
                Assert.That(left != right, Is.EqualTo(!expected));
            });
        }

        [TestCase(null)]
        [TestCase(3)]
        public void Equals_ShouldRejectOtherObjectTypes(object? other) => Assert.That(new Index(3).Equals(other), Is.False);

        [TestCase(false)]
        [TestCase(true)]
        public void GetHashCode_ShouldAgreeForEqualValues(bool fromEnd) =>
            Assert.That(new Index(3, fromEnd).GetHashCode(), Is.EqualTo(new Index(3, fromEnd).GetHashCode()));

        [TestCase(0, false, "0")]
        [TestCase(0, true, "^0")]
        [TestCase(1234, false, "1234")]
        [TestCase(1234, true, "^1234")]
        [SetCulture("fr-FR")]
        public void ToString_ShouldDescribeValueAndOrigin(int value, bool fromEnd, string expected) =>
            Assert.That(new Index(value, fromEnd).ToString(), Is.EqualTo(expected));
    }
}
