/********************************************************************************
* RequiresUnreferencedCodeAttribute.cs                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Indicates that a member may access code removed by trimming.
    /// </summary>
    /// <seealso href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.CoreLib/src/System/Diagnostics/CodeAnalysis/RequiresUnreferencedCodeAttribute.cs#L20">.NET runtime source</seealso>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Class, Inherited = false)]
    [ExcludeFromCodeCoverage]
    internal sealed class RequiresUnreferencedCodeAttribute(string message) : Attribute
    {
        public string Message { get; } = message;

        public string? Url { get; set; }
    }
}
