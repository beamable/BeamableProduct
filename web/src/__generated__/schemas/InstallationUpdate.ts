/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BlockingDependency } from './BlockingDependency';
import type { InstallationUpdateState } from './enums/InstallationUpdateState';
import type { UpdateTrigger } from './enums/UpdateTrigger';

export type InstallationUpdate = { 
  at?: Date; 
  blockedBy?: BlockingDependency[] | null; 
  heldByOverrides?: string[] | null; 
  leaseUntil?: Date | null; 
  reason?: string | null; 
  runId?: string; 
  state?: InstallationUpdateState; 
  trigger?: UpdateTrigger; 
  version?: bigint | string; 
};
