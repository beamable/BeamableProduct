/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleNoticeView } from './BundleNoticeView';
import type { InstallationUpdate } from './InstallationUpdate';
import type { VersionStatus } from './enums/VersionStatus';

export type LibraryInstallation = { 
  notice?: BundleNoticeView; 
  notices?: BundleNoticeView[]; 
  status?: VersionStatus; 
  uninstalling?: boolean; 
  update?: InstallationUpdate; 
  version?: bigint | string; 
  zoneId?: string; 
};
