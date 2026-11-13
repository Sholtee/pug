/********************************************************************************
* CompositionDirective.cs                                                        *
*                                                                               *
* Author: OpenAI                                                                *
********************************************************************************/
namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Identifies an include, filtered include, or inheritance directive that can request a source.
    /// </summary>
    /// <remarks>A default directive is not a valid request origin.</remarks>
    internal readonly union CompositionDirective(IncludeToken, IncludePathToken, ExtendsToken)
    {
        /// <summary>
        /// Gets the directive's shared path and source information.
        /// </summary>
        public readonly ValueToken<string> Token => (ValueToken<string>) Value;
    }
}
