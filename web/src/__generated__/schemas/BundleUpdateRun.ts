/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { UpdateRunLease } from './UpdateRunLease';
import type { UpdateRunState } from './enums/UpdateRunState';
import type { UpdateTrigger } from './enums/UpdateTrigger';

export type BundleUpdateRun = { 
  attempts?: number; 
  brakes?: number; 
  bundle?: string; 
  createdAt?: Date; 
  failures?: number; 
  id?: string; 
  lease?: UpdateRunLease; 
  noticeId?: string | null; 
  pausedAt?: Date | null; 
  state?: UpdateRunState; 
  trigger?: UpdateTrigger; 
  updatedAt?: Date; 
  version?: bigint | string | null; 
};
