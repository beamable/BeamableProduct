/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { InstalledBundleRealms } from './InstalledBundleRealms';

export type ApplyInstallationRequest = { 
  autoUpdate?: boolean | null; 
  componentGroups?: string[] | null; 
  detach?: string[] | null; 
  hash?: string; 
  name?: string; 
  realms?: InstalledBundleRealms; 
  tag?: string | null; 
  uninstall?: boolean; 
  version?: bigint | string | null; 
};
