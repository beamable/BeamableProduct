/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { SourceDeliveryError } from './SourceDeliveryError';
import type { SourceDeliveryState } from './enums/SourceDeliveryState';

export type SourceDeliveryView = { 
  accountId?: string; 
  branch?: string | null; 
  bundle?: string; 
  commit?: string | null; 
  components?: string[]; 
  connectionId?: string; 
  createdAt?: Date; 
  error?: SourceDeliveryError; 
  id?: string; 
  pullRequestUrl?: string | null; 
  reviewUrl?: string | null; 
  scope?: string; 
  state?: SourceDeliveryState; 
  updatedAt?: Date; 
  version?: bigint | string; 
  workspace?: string; 
};
