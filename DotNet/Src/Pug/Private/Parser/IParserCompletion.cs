/********************************************************************************
* IParserCompletion.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Parser
{
    /// <summary>
    /// A node parser's state that needs to finish validation after document mode resolution.
    /// </summary>
    internal interface IParserCompletion
    {
        void Complete(DocumentMode mode, DiagnosticBag diagnostics);
    }
}
