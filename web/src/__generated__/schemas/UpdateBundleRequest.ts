/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleListing } from './BundleListing';
import type { BundleVisibility } from './enums/BundleVisibility';

export type UpdateBundleRequest = { 
  autoUpdateRequired?: boolean | null; 
  listing?: BundleListing; 
  name?: string; 
  visibility?: BundleVisibility; 
};
