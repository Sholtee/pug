/********************************************************************************
* RpcErrorCode.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/

namespace Pug.Tooling.Ipc
{
    /// <summary>Numeric error codes returned to IPC clients.</summary>
    internal enum RpcErrorCode
    {
        /// <summary>The frame body contains invalid UTF-8, malformed JSON, or duplicate object properties.</summary>
        ParseError = -32700,

        /// <summary>The body is valid JSON but violates the request format, for example by omitting the method name.</summary>
        InvalidRequest = -32600,

        MethodNotFound = -32601,
        InvalidParams = -32602,
        InternalError = -32603,
        UnknownHandle = -32001
    }
}
