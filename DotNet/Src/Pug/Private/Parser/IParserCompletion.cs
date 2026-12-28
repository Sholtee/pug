/********************************************************************************
* IParserCompletion.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Parser
{
    /// <summary>
    /// Lets a node parser's state validate the assembled document before the parser returns it.
    /// </summary>
    /// <remarks>
    /// Completion runs even after error recovery. Errors added to the shared diagnostics
    /// prevent the parser from returning the document.
    /// </remarks>
    internal interface IParserCompletion
    {
        void Complete(Document document, DiagnosticBag diagnostics);
    }
}
