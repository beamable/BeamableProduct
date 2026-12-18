/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { SourceArchiveSize } from './SourceArchiveSize';

export type BundleRelease = { 
  bundleName?: string; 
  checksum?: string; 
  compatibleSince?: Record<string, bigint | string>; 
  images?: Record<string, string>; 
  irreversibleDataChange?: boolean; 
  publishedAt?: Date; 
  publishedBy?: string | null; 
  sourceArchives?: Record<string, SourceArchiveSize>; 
  version?: bigint | string; 
  yanked?: boolean; 
  yankedAt?: Date | null; 
  yankedBy?: string | null; 
};
