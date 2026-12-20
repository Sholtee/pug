/********************************************************************************
* host.test.ts                                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { beforeAll, describe, test, type TestContext } from "vitest";
import { fileURLToPath } from "node:url";
import { importModule } from "./bundle.js";

import type * as SDK from "../../../Src/Pug.NodeSdk/src/index.js";

let createClient: typeof SDK.createClient;

beforeAll(async () => {
  ({ createClient } = await importModule("index.js"));
});

describe("IpcHost", () => {
  test("ShouldReportExitCodeAndStderrOnStartupFailure", async () => {
    const hostCommand: string[] = [process.execPath, "-e", "console.error('startup failed'); process.exitCode = 17"];
    await assert.rejects(createClient({ hostCommand }), /code 17.*startup failed/s);
  });

  test.each(["READY ", "NOT READY /socket"])("ShouldRejectInvalidReadinessLine(%j)", async line => {
    await assert.rejects(createClient({ hostCommand: [process.execPath, "-e", "console.log(process.argv[1])", line] }),
      { message: `Unexpected IPC host readiness line: ${line}` });
  });

  test("ShouldReportMissingExecutableAtStartup", async () => {
    const missing: string = fileURLToPath(new URL("./missing-host-executable", import.meta.url));
    await assert.rejects(createClient({ hostCommand: [missing] }), { code: "ENOENT" });
  });

  test("ShouldRejectASecondHostOnAnOccupiedEndpoint", async context => {
    const pipeNameSuffix: string = randomUUID();
    await startHost(context, { pipeNameSuffix });
    await assert.rejects(startHost(context, { pipeNameSuffix }), /IPC host exited \(code 1\)/);
  });

  test("ShouldFreeAnEndpointWhenItsOwnerCloses", async context => {
    const
      pipeNameSuffix: string = randomUUID(),
      owner: SDK.Client = await startHost(context, { pipeNameSuffix });
    await owner.close();
    await assert.doesNotReject(startHost(context, { pipeNameSuffix }));
  });

  test("ShouldKeepOtherHostsReachableWhenOneCloses", async context => {
    const
      owner: SDK.Client = await startHost(context),
      other: SDK.Client = await startHost(context);
    await owner.close();
    await assert.doesNotReject(other.createCompiler());
  });

  test("ShouldAllowRepeatedClientClose", async context => {
    const client: SDK.Client = await startHost(context);
    await client.close();
    await assert.doesNotReject(client.close());
  });

  test("ShouldRejectCallsAfterClientClose", async context => {
    const client: SDK.Client = await startHost(context);
    await client.close();
    await assert.rejects(client.createCompiler(), /closed/);
  });
});

async function startHost({ onTestFinished }: TestContext, options?: SDK.ClientOptions): Promise<SDK.Client> {
  const client: SDK.Client = await createClient(options);
  onTestFinished(() => client.close());
  return client;
}
