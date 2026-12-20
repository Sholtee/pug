/********************************************************************************
* FingerprintTests.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;
using System.Text;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class FingerprintTests
    {
        [Test]
        public static void Create_NoComponentsShouldReturnEmptySha256Digest() => Assert.That
        (
            Fingerprint.Create(),
            Is.EqualTo("E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855")
        );

        [TestCase("abc", "50CA14987E6D23EB311572ECCC84C0DF3EBB73E1CC306DA92B9F9B310795748A")]
        [TestCase("árvíz😀", "FAFBC373E1D4432FE75B581EFE766FE67278B9D7FB92790B036F9ECE5A9C9838")]
        public static void Create_StringShouldHashTypedLengthPrefixedUtf8(string text, string expected) =>
            Assert.That(Fingerprint.Create(text), Is.EqualTo(expected));

        [Test]
        public static void Create_PayloadLongerThan255BytesShouldEncodeTheFullLength() => Assert.That
        (
            Fingerprint.Create(new string('a', 1024)),
            Is.EqualTo("2380437AC862BC6E87A3113C49532296E3B07FE58B83A1E218C0C7D401104C10")
        );

        [Test]
        public static void Create_ByteCollectionsWithEqualContentsShouldProduceEqualDigests()
        {
            IEnumerable<byte> bytes = new byte[] { 0, 127, 128, 255 }.Select(static value => value);

            Assert.That(Fingerprint.Create(bytes), Is.EqualTo(Fingerprint.Create(new byte[] { 0, 127, 128, 255 })));
        }

        [TestCase(0, "CAB4FBE8CF8FB5B1617FBDED0F5F1462564827F6F9F3928A07B1F0373A2E71BC")]
        [TestCase(123, "3563A9845578229A664E4783BB1211E7FC26F940B692BDF66300F9DF246A092A")]
        [TestCase(-123, "649CE90E857C163F0099D6D6E8808645DFA01B0779C214397AF7089113D18E6F")]
        [TestCase(int.MinValue, "291ED564A15BDCE221BEC7B16986050B248F0A9E4C2700392A529046CB11C51B")]
        [TestCase(int.MaxValue, "1CE3D1D288C4994884758324CCDC6412E2AE10F28167AE6156BD913A3E6B037F")]
        public static void Create_Int32ShouldHashTypedLittleEndianValue(int value, string expected) =>
            Assert.That(Fingerprint.Create(value), Is.EqualTo(expected));

        [TestCase(0L, "E17042FF60266A93E735C7EFB2EA6AC75BC01024EE7B0A11A8B70562CE75A521")]
        [TestCase(123L, "3B88D077F131610CFF7CBA7311BF39AC84019E07C4817D60122BD776851B9CB3")]
        [TestCase(-123L, "6EB3713D69A4736555A22C0FA45CFEA12A6E19ED32A45513EF89C86B044EEA82")]
        [TestCase(long.MinValue, "7C6ECA71C5D55FFFACEE81D49C8BADDDAB56BC0212B6E594CD22235EF72B0BF0")]
        [TestCase(long.MaxValue, "7D129710BD8CE86154E0F8F62CEB3C6E4DA17C73F82B35FB698FD3AE934B6BA4")]
        public static void Create_Int64ShouldHashTypedLittleEndianValue(long value, string expected) =>
            Assert.That(Fingerprint.Create(value), Is.EqualTo(expected));

        [Test]
        public static void Create_DifferentScalarTypesShouldProduceDifferentDigests() => Assert.That
        (
            new[] { Fingerprint.Create(123), Fingerprint.Create(123L), Fingerprint.Create("123") },
            Is.Unique
        );

        [Test]
        public static void Create_StringAndItsUtf8BytesShouldProduceDifferentDigests() => Assert.That
        (
            Fingerprint.Create("árvíz😀"),
            Is.Not.EqualTo(Fingerprint.Create(Encoding.UTF8.GetBytes("árvíz😀")))
        );

        [Test]
        public static void Create_NullEmptyStringEmptyBytesAndNoComponentsShouldProduceDistinctDigests() => Assert.That
        (
            new[]
            {
                Fingerprint.Create(),
                Fingerprint.Create((string?) null),
                Fingerprint.Create(string.Empty),
                Fingerprint.Create((byte[]) [])
            },
            Is.Unique
        );

        [Test]
        public static void Create_EmbeddedNullShouldNotBeTreatedAsAComponentBoundary() => Assert.That
        (
            Fingerprint.Create("a", "b"),
            Is.Not.EqualTo(Fingerprint.Create("a\0b"))
        );

        [Test]
        public static void Create_ShouldTreatDefaultComponentAsNull() => Assert.That
        (
            Fingerprint.Create(default(FingerprintComponent)),
            Is.EqualTo(Fingerprint.Create((string?) null))
        );

        [Test]
        public static void Create_ShouldAcceptImplicitNumericConversions() => Assert.That
        (
            Fingerprint.Create((byte) 1, (short) 2, 3U),
            Is.EqualTo(Fingerprint.Create(1, 2, 3L))
        );
    }
}
