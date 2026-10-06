/********************************************************************************
* SourceReaderBenchmarks.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Lexer;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class SourceReaderConsumeBenchmark
    {
        private string _source = null!;

        // Cover both sides of the default 4,096-character read boundary and a larger workload.
        [Params(4_095, 4_096, 4_097, 65_536)]
        public int SourceLength { get; set; }

        [GlobalSetup]
        public void Setup() => _source = new string('a', SourceLength);

        [Benchmark]
        public int ConsumeOneCharacterAtATime()
        {
            using SourceReader reader = new(new StringReader(_source));

            while (reader.Peek(0) is not -1)
                reader.Consume(1);

            return reader.Location.Column;
        }
    }

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class SourceReaderGrowthBenchmark
    {
        private string _source = null!;

        // Cover both sides of the default 4,096-character read boundary and a larger workload.
        [Params(4_095, 4_096, 4_097, 65_536)]
        public int SourceLength { get; set; }

        [GlobalSetup]
        public void Setup() => _source = new string('a', SourceLength);

        [Benchmark]
        public int ReadUntilMissingDelimiter()
        {
            using SourceReader reader = new(new StringReader(_source));

            return reader.ReadUntil(0, ";").Length;
        }
    }

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class SourceReaderBufferBenchmarks
    {
        private string _source = null!;

        // Leave spare capacity at EOF so draining the buffer exercises compaction.
        [Params(4_095, 65_535)]
        public int SourceLength { get; set; }

        [GlobalSetup]
        public void Setup() => _source = new string('a', SourceLength);

        [Benchmark]
        public int ConsumeWithFixedLookahead()
        {
            using SourceReader reader = new(new StringReader(_source));

            while (!reader.Read(0, 4_096).IsEmpty)
                reader.Consume(1);

            return reader.Location.Column;
        }

        [Benchmark]
        public int ConsumeAfterEndOfSource()
        {
            using SourceReader reader = new(new StringReader(_source));

            _ = reader.ReadUntil(0, "\n");

            while (reader.RetainedLength > 0)
                reader.Consume(1);

            return reader.Location.Column;
        }
    }

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class SourceReaderReadToEndBenchmarks
    {
        private string _source = null!;

        [Params(4_096, 65_536)]
        public int SourceLength { get; set; }

        [GlobalSetup]
        public void Setup() => _source = new string('a', SourceLength - 2) + "\r\n";

        [Benchmark(Baseline = true)]
        public string ReadUntilAndConsume()
        {
            using SourceReader reader = new(new StringReader(_source));

            string content = reader.ReadUntil(0, []).ToString();
            reader.Consume(content.Length);

            return content;
        }

        [Benchmark]
        public string ReadToEnd()
        {
            using SourceReader reader = new(new StringReader(_source));

            return reader.ReadToEnd();
        }
    }
}
