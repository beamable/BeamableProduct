/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { GraphEdgeDto } from './GraphEdgeDto';
import type { GraphNodeDto } from './GraphNodeDto';
import type { JourneyAuditDto } from './JourneyAuditDto';
import type { JourneyConfigDto } from './JourneyConfigDto';

export type JourneyGraphDto = { 
  audit?: JourneyAuditDto; 
  config?: JourneyConfigDto; 
  edges?: GraphEdgeDto[]; 
  journeyId?: string; 
  nodes?: GraphNodeDto[]; 
  version?: number; 
};
