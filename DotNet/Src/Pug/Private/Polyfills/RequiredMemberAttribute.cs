/********************************************************************************
* RequiredMemberAttribute.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Identifies required members and the types that declare them.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/RequiredMemberAttribute.cs#L16">.NET runtime source</seealso>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
    internal sealed class RequiredMemberAttribute : Attribute;
}
