/********************************************************************************
* JsonObjectTests.Scalars.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Globalization;
using System.IO;

using Microsoft.CSharp.RuntimeBinder;
using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    internal static partial class JsonObjectTests
    {
        #region Private
        private static IEnumerable<TestCaseData> ScalarConversions
        {
            get
            {
                yield return new TestCaseData("127", (sbyte) 127);
                yield return new TestCaseData("255", (byte) 255);
                yield return new TestCaseData("-32768", short.MinValue);
                yield return new TestCaseData("65535", ushort.MaxValue);
                yield return new TestCaseData("2147483647", int.MaxValue);
                yield return new TestCaseData("4294967295", uint.MaxValue);
                yield return new TestCaseData("9223372036854775807", long.MaxValue);
                yield return new TestCaseData("\"18446744073709551615\"", ulong.MaxValue);
                yield return new TestCaseData("1.25", 1.25f);
                yield return new TestCaseData("1.25", 1.25);
                yield return new TestCaseData("\"1.25\"", 1.25m);
                yield return new TestCaseData("1.25", 1.25m);
                yield return new TestCaseData("\"A\"", 'A');
                yield return new TestCaseData("65", 'A');
                yield return new TestCaseData("true", true);
                yield return new TestCaseData("\"false\"", false);
                yield return new TestCaseData("0", false);
                yield return new TestCaseData("-2", true);
                yield return new TestCaseData("true", 1);
                yield return new TestCaseData("2.5", 2);
                yield return new TestCaseData("3.5", 4);
                yield return new TestCaseData("-2.5", -2);
                yield return new TestCaseData("\"2026-11-16\"", new DateTime(2026, 11, 16));
                yield return new TestCaseData("\"Monday\"", DayOfWeek.Monday);
                yield return new TestCaseData("\"1\"", DayOfWeek.Monday);
                yield return new TestCaseData("\"Read, Write\"", System.IO.FileAccess.ReadWrite);
            }
        }

        // One call site intentionally sees several stored CLR types and instances.
        private static object AddOne(dynamic value) => value + 1;

        private static string FormatScalar(dynamic value) => value.ToString("F1", CultureInfo.InvariantCulture);

        private static int ConvertToInt32(dynamic value) => value;
        #endregion

        [TestCaseSource(nameof(ScalarConversions))]
        [SetCulture("fr-FR")]
        public static void ScalarConversion_ShouldUseInvariantTypedAssignmentsAndCasts<T>(string json, T expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");

            T assigned = model.value;
            T cast = (T) model.value;

            Assert.Multiple(() =>
            {
                Assert.That(assigned, Is.EqualTo(expected));
                Assert.That(cast, Is.EqualTo(expected));
            });
        }

        [TestCaseSource(nameof(ScalarConversions))]
        [SetCulture("fr-FR")]
        public static void ScalarConversion_ShouldSupportNullableTargets<T>(string json, T expected) where T : struct
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");

            T? assigned = model.value;
            T? cast = (T?) model.value;

            Assert.Multiple(() =>
            {
                Assert.That(assigned, Is.EqualTo(expected));
                Assert.That(cast, Is.EqualTo(expected));
            });
        }

        [TestCase("\"Ada\"", "Ada")]
        [TestCase("42", "42")]
        [TestCase("1.25", "1.25")]
        [TestCase("true", "True")]
        [SetCulture("fr-FR")]
        public static void ScalarConversion_ShouldConvertToInvariantString(string json, string expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");

            string assigned = model.value;

            Assert.That(assigned, Is.EqualTo(expected));
            Assert.That((string) model.value, Is.EqualTo(expected));
        }

        [Test]
        public static void ScalarConversion_ShouldPreserveNullForNullableTargets()
        {
            dynamic model = JsonObject.FromString("{\"value\":null}");
            int? number = model.value;
            string? text = model.value;

            Assert.Multiple(() =>
            {
                Assert.That(number, Is.Null);
                Assert.That(text, Is.Null);
                Assert.That((DateTime?) model.value, Is.Null);
            });
        }

        [TestCase("2147483648")]
        [TestCase("-2147483649")]
        [TestCase("\"2147483648\"")]
        public static void ScalarConversion_ShouldRejectIntegralOverflow(string json)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");

            Assert.Throws<RuntimeBinderException>(() => { int value = model.value; });
            Assert.Throws<RuntimeBinderException>(() => _ = unchecked((int) model.value));
            Assert.Throws<RuntimeBinderException>(() => _ = (int?) model.value);
        }

        [TestCase("\"invalid\"")]
        [TestCase("\"1.5\"")]
        public static void ScalarConversion_ShouldRejectMalformedNumberText(string json)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");

            Assert.Throws<RuntimeBinderException>(() => _ = (int) model.value);
            Assert.Throws<RuntimeBinderException>(() => { int? value = model.value; });
        }

        [TestCase("42")]
        [TestCase("true")]
        public static void ScalarConversion_ShouldRejectIncompatibleDateTimeValues(string json)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");

            Assert.Throws<RuntimeBinderException>(() => _ = (DateTime) model.value);
            Assert.Throws<RuntimeBinderException>(() => _ = (DateTime?) model.value);
        }

        [TestCase("Unknown")]
        [TestCase("")]
        [TestCase("2147483648")]
        public static void ScalarConversion_ShouldRejectInvalidEnumNames(string name)
        {
            dynamic model = JsonObject.FromString("{\"value\":\"" + name + "\"}");

            Assert.Throws<RuntimeBinderException>(() => _ = (DayOfWeek) model.value);
            Assert.Throws<RuntimeBinderException>(() => _ = (DayOfWeek?) model.value);
        }

        // Both models reach the same conversion site after construction.
        [TestCase("monday", DayOfWeek.Monday)]
        [TestCase("MONDAY", DayOfWeek.Monday)]
        [TestCase("mOnDaY", DayOfWeek.Monday)]
        [TestCase("rEaD, wRiTe", FileAccess.ReadWrite)]
        public static void ScalarConversion_ShouldUseOwningModelsEnumCaseRule<T>(string name, T expected) where T : struct, Enum
        {
            string json = $$"""{"values":["{{name}}"]}""";

            JsonObject
                exact = JsonObject.FromString(json),
                insensitive = JsonObject.FromString(json, JsonModelOptions.Default with { IgnoreCase = true });

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(ReadValue(insensitive), Is.EqualTo(expected));
                    Assert.That(ReadNullableValue(insensitive), Is.EqualTo(expected));
                    Assert.Throws<RuntimeBinderException>
                    (
                        () => ReadValue(exact)
                    );
                    Assert.Throws<RuntimeBinderException>
                    (
                        () => ReadNullableValue(exact)
                    );
                }
            );

            static T ReadValue(dynamic data) => data.values[0];
            static T? ReadNullableValue(dynamic data) => data.values[0];
        }

        [Test]
        public static void ScalarConversion_ShouldRejectNumericEnumConversions()
        {
            dynamic model = JsonObject.FromString("{\"value\":1}");

            Assert.Throws<RuntimeBinderException>(() => _ = (DayOfWeek) model.value);
            Assert.Throws<RuntimeBinderException>(() => _ = (DayOfWeek?) model.value);
        }

        [Test]
        public static void ScalarConversion_ShouldRejectUnsupportedTargets()
        {
            dynamic model = JsonObject.FromString("{\"value\":\"2026-11-16\"}");

            Assert.Throws<RuntimeBinderException>(() => _ = (Guid) model.value);
            Assert.Throws<RuntimeBinderException>(() => _ = (DateTimeOffset?) model.value);
            Assert.Throws<RuntimeBinderException>(() => _ = (string[]) model.value);
        }

        [Test]
        public static void ScalarConversion_ShouldRejectMalformedBooleanText()
        {
            dynamic model = JsonObject.FromString("{\"value\":\"invalid\"}");

            Assert.Throws<RuntimeBinderException>(() => _ = (bool) model.value);
        }

        [Test]
        public static void ScalarConversion_ShouldRejectMalformedDateTimeText()
        {
            dynamic model = JsonObject.FromString("{\"value\":\"invalid\"}");

            Assert.Throws<RuntimeBinderException>(() => _ = (DateTime) model.value);
        }

        [TestCase("")]
        [TestCase("AB")]
        public static void ScalarConversion_ShouldRejectMalformedCharacterText(string text)
        {
            dynamic model = JsonObject.FromString("{\"value\":\"" + text + "\"}");

            Assert.Throws<RuntimeBinderException>(() => _ = (char) model.value);
        }

        [TestCase("\"Unknown\"", typeof(DayOfWeek))]
        [TestCase("\"\"", typeof(DayOfWeek))]
        [TestCase("\"2147483648\"", typeof(DayOfWeek))]
        [TestCase("1", typeof(DayOfWeek))]
        [TestCase("\"invalid\"", typeof(int))]
        [TestCase("42", typeof(DateTime))]
        [TestCase("2147483648", typeof(int))]
        [TestCase("\"invalid\"", typeof(int?))]
        [TestCase("\"Unknown\"", typeof(DayOfWeek?))]
        [TestCase("\"\"", typeof(DayOfWeek?))]
        [TestCase("\"2147483648\"", typeof(DayOfWeek?))]
        [TestCase("1", typeof(DayOfWeek?))]
        [TestCase("\"2026-11-16\"", typeof(Guid))]
        public static void TryConvert_ShouldReturnFalseWithNullResultForRejectedConversions(string json, Type target)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");
            DynamicObject scalar = model.value;
            Mock<ConvertBinder> binder = new(MockBehavior.Strict, target, false);

            bool converted = scalar.TryConvert(binder.Object, out object? result);

            Assert.Multiple(() =>
            {
                Assert.That(converted, Is.False);
                Assert.That(result, Is.Null);
            });
        }

        [Test]
        public static void ScalarConversion_ShouldConvertNestedArrayElements()
        {
            dynamic model = JsonObject.FromString("{\"items\":[[42,\"Monday\",null]]}");
            int number = model.items[0][0];
            DayOfWeek? day = model.items[0][1];
            bool? missing = model.items[0][2];

            Assert.Multiple(() =>
            {
                Assert.That(number, Is.EqualTo(42));
                Assert.That(day, Is.EqualTo(DayOfWeek.Monday));
                Assert.That(missing, Is.Null);
            });
        }

        [Test]
        public static void ScalarConversion_ShouldUseCurrentValueAtReusedCallSite()
        {
            dynamic first = JsonObject.FromString("{\"value\":1}");
            dynamic second = JsonObject.FromString("{\"value\":2}");
            dynamic text = JsonObject.FromString("{\"value\":\"3\"}");
            dynamic real = JsonObject.FromString("{\"value\":4.5}");

            Assert.Multiple(() =>
            {
                Assert.That(ConvertToInt32(first.value), Is.EqualTo(1));
                Assert.That(ConvertToInt32(second.value), Is.EqualTo(2));
                Assert.That(ConvertToInt32(text.value), Is.EqualTo(3));
                Assert.That(ConvertToInt32(real.value), Is.EqualTo(4));
            });
        }

        [Test]
        public static void ScalarConversion_ShouldRecoverAfterFailureAtReusedCallSite()
        {
            dynamic first = JsonObject.FromString("{\"value\":1}");
            dynamic invalid = JsonObject.FromString("{\"value\":2147483648}");
            dynamic last = JsonObject.FromString("{\"value\":2}");

            Assert.That(ConvertToInt32(first.value), Is.EqualTo(1));
            Assert.Throws<RuntimeBinderException>(() => _ = ConvertToInt32(invalid.value));
            Assert.That(ConvertToInt32(last.value), Is.EqualTo(2));
        }

        [Test]
        public static void ScalarOperations_ShouldUseCurrentValueAndClrTypeAtReusedCallSite()
        {
            dynamic model = JsonObject.FromString("{\"first\":1,\"second\":2,\"text\":\"item\",\"real\":3.5}");

            Assert.Multiple(() =>
            {
                Assert.That(AddOne(model.first), Is.TypeOf<long>().And.EqualTo(2L));
                Assert.That(AddOne(model.second), Is.TypeOf<long>().And.EqualTo(3L));
                Assert.That(AddOne(model.text), Is.TypeOf<string>().And.EqualTo("item1"));
                Assert.That(AddOne(model.real), Is.TypeOf<double>().And.EqualTo(4.5));
                Assert.That(AddOne(model.first), Is.TypeOf<long>().And.EqualTo(2L));
            });
        }

        [Test]
        public static void ScalarOperations_ShouldUnwrapWrappedOperandsAndReturnClrValues()
        {
            dynamic model = JsonObject.FromString("{\"left\":6,\"right\":2,\"enabled\":true}");

            Assert.Multiple(() =>
            {
                Assert.That((object) (model.left + model.right), Is.TypeOf<long>().And.EqualTo(8L));
                Assert.That((object) (model.left > model.right), Is.TypeOf<bool>().And.EqualTo(true));
                Assert.That((object) (-model.left), Is.TypeOf<long>().And.EqualTo(-6L));
                Assert.That((object) (!model.enabled), Is.TypeOf<bool>().And.EqualTo(false));
            });
        }

        [Test]
        public static void ScalarOperations_ShouldForwardMembersIndexesAndArguments()
        {
            dynamic model = JsonObject.FromString("{\"text\":\"Ada\",\"other\":\"Ada\",\"suffix\":\"da\",\"index\":1}");

            Assert.Multiple(() =>
            {
                Assert.That((object) model.text.Length, Is.TypeOf<int>().And.EqualTo(3));
                Assert.That((object) model.text[1], Is.TypeOf<char>().And.EqualTo('d'));
                Assert.That((object) model.text[(int) model.index], Is.TypeOf<char>().And.EqualTo('d'));
                Assert.That((bool) model.text.EndsWith(model.suffix, StringComparison.Ordinal), Is.True);
                Assert.That((bool) model.text.Equals(model.other), Is.True);
            });
        }

        [Test]
        public static void ScalarOperations_ShouldPreserveClrMethodFormattingAcrossStoredTypes()
        {
            dynamic model = JsonObject.FromString("{\"first\":1,\"second\":2,\"real\":3.5}");

            Assert.Multiple(() =>
            {
                Assert.That(FormatScalar(model.first), Is.EqualTo("1.0"));
                Assert.That(FormatScalar(model.second), Is.EqualTo("2.0"));
                Assert.That(FormatScalar(model.real), Is.EqualTo("3.5"));
            });
        }

        [Test]
        public static void ScalarOperations_ShouldPreserveClrIndexTypeChecking()
        {
            dynamic model = JsonObject.FromString("{\"text\":\"Ada\",\"index\":1}");

            Assert.Throws<RuntimeBinderException>(() => _ = model.text[model.index]);
            Assert.That((char) model.text[(int) model.index], Is.EqualTo('d'));
        }

        [TestCase("\"Ada\"", "Ada")]
        [TestCase("true", "True")]
        [TestCase("1.25", "1.25")]
        [SetCulture("fr-FR")]
        public static void ScalarFormatting_ShouldUseInvariantObjectToString(string json, string expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");
            object scalar = model.value;

            Assert.That(scalar.ToString(), Is.EqualTo(expected));
        }

        [Test]
        public static void ScalarFormatting_ShouldHonorExplicitFormatProvider()
        {
            dynamic model = JsonObject.FromString("{\"value\":1.26}");
            IFormattable scalar = (IFormattable) (object) model.value;

            Assert.That(scalar.ToString("F1", CultureInfo.GetCultureInfo("fr-FR")), Is.EqualTo("1,3"));
        }
    }
}

