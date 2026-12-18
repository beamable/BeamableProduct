/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { AdvisorySeverity } from './enums/AdvisorySeverity';
import type { BundleNoticeKind } from './enums/BundleNoticeKind';
import type { BundleNoticeSource } from './enums/BundleNoticeSource';
import type { VersionStatus } from './enums/VersionStatus';

export type BundleNoticeView = { 
  acquisitionsEnd?: Date | null; 
  advisoryId?: string | null; 
  endOfLife?: Date | null; 
  endOfSupport?: Date | null; 
  id?: string; 
  kind?: BundleNoticeKind; 
  link?: string | null; 
  maxVersion?: bigint | string | null; 
  message?: string; 
  minVersion?: bigint | string | null; 
  replacementTag?: string | null; 
  replacementVersion?: bigint | string | null; 
  resolvedAt?: Date | null; 
  severity?: AdvisorySeverity; 
  source?: BundleNoticeSource; 
  status?: VersionStatus; 
  updateBy?: Date | null; 
};
