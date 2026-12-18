/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { JourneyLifecycle } from './enums/JourneyLifecycle';

export type QueueConflictDto = { 
  blocking?: boolean; 
  experiment?: boolean; 
  from?: Date; 
  journeyId?: string; 
  name?: string; 
  phase?: JourneyLifecycle; 
  to?: Date; 
  version?: number; 
};
