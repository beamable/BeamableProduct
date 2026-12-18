/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleComponent } from './BundleComponent';
import type { BundleComponentGroup } from './BundleComponentGroup';
import type { BundleDep } from './BundleDep';

export type PublishReleaseRequest = { 
  compatibleSince?: Record<string, bigint | string>; 
  componentGroups?: BundleComponentGroup[]; 
  components?: BundleComponent[]; 
  dependencies?: BundleDep[]; 
  irreversibleDataChange?: boolean; 
  name?: string; 
  tag?: string | null; 
};
