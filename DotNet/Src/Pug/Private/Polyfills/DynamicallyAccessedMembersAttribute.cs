/********************************************************************************
* DynamicallyAccessedMembersAttribute.cs                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Specifies the members that trimming must preserve for a type value.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.ReturnValue | AttributeTargets.GenericParameter | AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Struct, Inherited = false)]
    [ExcludeFromCodeCoverage]
    internal sealed class DynamicallyAccessedMembersAttribute(DynamicallyAccessedMemberTypes memberTypes) : Attribute
    {
        public DynamicallyAccessedMemberTypes MemberTypes { get; } = memberTypes;
    }
}
