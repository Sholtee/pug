/********************************************************************************
* framing.ts                                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
* Description: Encodes RPC requests and decodes replies from a byte stream.     *
********************************************************************************/
import type { RpcReply, RpcRequest } from "./rpc.js";

const
  maxHeaderBytes: number = 128,
  maxBodyBytes: number = 16 * 1024 * 1024,
  utf8: TextDecoder = new TextDecoder("utf-8", { fatal: true });

export function encodeRequest(request: RpcRequest): string {
  const
    body: string = JSON.stringify(request),
    length: number = Buffer.byteLength(body);
  if (length > maxBodyBytes)
    throw new RangeError("IPC request exceeds the 16 MiB frame limit.");

  return `Content-Length: ${length}\r\n\r\n${body}`;
}

export async function* readReplies(stream: AsyncIterable<Buffer>): AsyncGenerator<RpcReply> {
  const header: Buffer = Buffer.alloc(maxHeaderBytes);
  let
    headerLength: number = 0,
    body: Buffer | undefined,
    written: number = 0;

  for await (const chunk of stream) {
    let offset: number = 0;
    while (offset < chunk.length) {
      if (!body) {
        if (headerLength === maxHeaderBytes)
          throw new Error("IPC frame header exceeds 128 bytes.");

        header[headerLength++] = chunk[offset++];
        if (headerLength < 4 || header.readUInt32BE(headerLength - 4) !== 0x0d0a0d0a)
          continue;

        const
          match: RegExpExecArray | null = /^Content-Length: ([0-9]+)\r\n\r\n$/.exec(header.toString("latin1", 0, headerLength)),
          length: number | null = match && Number(match[1]);
        if (!length || length > maxBodyBytes)
          throw new Error("Invalid IPC reply Content-Length.");

        body = Buffer.allocUnsafe(length);
        headerLength = 0;
        written = 0;
      }

      const count: number = Math.min(chunk.length - offset, body.length - written);
      chunk.copy(body, written, offset, offset + count);
      offset += count;
      written += count;
      if (written === body.length) {
        yield JSON.parse(utf8.decode(body));
        body = undefined;
      }
    }
  }

  if (headerLength || body)
    throw new Error("IPC host disconnected during a reply frame.");
}
