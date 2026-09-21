/********************************************************************************
* FingerprintTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class FingerprintTests
    {
        #region Private

        private enum ByteValue : byte
        {
            Max = byte.MaxValue
        }

        private enum SByteValue : sbyte
        {
            Min = sbyte.MinValue
        }

        private enum Int16Value : short
        {
            Min = short.MinValue,
            One = 1
        }

        private enum UInt16Value : ushort
        {
            Max = ushort.MaxValue
        }

        private enum Int32Value
        {
            Min = int.MinValue,
            One = 1,
            Alias = One
        }

        private enum UInt32Value : uint
        {
            Max = uint.MaxValue
        }

        private enum Int64Value : long
        {
            Min = long.MinValue
        }

        private static object CreateEnum(string assemblyName)
        {
            EnumBuilder builder = AssemblyBuilder
                .DefineDynamicAssembly(new AssemblyName(assemblyName), AssemblyBuilderAccess.Run)
                .DefineDynamicModule("Enums")
                .DefineEnum("Example.Value", TypeAttributes.Public, typeof(int));

            builder.DefineLiteral("One", 1);
            return Enum.ToObject(builder.CreateTypeInfo()!.AsType(), 1);
        }
        #endregion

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

            Assert.That(Fingerprint.Create((object) bytes), Is.EqualTo(Fingerprint.Create((object) new byte[] { 0, 127, 128, 255 })));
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

        [TestCase(123, "123")]
        [TestCase(123, 123L)]
        [TestCase(123L, "123")]
        public static void Create_DifferentScalarTypesShouldProduceDifferentDigests(object first, object second) =>
            Assert.That(Fingerprint.Create(first), Is.Not.EqualTo(Fingerprint.Create(second)));

        [Test]
        public static void Create_StringAndItsUtf8BytesShouldProduceDifferentDigests() => Assert.That
        (
            Fingerprint.Create("árvíz😀"),
            Is.Not.EqualTo(Fingerprint.Create((object) Encoding.UTF8.GetBytes("árvíz😀")))
        );

        [Test]
        public static void Create_NullEmptyStringEmptyBytesAndNoComponentsShouldProduceDistinctDigests() => Assert.That
        (
            new[]
            {
                Fingerprint.Create(),
                Fingerprint.Create((object?) null),
                Fingerprint.Create(string.Empty),
                Fingerprint.Create((object) (byte[]) [])
            },
            Is.Unique
        );

        [Test]
        public static void Create_EmbeddedNullShouldNotBeTreatedAsAComponentBoundary() => Assert.That
        (
            Fingerprint.Create("a", "b"),
            Is.Not.EqualTo(Fingerprint.Create("a\0b"))
        );

        [TestCase(ByteValue.Max, "677368A86020064812E9ADE70EACB1D9A14C326BE8C439FEFCE965A3846BC5EB")]
        [TestCase(SByteValue.Min, "1283CA0D500C5C55071B9389467386CF3A5759E9826E9595423CD1326F3B117A")]
        [TestCase(Int16Value.Min, "271D2646559A39F2A9AB24A6675B3922185E95DD3EA4395F2B87E0501C799B56")]
        [TestCase(UInt16Value.Max, "B3D01C63354416428CFE28509B3F0185CC0E82DFF598CD1901B973CCEDC3C473")]
        [TestCase(Int32Value.Min, "35E43764B6170219B7D61D5FEA4720ED26F2CB0BDF01CB958949E71A1975C1B3")]
        [TestCase(UInt32Value.Max, "92E59BB33ABB7F07F7A1C7698636893B4A542E2228223160CF67BC4FB51CA91A")]
        [TestCase(Int64Value.Min, "9DEBEEC76336673503E183603985FA852828090EED62F6B724432C60B8B75C48")]
        [SetCulture("ar-SA")]
        public static void Create_EnumShouldHashTypeIdentityAndNumericValueIndependentOfCulture(object value, string expected) =>
            Assert.That(Fingerprint.Create(value), Is.EqualTo(expected));

        [Test]
        public static void Create_EnumAndItsNumericAndStringRepresentationsShouldProduceDistinctDigests() => Assert.That
        (
            new[]
            {
                Fingerprint.Create(Int32Value.One),
                Fingerprint.Create(1),
                Fingerprint.Create("One"),
                Fingerprint.Create("1")
            },
            Is.Unique
        );

        [Test]
        public static void Create_DifferentEnumTypesWithEqualValuesShouldProduceDifferentDigests() => Assert.That
        (
            Fingerprint.Create(Int32Value.One),
            Is.Not.EqualTo(Fingerprint.Create(Int16Value.One))
        );

        [TestCase(Int32Value.Min, Int32Value.One)]
        [TestCase(Int32Value.One, (Int32Value) 42)]
        public static void Create_DifferentEnumValuesShouldProduceDifferentDigests(object first, object second) =>
            Assert.That(Fingerprint.Create(first), Is.Not.EqualTo(Fingerprint.Create(second)));

        [Test]
        public static void Create_EnumAliasesShouldProduceEqualDigests() => Assert.That
        (
            Fingerprint.Create(Int32Value.One),
            Is.EqualTo(Fingerprint.Create(Int32Value.Alias))
        );

        [Test]
        public static void Create_EnumsWithEqualFullNamesInDifferentAssembliesShouldProduceDifferentDigests() => Assert.That
        (
            Fingerprint.Create(CreateEnum("FirstFingerprintEnum")),
            Is.Not.EqualTo(Fingerprint.Create(CreateEnum("SecondFingerprintEnum")))
        );

        [Test]
        public static void Create_EnumAssemblyVersionShouldNotAffectDigest() => Assert.That
        (
            Fingerprint.Create(CreateEnum("VersionedFingerprintEnum, Version=1.0.0.0")),
            Is.EqualTo(Fingerprint.Create(CreateEnum("VersionedFingerprintEnum, Version=2.0.0.0")))
        );

        [Test]
        public static void Create_UnsupportedObjectShouldThrow() => Assert.Throws<NotSupportedException>
        (
            () => Fingerprint.Create(new StringBuilder("123"))
        );

        [TestCase(true)]
        [TestCase(123.0)]
        public static void Create_UnsupportedScalarShouldThrow(object value) =>
            Assert.Throws<NotSupportedException>(() => Fingerprint.Create(value));
    }
}
