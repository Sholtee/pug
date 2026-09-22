/********************************************************************************
* SourceTextReaderTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    [TestFixture]
    internal sealed class SourceTextReaderTests
    {
        [Test]
        public static void Peek_ShouldNotAdvance()
        {
            using SourceTextReader reader = new(SourceText.From("ab"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reader.Peek(), Is.EqualTo('a'));
                    Assert.That(reader.Peek(), Is.EqualTo('a'));
                    Assert.That(reader.Read(), Is.EqualTo('a'));
                    Assert.That(reader.Peek(), Is.EqualTo('b'));
                }
            );
        }

        [Test]
        public static void Peek_ShouldReturnMinusOneAtEnd()
        {
            using SourceTextReader reader = new(SourceText.From("a"));

            reader.Read();

            Assert.That(reader.Peek(), Is.EqualTo(-1));
        }

        [Test]
        public static void Read_ShouldReturnMinusOneAtEnd()
        {
            using SourceTextReader reader = new(SourceText.From("a"));

            reader.Read();

            Assert.That(reader.Read(), Is.EqualTo(-1));
        }

        [Test]
        public static void Read_BufferShouldRespectOffset()
        {
            using SourceTextReader reader = new(SourceText.From("ab"));
            char[] buffer = ['_', '_', '_', '_'];

            int read = reader.Read(buffer, 1, 2);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(read, Is.EqualTo(2));
                    Assert.That(new string(buffer), Is.EqualTo("_ab_"));
                }
            );
        }

        [Test]
        public static void Read_BufferShouldRespectCount()
        {
            using SourceTextReader reader = new(SourceText.From("abc"));
            char[] buffer = ['_', '_', '_'];

            int read = reader.Read(buffer, 0, 2);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(read, Is.EqualTo(2));
                    Assert.That(new string(buffer), Is.EqualTo("ab_"));
                    Assert.That(reader.Read(), Is.EqualTo('c'));
                }
            );
        }

        [Test]
        public static void Read_BufferShouldStopAtEndOfText()
        {
            using SourceTextReader reader = new(SourceText.From("abc"));
            char[] buffer = ['_', '_', '_', '_'];

            int read = reader.Read(buffer, 0, buffer.Length);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(read, Is.EqualTo(3));
                    Assert.That(new string(buffer), Is.EqualTo("abc_"));
                }
            );
        }

        [Test]
        public static void Read_BufferShouldReturnZeroAtEnd()
        {
            using SourceTextReader reader = new(SourceText.From("a"));
            char[] buffer = ['_', '_'];

            reader.Read();

            int read = reader.Read(buffer, 0, buffer.Length);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(read, Is.Zero);
                    Assert.That(new string(buffer), Is.EqualTo("__"));
                }
            );
        }

        [Test]
        public static void ReadToEnd_ShouldPreserveLineBreaks()
        {
            using SourceTextReader reader = new(SourceText.From("first\r\nsecond\nthird\r"));

            Assert.That(reader.ReadToEnd(), Is.EqualTo("first\r\nsecond\nthird\r"));
        }

        [Test]
        public static void ReadToEnd_ShouldPreserveUnicode()
        {
            using SourceTextReader reader = new(SourceText.From("\u03b2eta"));

            Assert.That(reader.ReadToEnd(), Is.EqualTo("\u03b2eta"));
        }

        [Test]
        public static void Read_ZeroCountShouldPreserveBufferAndPosition()
        {
            using SourceTextReader reader = new(SourceText.From("abc"));
            char[] buffer = ['_'];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reader.Read(buffer, buffer.Length, 0), Is.Zero);
                    Assert.That(new string(buffer), Is.EqualTo("_"));
                    Assert.That(reader.Read(), Is.EqualTo('a'));
                }
            );
        }

        [Test]
        public static void Read_EmptyTextShouldRemainAtEndAcrossAllReadMethods()
        {
            using SourceTextReader reader = new(SourceText.From(string.Empty));
            char[] buffer = ['_'];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reader.Peek(), Is.EqualTo(-1));
                    Assert.That(reader.Read(), Is.EqualTo(-1));
                    Assert.That(reader.Read(buffer, 0, 1), Is.Zero);
                    Assert.That(reader.ReadToEnd(), Is.Empty);
                    Assert.That(reader.Read(), Is.EqualTo(-1));
                    Assert.That(new string(buffer), Is.EqualTo("_"));
                }
            );
        }
    }
}
