/********************************************************************************
* framing.test.mts                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
import assert from "node:assert/strict";
import { Readable } from "node:stream";
import { beforeAll, describe, test } from "vitest";
import { importModule } from "./bundle.mjs";

import type * as Framing from "../../../Src/Pug.NodeSdk/src/framing.mjs";

let
  encodeRequest: typeof Framing.encodeRequest,
  readReplies: typeof Framing.readReplies;

beforeAll(async () => {
  ({ encodeRequest, readReplies } = await importModule("framing.mjs"));
});

describe("IPC framing", () => {
  test("should decode a UTF-8 character split across chunks", async () => {
    const wire: Buffer = Buffer.from('Content-Length: 6\r\n\r\n"🌍"');
    assert.deepEqual(await collect(Array.from(wire, byte => Buffer.from([byte]))), ["🌍"]);
  });

  test("should yield each frame from a single chunk in order", async () => {
    const wire: Buffer = Buffer.from("Content-Length: 1\r\n\r\n1Content-Length: 4\r\n\r\nnull");
    assert.deepEqual(await collect([wire]), [1, null]);
  });

  const cases: [string, string, RegExp][] = [
    ["an oversized header", "x".repeat(129), /128 bytes/],
    ["an oversized body", "Content-Length: 16777217\r\n\r\n", /Content-Length/],
    ["an invalid length", "Content-Length: -1\r\n\r\n", /Content-Length/],
    ["an unfinished header", "Content-Length: ", /disconnected/],
    ["an unfinished body", "Content-Length: 2\r\n\r\n1", /disconnected/],
  ];
  test.each(cases)("should reject a reply with %s", async (_scenario, wire, expected) => {
    await assert.rejects(collect([Buffer.from(wire)]), expected);
  });

  test("should reject oversized requests before writing a frame", () => {
    assert.throws(() => encodeRequest({
      jsonrpc: "2.0", id: "1", method: "compiler.compileFile",
      params: { handle: 1, path: "x".repeat(16 * 1024 * 1024) },
    }), RangeError);
  });
});

async function collect(chunks: Buffer[]): Promise<unknown[]> {
  const replies: unknown[] = [];
  for await (const reply of readReplies(Readable.from(chunks)))
    replies.push(reply);
  return replies;
}