/********************************************************************************
* Range.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System
{
    /// <summary>
    /// Represents a sequence slice with an inclusive start and an exclusive end.
    /// </summary>
    internal readonly record struct Range(Index Start, Index End)
    {
        public static Range All => new(Index.Start, Index.End);

        public static Range StartAt(Index start) => new(start, Index.End);

        public static Range EndAt(Index end) => new(Index.Start, end);

        public (int Offset, int Length) GetOffsetAndLength(int length)
        {
            int
                start = Start.GetOffset(length),
                end = End.GetOffset(length);

            if (start < 0 || end > length || start > end)
                throw new ArgumentOutOfRangeException(nameof(length));

            return (start, end - start);
        }

        public override string ToString() => $"{Start}..{End}";
    }
}
