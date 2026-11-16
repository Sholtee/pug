/********************************************************************************
* JsonObjectTests.Streams.cs                                                    *
*                                                                               *
* Author: OpenAI Codex                                                          *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Text.Json;

using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    internal static partial class JsonObjectTests
    {
        [Test]
        public static void FromStream_ShouldRejectNullInput()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>(() => JsonObject.FromStream(null!));

            Assert.That(exception!.ParamName, Is.EqualTo("json"));
        }

        [TestCase("")]
        [TestCase("\uFEFF")]
        public static void FromStream_ShouldReadUtf8FromCurrentPosition(string preamble)
        {
            using MemoryStream stream = new
            (
                Encoding.UTF8.GetBytes("skip" + preamble + "{\"Groups\":[{\"first-name\":\"Áda 名\"}]}")
            );
            stream.Position = 4;

            dynamic model = JsonObject.FromStream(stream);

            Assert.That((string) model.groups[0].FIRST_NAME, Is.EqualTo("Áda 名"));
            Assert.That(stream.Position, Is.EqualTo(stream.Length));
        }

        [Test]
        public static void FromStream_ShouldReadNonSeekableStreamWithPartialReads()
        {
            using MemoryStream input = new
            (
                Encoding.UTF8.GetBytes("{\"name\":\"Áda\"}")
            );
            Mock<Stream> stream = new(MockBehavior.Strict);
            stream
                .SetupGet(value => value.CanSeek)
                .Returns(false);
            stream
                .Setup(value => value.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((byte[] buffer, int offset, int count) => input.Read(buffer, offset, Math.Min(count, 2)));

            dynamic model = JsonObject.FromStream(stream.Object);

            Assert.That((string) model.name, Is.EqualTo("Áda"));
        }

        [Test]
        public static void FromStream_ShouldLeaveInputOpen()
        {
            using MemoryStream stream = new
            (
                Encoding.UTF8.GetBytes("{}")
            );

            _ = JsonObject.FromStream(stream);

            Assert.That(stream.CanRead, Is.True);
        }

        [TestCase("", typeof(JsonException))]
        [TestCase("{", typeof(JsonException))]
        [TestCase("{\"value\":1,}", typeof(JsonException))]
        [TestCase("{/* comment */}", typeof(JsonException))]
        [TestCase("{}{}", typeof(JsonException))]
        [TestCase("[]", typeof(ArgumentException))]
        [TestCase("null", typeof(ArgumentException))]
        [TestCase("42", typeof(ArgumentException))]
        [TestCase("{\"items\":[{\"first-name\":1,\"FIRST_NAME\":2}]}", typeof(ArgumentException))]
        [TestCase("{\"value\":1e400}", typeof(OverflowException))]
        public static void FromStream_ShouldLeaveInputOpenAfterFailure(string json, Type exceptionType)
        {
            using MemoryStream stream = new
            (
                Encoding.UTF8.GetBytes(json)
            );

            Exception? exception = Assert.Catch(() => JsonObject.FromStream(stream));

            Assert.Multiple(() =>
            {
                Assert.That(exception, Is.InstanceOf(exceptionType));
                Assert.That(stream.CanRead, Is.True);
            });
        }

        [Test]
        public static void FromStream_ShouldPropagateReadFailure()
        {
            IOException expected = new();
            Mock<Stream> stream = new(MockBehavior.Strict);
            stream
                .SetupGet(value => value.CanSeek)
                .Returns(false);
            stream
                .Setup(value => value.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Throws(expected);

            IOException? exception = Assert.Throws<IOException>(() => JsonObject.FromStream(stream.Object));

            Assert.That(exception, Is.SameAs(expected));
        }
    }
}
