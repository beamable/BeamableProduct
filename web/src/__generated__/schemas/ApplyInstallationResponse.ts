/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { InstallationSite } from './InstallationSite';
import type { InstallationView } from './InstallationView';
import type { InstallationChange } from './enums/InstallationChange';

export type ApplyInstallationResponse = { 
  bundle?: string; 
  change?: InstallationChange; 
  installation?: InstallationView; 
  results?: Record<string, InstallationSite>; 
  warnings?: string[]; 
};
