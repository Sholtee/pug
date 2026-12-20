/********************************************************************************
* integration.test.ts                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
import assert from "node:assert/strict";
import { fileURLToPath } from "node:url";
import { beforeAll, beforeEach, describe, test } from "vitest";
import { importModule } from "./bundle.js";

import type * as SDK from "../../../Src/Pug.NodeSdk/src/index.js";

describe("PugFileCompilation", () => {
  const workingDirectory: string = fileURLToPath(new URL("../PugFiles/", import.meta.url));

  let
    sdk: typeof SDK,
    client: SDK.Client,
    compiler: SDK.Compiler;

  beforeAll(async () => {
    sdk = await importModule("index.js");
    client = await sdk.createClient();
    // Vitest awaits the cleanup returned by beforeAll when the suite ends, so no separate afterAll hook is needed.
    return () => client.close();
  });

  beforeEach(async () => {
    compiler = await client.createCompiler({ workingDirectory });
  });

  test("ShouldRenderRelativeIncludesWithJsonListData", async () => {
    const page: SDK.Compilation = await compiler.compileFile("Page.pug");
    assert.equal(await page.render({ name: "Zoë & Lin", items: [{ name: "Tea" }, { name: "Coffee" }] }),
      "<main><p>Hello, Zoë &amp; Lin!</p><ul><li>Tea</li><li>Coffee</li></ul></main>");
  });

  test("ShouldReuseCompiledTemplateAfterCompilerRelease", async () => {
    const greeting: SDK.Compilation = await compiler.compileFile("Greeting.pug");
    await compiler.release();
    assert.deepEqual(await Promise.all([greeting.render({ name: "Ada" }), greeting.render({ name: "Lin" })]),
      ["<p>Hello, Ada!</p>", "<p>Hello, Lin!</p>"]);
  });

  test("ShouldIdentifyTheSourceFileOfAnUndefinedName", async () => {
    await assert.rejects(compiler.compileFile("Invalid.pug"), error =>
      error instanceof sdk.CompilationError && error.diagnostics.some(diagnostic =>
        diagnostic.severity === "error" && diagnostic.code === "CS0103" && diagnostic.document?.name === "Invalid.pug"));
  });
});
