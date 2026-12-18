/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { AnalyticsEventsImportSpec } from './AnalyticsEventsImportSpec';
import type { JsonNode } from './JsonNode';
import type { ConnectorState } from './enums/ConnectorState';

export type DatasetConnector = { 
  bytesReceived?: bigint | string; 
  eventsPublished?: bigint | string; 
  lastBatchAt?: Date | null; 
  lastReceivedAt?: Date | null; 
  recent?: Record<string, JsonNode>[]; 
  recordsSkipped?: bigint | string; 
  requestsReceived?: bigint | string; 
  requestsRepeated?: bigint | string; 
  rowsDropped?: bigint | string; 
  spec?: AnalyticsEventsImportSpec; 
  state?: ConnectorState; 
};
