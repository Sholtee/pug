/********************************************************************************
* RpcDispatcher.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Ipc
{
    using Properties;

    /// <summary>Signals that a handler could not resolve a connection-owned handle.</summary>
    [SuppressMessage("Design", "CA1032", Justification = "This internal signal carries no exception details across the wire.")]
    [SuppressMessage("Design", "CA1064", Justification = "Only host handlers can signal an unknown handle.")]
    internal sealed class UnknownHandleException : Exception;

    /// <summary>Identifies a wire field rejected while applying the caller's settings.</summary>
    [SuppressMessage("Design", "CA1032", Justification = "The dispatcher needs the invalid parameter and its cause.")]
    [SuppressMessage("Design", "CA1064", Justification = "Only host handlers can identify an invalid RPC parameter.")]
    internal sealed class InvalidRpcParameterException(string field, Exception cause) : Exception(cause.Message, cause)
    {
        public string Field { get; } = field;
    }

    /// <summary>Binds named parameters, validates them and dispatches a single JSON-RPC message.</summary>
    /// <remarks>Adding a handler produces an independent dispatcher. Dispatches may overlap on any instance.</remarks>
    internal sealed class RpcDispatcher
    {
        #region Private
        private readonly ReadOnlyDictionary<string, Handler> _handlers = ReadOnlyDictionary<string, Handler>.Empty;

        private delegate Task<byte[]> Handler(JsonElement parameters, string id, CancellationToken cancellationToken);

        private sealed record FieldError(string Path, string Message);

        private RpcDispatcher(RpcDispatcher previous, string name, Handler handler)
        {
            Dictionary<string, Handler> handlers = new(previous._handlers, StringComparer.Ordinal) { { name, handler } };
            _handlers = new ReadOnlyDictionary<string, Handler>(handlers);
        }

        private static byte[] Error(string? id, RpcErrorCode code, string message, IEnumerable<FieldError>? data = null) => JsonSerializer.SerializeToUtf8Bytes
        (
            new RpcErrorReply
            {
                Version = RpcRequest.ProtocolVersion,
                Id = id,
                Error = new RpcErrorDetails
                {
                    Code = (int) code,
                    Message = message,
                    Data = data
                }
            },
            Program.JsonOptions
        );

        private static byte[] InvalidParams(string id, params IEnumerable<FieldError> errors) =>
            Error(id, RpcErrorCode.InvalidParams, Resources.InvalidParams, errors);

        private static byte[] InvalidField(string id, string path) => InvalidParams
        (
            id,
            new FieldError(path, Resources.InvalidField)
        );

        [SuppressMessage("Design", "CA1031", Justification = "The RPC boundary translates unexpected handler failures to a per-request internal error.")]
        private async Task<byte[]?> DispatchRequestAsync(JsonDocument document, CancellationToken cancellationToken)
        {
            if (!RpcRequest.TryRead(document.RootElement, out RpcRequest? request))
                return Error(null, RpcErrorCode.InvalidRequest, Resources.InvalidRequest);

            if (request.Id is not { } id)
                return null;

            if (!_handlers.TryGetValue(request.Method, out Handler? handler))
                return Error(id, RpcErrorCode.MethodNotFound, Resources.MethodNotFound);

            try
            {
                return await handler(request.Parameters, id, cancellationToken);
            }
            catch (InvalidRpcParameterException error)
            {
                return InvalidParams
                (
                    id,
                    new FieldError("$." + JsonNamingPolicy.CamelCase.ConvertName(error.Field), error.Message)
                );
            }
            catch (UnknownHandleException)
            {
                return Error(id, RpcErrorCode.UnknownHandle, Resources.UnknownHandle);
            }
            catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // A failed call must not expose host exceptions or break unrelated calls.
                return Error(id, RpcErrorCode.InternalError, Resources.InternalError);
            }
        }
        #endregion

        public RpcDispatcher() { }

        /// <summary>Returns a dispatcher with the additional method. The original keeps its registrations.</summary>
        public RpcDispatcher WithHandler<TParams, TResult>(string name, Func<TParams, CancellationToken, Task<TResult>> handler) where TParams : class
        {
            return new RpcDispatcher(this, name, InvokeAsync);

            async Task<byte[]> InvokeAsync(JsonElement parameters, string id, CancellationToken cancellationToken)
            {
                TParams model;
                try
                {
                    switch (parameters.ValueKind)
                    {
                        case JsonValueKind.Undefined:
                            // The protocol treats omitted params as {} so validation can report each missing field.
                            // An explicit null is invalid for the whole parameter object.
                            model = JsonSerializer.Deserialize<TParams>("{}"u8, Program.JsonOptions)!;
                            break;
                        case JsonValueKind.Object:
                            model = parameters.Deserialize<TParams>(Program.JsonOptions)!;
                            break;
                        default:
                            return InvalidField(id, "$");
                    }
                }
                catch (JsonException error)
                {
                    return InvalidField(id, error.Path ?? "$");
                }

                List<ValidationResult> errors = [];
                if
                (
                    !await Validator.TryValidateObjectAsync
                    (
                        model,
                        new ValidationContext(model),
                        errors,
                        validateAllProperties: true,
                        cancellationToken
                    )
                )
                    return InvalidParams
                    (
                        id,
                        from error in errors
                        from member in error.MemberNames.DefaultIfEmpty(string.Empty)
                        select new FieldError
                        (
                            member.Length == 0 ? "$" : "$." + JsonNamingPolicy.CamelCase.ConvertName(member),
                            error.ErrorMessage ?? Resources.InvalidValue
                        )
                    );

                TResult result = await handler(model, cancellationToken);
                return JsonSerializer.SerializeToUtf8Bytes
                (
                    new RpcSuccessReply<TResult>
                    {
                        Version = RpcRequest.ProtocolVersion,
                        Id = id,
                        Result = result
                    },
                    Program.JsonOptions
                );
            }
        }

        /// <summary>Registers a synchronous handler that returns a JSON null result on success.</summary>
        public RpcDispatcher WithHandler<TParams>(string name, Action<TParams> handler) where TParams : class => WithHandler<TParams, object?>
        (
            name,
            (parameters, _) =>
            {
                handler(parameters);
                return Task.FromResult<object?>(null);
            }
        );

        /// <summary>Returns a UTF-8 response body, or null for an unsupported notification.</summary>
        public async Task<byte[]?> DispatchAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // JsonDocument defers decoding strings, including values the dispatcher may never read.
                if (Utf8.IsValid(body.Span))
                {
                    using JsonDocument document = JsonDocument.Parse
                    (
                        body,
                        new JsonDocumentOptions { AllowDuplicateProperties = false }
                    );
                    return await DispatchRequestAsync(document, cancellationToken);
                }
            }
            catch (JsonException)
            {
                // The frame is intact, so the peer can continue with the next message.
            }
            catch (InvalidOperationException)
            {
                // System.Text.Json decodes escaped UTF-16 surrogate pairs on property access.
            }
            return Error(null, RpcErrorCode.ParseError, Resources.ParseError);
        }
    }
}
