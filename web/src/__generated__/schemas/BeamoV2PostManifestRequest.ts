/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BeamoV2OverrideDeclaration } from './BeamoV2OverrideDeclaration';
import type { BeamoV2PortalExtensionReference } from './BeamoV2PortalExtensionReference';
import type { BeamoV2SchemaReference } from './BeamoV2SchemaReference';
import type { BeamoV2ServiceReference } from './BeamoV2ServiceReference';
import type { BeamoV2ServiceStorageReference } from './BeamoV2ServiceStorageReference';

export type BeamoV2PostManifestRequest = { 
  autoDeploy?: boolean; 
  baseManifestId?: string | null; 
  comments?: string | null; 
  endOverrides?: string[] | null; 
  manifest?: BeamoV2ServiceReference[]; 
  overrides?: BeamoV2OverrideDeclaration[] | null; 
  portalExtensionReferences?: BeamoV2PortalExtensionReference[] | null; 
  schemaReferences?: BeamoV2SchemaReference[] | null; 
  schemaVersion?: number | null; 
  storageReferences?: BeamoV2ServiceStorageReference[]; 
};
