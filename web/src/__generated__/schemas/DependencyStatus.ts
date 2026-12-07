/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleDependencyKind } from './enums/BundleDependencyKind';

export type DependencyStatus = { 
  acquired?: boolean; 
  inRange?: boolean; 
  installedVersion?: bigint | string | null; 
  kind?: BundleDependencyKind; 
  max?: bigint | string | null; 
  min?: bigint | string; 
  name?: string; 
};
