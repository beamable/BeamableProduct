/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleListing } from './BundleListing';
import type { BundleMount } from './BundleMount';
import type { BundleNoticeView } from './BundleNoticeView';
import type { BundleVisibility } from './enums/BundleVisibility';

export type BundleSummaryView = { 
  autoUpdateRequired?: boolean; 
  latestMounts?: BundleMount[]; 
  latestVersion?: bigint | string; 
  listing?: BundleListing; 
  name?: string; 
  notices?: BundleNoticeView[]; 
  ownerCid?: string; 
  placementSearch?: boolean; 
  tags?: Record<string, bigint | string>; 
  visibility?: BundleVisibility; 
};
