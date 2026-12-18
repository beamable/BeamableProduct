/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { BundleMount } from './BundleMount';
import type { PortalExtensionReference } from './PortalExtensionReference';
import type { SchemaReference } from './SchemaReference';
import type { ServiceReference } from './ServiceReference';
import type { ServiceStorageReference } from './ServiceStorageReference';
import type { BundleComponentKind } from './enums/BundleComponentKind';
import type { BundleSite } from './enums/BundleSite';

export type BundleComponent = { 
  extension?: PortalExtensionReference; 
  imageRepository?: string | null; 
  kind?: BundleComponentKind; 
  mounts?: BundleMount[]; 
  name?: string; 
  schema?: SchemaReference; 
  service?: ServiceReference; 
  site?: BundleSite; 
  sourceArchive?: string | null; 
  sourceAvailable?: boolean; 
  storage?: ServiceStorageReference; 
};
