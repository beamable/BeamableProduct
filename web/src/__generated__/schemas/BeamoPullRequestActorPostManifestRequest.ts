/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { OverrideDeclaration } from './OverrideDeclaration';
import type { PortalExtensionReference } from './PortalExtensionReference';
import type { SchemaReference } from './SchemaReference';
import type { ServiceReference } from './ServiceReference';
import type { ServiceStorageReference } from './ServiceStorageReference';

export type BeamoPullRequestActorPostManifestRequest = { 
  autoDeploy?: boolean; 
  baseManifestId?: string | null; 
  comments?: string | null; 
  endOverrides?: string[] | null; 
  manifest?: ServiceReference[]; 
  overrides?: OverrideDeclaration[] | null; 
  portalExtensionReferences?: PortalExtensionReference[] | null; 
  schemaReferences?: SchemaReference[] | null; 
  schemaVersion?: number | null; 
  storageReferences?: ServiceStorageReference[]; 
};
