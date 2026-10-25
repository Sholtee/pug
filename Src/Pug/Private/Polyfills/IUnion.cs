/********************************************************************************
* IUnion.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Provides access to the value stored in a union.
    /// </summary>
    internal interface IUnion
    {
        /// <summary>
        /// Gets the stored case value, which may be null.
        /// </summary>
        object? Value { get; }
    }
}
