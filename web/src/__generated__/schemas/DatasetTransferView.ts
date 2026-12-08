/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { TransferError } from './TransferError';
import type { TransferState } from './enums/TransferState';

export type DatasetTransferView = { 
  id: string; 
  error?: string | null; 
  errors?: TransferError[]; 
  execution?: string | null; 
  expectedBytes?: bigint | string | null; 
  expectedFiles?: bigint | string | null; 
  failedFiles?: bigint | string; 
  finishedAt?: Date | null; 
  skippedFiles?: bigint | string; 
  startedAt?: Date; 
  state?: TransferState; 
};
