/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BeamoV2ComponentOrigin } from './BeamoV2ComponentOrigin';
import type { BeamoV2ExtensionContentReference } from './BeamoV2ExtensionContentReference';

export type BeamoV2PortalExtensionReference = { 
  archived?: boolean; 
  attributes?: Record<string, string>; 
  checksum?: string; 
  dependencies?: string[] | null; 
  enabled?: boolean; 
  files?: BeamoV2ExtensionContentReference[]; 
  name?: string; 
  origin?: BeamoV2ComponentOrigin; 
};
