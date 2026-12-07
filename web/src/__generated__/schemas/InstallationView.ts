/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleNoticeView } from './BundleNoticeView';
import type { InstallationSite } from './InstallationSite';
import type { InstallationTarget } from './InstallationTarget';
import type { InstallationUpdate } from './InstallationUpdate';
import type { OverrideView } from './OverrideView';
import type { VersionStatus } from './enums/VersionStatus';

export type InstallationView = { 
  autoUpdateLocked?: boolean; 
  bundle?: string; 
  notice?: BundleNoticeView; 
  notices?: BundleNoticeView[]; 
  overrides?: OverrideView[]; 
  sites?: Record<string, InstallationSite>; 
  status?: VersionStatus; 
  target?: InstallationTarget; 
  uninstalling?: boolean; 
  update?: InstallationUpdate; 
  updatedAt?: Date; 
  zoneId?: string; 
};
