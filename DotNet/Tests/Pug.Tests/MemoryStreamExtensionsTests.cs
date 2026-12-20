/********************************************************************************
* MemoryStreamExtensionsTests.cs                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Text;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class MemoryStreamExtensionsTests
    {
        [Test]
        public static void ToUtf8String_ShouldDecodeBytes()
        {
            const string c_text = "Aé";
            byte[] bytes = Encoding.UTF8.GetBytes(c_text);
            using MemoryStream stream = new(capacity: 8);
            stream.Write(bytes, 0, bytes.Length);
            stream.Position = 1;

            Assert.That(stream.ToUtf8String(), Is.EqualTo(c_text));
        }
    }
}
