/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { AdvisorySeverity } from './enums/AdvisorySeverity';
import type { BundleNoticeKind } from './enums/BundleNoticeKind';

export type CreateBundleNoticeRequest = { 
  acquisitionsEnd?: Date | null; 
  advisoryId?: string | null; 
  endOfLife?: Date | null; 
  endOfSupport?: Date | null; 
  kind?: BundleNoticeKind; 
  link?: string | null; 
  maxVersion?: bigint | string | null; 
  message?: string; 
  minVersion?: bigint | string | null; 
  name?: string; 
  replacementTag?: string | null; 
  replacementVersion?: bigint | string | null; 
  severity?: AdvisorySeverity; 
  updateBy?: Date | null; 
};
