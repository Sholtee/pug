/********************************************************************************
* DynamicallyAccessedMemberTypes.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>Defines the member-preservation flags used by this library.</summary>
    [Flags]
    internal enum DynamicallyAccessedMemberTypes
    {
        None = 0,
        PublicParameterlessConstructor = 0x0001,
        PublicProperties = 0x0200
    }
}
