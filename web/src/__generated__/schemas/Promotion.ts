/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { Promotable } from './Promotable';
import type { ServiceEntryKind } from './enums/ServiceEntryKind';

export type Promotion = { 
  destination: Promotable; 
  id: string; 
  source: Promotable; 
  kind?: ServiceEntryKind; 
  warning?: string | null; 
};
