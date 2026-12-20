/********************************************************************************
* UnionAttribute.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Identifies a type whose values belong to a fixed set of case types.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/UnionAttribute.cs#L23">.NET runtime source</seealso>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
    internal sealed class UnionAttribute : Attribute;
}
