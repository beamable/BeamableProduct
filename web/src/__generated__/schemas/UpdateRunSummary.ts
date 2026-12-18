/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { UpdateRunState } from './enums/UpdateRunState';
import type { UpdateTrigger } from './enums/UpdateTrigger';

export type UpdateRunSummary = { 
  attempts?: number; 
  bundle?: string; 
  createdAt?: Date; 
  failures?: number; 
  id?: string; 
  noticeId?: string | null; 
  pausedAt?: Date | null; 
  state?: UpdateRunState; 
  targets?: Record<string, number>; 
  trigger?: UpdateTrigger; 
  updatedAt?: Date; 
  version?: bigint | string | null; 
};
