/********************************************************************************
* IUnion.cs                                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Provides access to the value stored in a union.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/IUnion.cs#L23">.NET runtime source</seealso>
    internal interface IUnion
    {
        /// <summary>
        /// Gets the stored case value, which may be null.
        /// </summary>
        /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/IUnion.cs#L31">.NET runtime source</seealso>
        object? Value { get; }
    }
}
