/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { SuggestedDependency } from './SuggestedDependency';

export type AcquisitionPlanResponse = { 
  canAcquire?: boolean; 
  missingHardDependencies?: string[]; 
  name?: string; 
  refusals?: string[]; 
  suggestedDependencies?: SuggestedDependency[]; 
  warnings?: string[]; 
};
