/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { InstallationSiteState } from './enums/InstallationSiteState';
import type { SiteFailureKind } from './enums/SiteFailureKind';

export type InstallationSite = { 
  at?: Date; 
  error?: string | null; 
  failure?: SiteFailureKind; 
  manifestId?: string | null; 
  savedManifestId?: string | null; 
  state?: InstallationSiteState; 
};
