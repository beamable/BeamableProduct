/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { AdvisorySeverity } from './enums/AdvisorySeverity';

export type UpdateBundleNoticeRequest = { 
  acquisitionsEnd?: Date | null; 
  advisoryId?: string | null; 
  endOfLife?: Date | null; 
  endOfSupport?: Date | null; 
  id?: string; 
  link?: string | null; 
  message?: string | null; 
  name?: string; 
  replacementTag?: string | null; 
  replacementVersion?: bigint | string | null; 
  resolve?: boolean; 
  severity?: AdvisorySeverity; 
  updateBy?: Date | null; 
};
