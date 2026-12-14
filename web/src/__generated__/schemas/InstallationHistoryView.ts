/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { InstallationOverride } from './InstallationOverride';
import type { InstallationSite } from './InstallationSite';
import type { InstallationTarget } from './InstallationTarget';
import type { InstallationChange } from './enums/InstallationChange';
import type { UpdateTrigger } from './enums/UpdateTrigger';

export type InstallationHistoryView = { 
  actor?: string; 
  at?: Date; 
  change?: InstallationChange; 
  from?: InstallationTarget; 
  override?: InstallationOverride; 
  results?: Record<string, InstallationSite>; 
  to?: InstallationTarget; 
  trigger?: UpdateTrigger; 
};
