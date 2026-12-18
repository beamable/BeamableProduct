/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleListing } from './BundleListing';
import type { PlacedComponentGroup } from './PlacedComponentGroup';
import type { PlacedInstallation } from './PlacedInstallation';

export type PlacedBundle = { 
  acquired?: boolean; 
  componentGroups?: PlacedComponentGroup[]; 
  installation?: PlacedInstallation; 
  latestVersion?: bigint | string; 
  listing?: BundleListing; 
  name?: string; 
  owned?: boolean; 
};
