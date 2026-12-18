/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { DependencyBlocker } from './DependencyBlocker';
import type { InstallationTarget } from './InstallationTarget';
import type { NameConflict } from './NameConflict';
import type { SitePlan } from './SitePlan';
import type { InstallationChange } from './enums/InstallationChange';

export type InstallationPlan = { 
  autoUpdateLocked?: boolean; 
  blockers?: DependencyBlocker[]; 
  bundle?: string; 
  change?: InstallationChange; 
  compatible?: boolean | null; 
  conflicts?: NameConflict[]; 
  detach?: string[]; 
  from?: InstallationTarget; 
  hash?: string; 
  refusals?: string[]; 
  sites?: SitePlan[]; 
  to?: InstallationTarget; 
  warnings?: string[]; 
  zoneId?: string; 
};
