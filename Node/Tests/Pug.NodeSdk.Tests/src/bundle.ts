/********************************************************************************
* bundle.ts                                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
import { resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

export const bundle: string = process.env.PUG_NODE_SDK_DIR ?? fileURLToPath(new URL("../../../../BIN/Debug/Pug.NodeSdk/", import.meta.url));

interface BundleModules {
  "connection.js": typeof import("../../../Src/Pug.NodeSdk/src/connection.js");
  "index.js": typeof import("../../../Src/Pug.NodeSdk/src/index.js");
  "framing.js": typeof import("../../../Src/Pug.NodeSdk/src/framing.js");
}

export function importModule<Name extends keyof BundleModules>(name: Name): Promise<BundleModules[Name]> {
  return import(pathToFileURL(resolve(bundle, name)).href);
}
