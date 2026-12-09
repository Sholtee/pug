/********************************************************************************
* reply.d.mts                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
export interface RpcErrorDetails {
  code: number;
  message: string;
  data?: unknown;
}

export type RpcReply = { jsonrpc: "2.0"; id: string } & (
  | { result: unknown; error?: never }
  | { error: RpcErrorDetails; result?: never }
);
