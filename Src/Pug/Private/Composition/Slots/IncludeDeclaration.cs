/********************************************************************************
* IncludeDeclaration.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Identifies the ordinary or filtered include directive owned by an include slot.
    /// </summary>
    /// <remarks>Slots require a non-null directive; a default declaration is not a valid slot input.</remarks>
    internal union IncludeDeclaration(IncludeToken, IncludePathToken)
    {
        /// <summary>
        /// Gets the directive's shared path and source information.
        /// </summary>
        public readonly ValueToken<string> Token => (ValueToken<string>) Value;
    }
}
