/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleNoticeView } from './BundleNoticeView';
import type { BundleRelease } from './BundleRelease';

export type ListReleasesResponse = { 
  freshnessTimestamp?: Date | null; 
  nextCursor?: string | null; 
  notices?: BundleNoticeView[]; 
  records?: BundleRelease[]; 
  tags?: Record<string, bigint | string>; 
};
