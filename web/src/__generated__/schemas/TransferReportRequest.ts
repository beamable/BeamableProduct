/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { TransferError } from './TransferError';
import type { TransferState } from './enums/TransferState';

export type TransferReportRequest = { 
  error?: string | null; 
  errors?: TransferError[] | null; 
  execution?: string | null; 
  expectedBytes?: bigint | string | null; 
  expectedFiles?: bigint | string | null; 
  failedFiles?: bigint | string | null; 
  skippedFiles?: bigint | string | null; 
  state?: TransferState; 
};
