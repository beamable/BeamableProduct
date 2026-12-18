/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleSummaryView } from './BundleSummaryView';
import type { LibraryInstallation } from './LibraryInstallation';

export type LibraryEntry = { 
  acquired?: boolean; 
  acquiredAt?: Date | null; 
  bundle?: string; 
  installations?: LibraryInstallation[]; 
  owned?: boolean; 
  summary?: BundleSummaryView; 
};
