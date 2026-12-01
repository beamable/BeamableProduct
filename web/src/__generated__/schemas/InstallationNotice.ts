/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleNoticeView } from './BundleNoticeView';
import type { InstallationUpdate } from './InstallationUpdate';
import type { VersionStatus } from './enums/VersionStatus';

export type InstallationNotice = { 
  bundle?: string; 
  notice?: BundleNoticeView; 
  replacementVersion?: bigint | string | null; 
  status?: VersionStatus; 
  update?: InstallationUpdate; 
  version?: bigint | string; 
};
