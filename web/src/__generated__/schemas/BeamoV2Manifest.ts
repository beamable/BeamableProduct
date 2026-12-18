/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BeamoV2InstalledBundle } from './BeamoV2InstalledBundle';
import type { BeamoV2PortalExtensionReference } from './BeamoV2PortalExtensionReference';
import type { BeamoV2SchemaReference } from './BeamoV2SchemaReference';
import type { BeamoV2ServiceReference } from './BeamoV2ServiceReference';
import type { BeamoV2ServiceStorageReference } from './BeamoV2ServiceStorageReference';

export type BeamoV2Manifest = { 
  baseManifestId?: string | null; 
  checksum?: string; 
  comments?: string | null; 
  created?: bigint | string; 
  createdByAccountId?: bigint | string | null; 
  id?: string; 
  installedBundles?: BeamoV2InstalledBundle[] | null; 
  portalExtensionReferences?: BeamoV2PortalExtensionReference[]; 
  schemaReferences?: BeamoV2SchemaReference[]; 
  schemaVersion?: number | null; 
  serviceReferences?: BeamoV2ServiceReference[]; 
  storageGroupId?: string | null; 
  storageReferences?: BeamoV2ServiceStorageReference[]; 
};
