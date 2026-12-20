/********************************************************************************
* Index.cs                                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System
{
    using Globalization;

    /// <summary>
    /// Represents a zero-based position measured from the start or end of a sequence.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Index.cs#L23">.NET runtime source</seealso>
    internal readonly record struct Index
    {
        private readonly int _value;

        public Index(int value, bool fromEnd = false)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));

            _value = fromEnd ? ~value : value;
        }

        public static Index Start => new(0);

        public static Index End => new(0, fromEnd: true);

        public int Value => IsFromEnd ? ~_value : _value;

        public bool IsFromEnd => _value < 0;

        public int GetOffset(int length) => IsFromEnd ? length - Value : Value;

        public override string ToString() => (IsFromEnd ? "^" : string.Empty) + Value.ToString(CultureInfo.InvariantCulture);

        public static implicit operator Index(int value) => new(value);
    }
}
