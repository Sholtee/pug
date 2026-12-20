/********************************************************************************
* vitest.config.ts                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
import { resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";
import { bundle } from "./src/bundle.js";

export default defineConfig({
  server: {
    fs: {
      allow: [fileURLToPath(new URL(".", import.meta.url)), resolve(bundle)],
    },
  },
  test: {
    // Cold IPC host startup can exceed Vitest's five-second default.
    testTimeout: 30_000,
    coverage: {
      provider: "v8",
      allowExternal: true,
      include: [resolve(bundle, "*.js").replaceAll("\\", "/")],
      // Vitest cleans this directory. Write the final XML alongside the other projects' reports.
      reportsDirectory: "../../../Artifacts/Tests/Pug.NodeSdk.Tests",
      reporter: [["cobertura", {
        file: "../Pug.NodeSdk.Tests.Coverage.xml",
        projectRoot: fileURLToPath(new URL("../../../", import.meta.url)),
      }]],
    },
  },
});
