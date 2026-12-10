/********************************************************************************
* JsonModelTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

using Microsoft.CSharp.RuntimeBinder;
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal static class JsonModelTests
    {
        [Test]
        public static void Constructor_ShouldRejectNullInput()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>(() => new JsonModel((string) null!));

            Assert.That(exception!.ParamName, Is.EqualTo("json"));
        }

        [Test]
        public static void Constructor_ShouldUseDefaultOptionsForNull()
        {
            JsonModel model = new("""{"first-name":"Ada","FIRST-NAME":"Grace"}""", null);

            Assert.That((string) model.JsonData.first_name, Is.EqualTo("Ada"));
        }

        [Test]
        public static void Constructor_ShouldRejectNullNormalizedName()
        {
            JsonModelOptions options = new() { NameNormalizer = static _ => null! };

            Assert.Throws<ArgumentNullException>
            (
                () => _ = new JsonModel("""{"value":null}""", options)
            );
        }

        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("true")]
        [TestCase("42")]
        [TestCase("\"text\"")]
        public static void Constructor_ShouldRejectNonObjectRoot(string json)
        {
            ArgumentException? exception = Assert.Throws<ArgumentException>(() => new JsonModel(json));

            Assert.That(exception!.ParamName, Is.EqualTo("json"));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"value\":}")]
        [TestCase("{\"value\":1,}")]
        [TestCase("{/* comment */}")]
        [TestCase("{}{}")]
        public static void Constructor_ShouldRejectMalformedJson(string json) =>
            Assert.Catch<JsonException>(() => new JsonModel(json));

        [Test]
        public static void StreamConstructor_ShouldRejectNullInput()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>(() => new JsonModel((Stream) null!));

            Assert.That(exception!.ParamName, Is.EqualTo("json"));
        }

        [Test]
        public static void StreamConstructor_ShouldUseDefaultOptionsForNull()
        {
            using MemoryStream stream = new
            (
                Encoding.UTF8.GetBytes("""{"first-name":"Ada","FIRST-NAME":"Grace"}""")
            );

            JsonModel model = new(stream, null);

            Assert.That((string) model.JsonData.first_name, Is.EqualTo("Ada"));
        }

        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("true")]
        [TestCase("42")]
        [TestCase("\"text\"")]
        public static void StreamConstructor_ShouldRejectNonObjectRoot(string json)
        {
            using MemoryStream stream = new
            (
                Encoding.UTF8.GetBytes(json)
            );

            ArgumentException? exception = Assert.Throws<ArgumentException>(() => new JsonModel(stream));

            Assert.That(exception!.ParamName, Is.EqualTo("json"));
        }

        [Test]
        public static void JsonData_ShouldApplyReusableOptionsToBothInputs()
        {
            const string c_json = """{"xRows":[{"xId":1,"xID":2}]}""";
            JsonModelOptions options = new() { IgnoreCase = false, NameNormalizer = static name => name.Substring(1) };
            using MemoryStream stream = new
            (
                Encoding.UTF8.GetBytes(c_json)
            );
            JsonModel
                fromText = new(c_json, options),
                fromStream = new(stream, options);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That((int) fromText.JsonData.Rows[0].Id, Is.EqualTo(1));
                    Assert.That((int) fromStream.JsonData.Rows[0].ID, Is.EqualTo(2));
                    Assert.Throws<RuntimeBinderException>
                    (
                        () => _ = fromStream.JsonData.Rows[0].id
                    );
                }
            );
        }

        [Test]
        public static void JsonData_ShouldRemainUsableAfterInputStreamIsDisposed()
        {
            JsonModel model;
            using (MemoryStream stream = new(Encoding.UTF8.GetBytes("{\"child\":{\"name\":\"Ada\"},\"items\":[42]}")))
                model = new JsonModel(stream);

            Assert.Multiple(() =>
            {
                Assert.That((string) model.JsonData.child.name, Is.EqualTo("Ada"));
                Assert.That((int) model.JsonData.items[0], Is.EqualTo(42));
            });
        }

        [Test]
        public static void JsonData_ShouldRejectDefaultModel() =>
            Assert.Throws<InvalidOperationException>(() => _ = default(JsonModel).JsonData);

        [Test]
        public static void JsonData_ShouldRetainSharedGraphAfterConstruction()
        {
            JsonModel original = new("{\"child\":{\"name\":\"Ada\"}}");
            JsonModel copy = original;
            object root = original.JsonData;

            Assert.Multiple(() =>
            {
                Assert.That((object) copy.JsonData, Is.SameAs(root));
                Assert.That((string) copy.JsonData.child.name, Is.EqualTo("Ada"));
            });
        }

        [Test]
        public static void JsonData_ShouldConvertScalarValues()
        {
            JsonModel model = new("{\"text\":\"Ada\\n&\",\"yes\":true,\"no\":false,\"nothing\":null}");

            Assert.Multiple(() =>
            {
                Assert.That((string) model.JsonData.text, Is.EqualTo("Ada\n&"));
                Assert.That((bool) model.JsonData.yes, Is.True);
                Assert.That((bool) model.JsonData.no, Is.False);
                Assert.That((object?) model.JsonData.nothing, Is.Null);
            });
        }

        [Test]
        public static void JsonData_ShouldEnumerateMembers()
        {
            JsonModel model = new("""{"child":{"first-name":"Ada"},"missing":null}""");
            Dictionary<string, dynamic?> members = [];

            foreach (DictionaryEntry member in model.JsonData)
                members.Add((string) member.Key, member.Value);

            Assert.That(members, Has.Count.EqualTo(2));
            Assert.That((string) members["child"]!.first_name, Is.EqualTo("Ada"));
            Assert.That((object?) members["missing"], Is.Null);
        }

        [Test]
        public static void JsonData_ShouldReuseImmutableScalarWrapper()
        {
            JsonModel model = new("{\"value\":42}");
            JsonModel copy = model;
            object scalar = model.JsonData.value;
            dynamic dynamicScalar = scalar;

            Assert.That((object) copy.JsonData.value, Is.SameAs(scalar));
            Assert.That(scalar is long, Is.False);
            Assert.Throws<RuntimeBinderException>(() => dynamicScalar.Value = 99L);
            Assert.That((int) model.JsonData.value, Is.EqualTo(42));
        }
    }
}
