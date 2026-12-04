/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { AuthorDto } from './AuthorDto';
import type { QueueConflictDto } from './QueueConflictDto';
import type { JourneyLifecycle } from './enums/JourneyLifecycle';

export type JourneySummaryDto = { 
  acceptedRealms?: string[]; 
  archived?: boolean; 
  createdAt?: Date | null; 
  createdBy?: AuthorDto; 
  endAt?: Date | null; 
  journeyId?: string; 
  name?: string; 
  phase?: JourneyLifecycle; 
  publishedAt?: Date | null; 
  publishedBy?: AuthorDto; 
  queueCheck?: QueueConflictDto[] | null; 
  reviewedAt?: Date | null; 
  reviewedBy?: AuthorDto; 
  startAt?: Date | null; 
  submittedAt?: Date | null; 
  submittedBy?: AuthorDto; 
  tags?: string[]; 
  version?: number; 
};
