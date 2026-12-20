/********************************************************************************
* DynamicallyAccessedMemberTypes.cs                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>Defines the member-preservation flags used by this library.</summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Diagnostics/CodeAnalysis/DynamicallyAccessedMemberTypes.cs#L20">.NET runtime source</seealso>
    [Flags]
    internal enum DynamicallyAccessedMemberTypes
    {
        None = 0,
        PublicProperties = 0x0200
    }
}
