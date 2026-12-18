/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { DependencyBlockKind } from './enums/DependencyBlockKind';

export type DependencyBlocker = { 
  bundle?: string; 
  installedVersion?: bigint | string | null; 
  kind?: DependencyBlockKind; 
  max?: bigint | string | null; 
  min?: bigint | string; 
};
