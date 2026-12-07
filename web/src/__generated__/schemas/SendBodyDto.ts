/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { GoalDto } from './GoalDto';
import type { JourneyOfferDto } from './JourneyOfferDto';
import type { JourneyOfferGroupDto } from './JourneyOfferGroupDto';
import type { JourneyOfferDelivery } from './enums/JourneyOfferDelivery';

export type SendBodyDto = { 
  deliveryMaxWaitMs?: bigint | string | null; 
  goals?: GoalDto[]; 
  journeyOfferGroups?: JourneyOfferGroupDto[] | null; 
  journeyOffers?: JourneyOfferDto[] | null; 
  maxWaitMs?: bigint | string; 
  message?: string; 
  offerDelivery?: JourneyOfferDelivery; 
  offerMaxGrantWaitMs?: bigint | string | null; 
  railFederationId?: string; 
  targetPid?: string; 
};
