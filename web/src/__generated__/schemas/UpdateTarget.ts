/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { InstallationTarget } from './InstallationTarget';
import type { UpdateMove } from './UpdateMove';
import type { SiteFailureKind } from './enums/SiteFailureKind';
import type { UpdateTargetState } from './enums/UpdateTargetState';

export type UpdateTarget = { 
  at?: Date; 
  cid?: string; 
  failure?: SiteFailureKind; 
  from?: InstallationTarget; 
  group?: string[]; 
  installationId?: string; 
  moves?: UpdateMove[] | null; 
  reason?: string | null; 
  runId?: string; 
  state?: UpdateTargetState; 
  to?: bigint | string | null; 
  zoneId?: string; 
};
