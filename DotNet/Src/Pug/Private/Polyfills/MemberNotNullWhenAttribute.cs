/********************************************************************************
* MemberNotNullWhenAttribute.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Guarantees non-null members when the method or property returns the specified value.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Diagnostics/CodeAnalysis/NullableAttributes.cs#L162">.NET runtime source</seealso>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true, Inherited = false)]
    [ExcludeFromCodeCoverage]
    internal sealed class MemberNotNullWhenAttribute(bool returnValue, params string[] members) : Attribute
    {
        public MemberNotNullWhenAttribute(bool returnValue, string member) : this(returnValue, [member])
        {
        }

        public bool ReturnValue { get; } = returnValue;

        public string[] Members { get; } = members;
    }
}
