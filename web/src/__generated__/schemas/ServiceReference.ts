/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { ComponentOrigin } from './ComponentOrigin';
import type { ServiceComponent } from './ServiceComponent';
import type { ServiceDependencyReference } from './ServiceDependencyReference';
import type { LogProvider } from './enums/LogProvider';

export type ServiceReference = { 
  archived?: boolean; 
  checksum?: string; 
  comments?: string | null; 
  components?: ServiceComponent[] | null; 
  containerHealthCheckPort?: number | null; 
  dependencies?: ServiceDependencyReference[] | null; 
  enabled?: boolean; 
  imageCpuArch?: string | null; 
  imageDigest?: string | null; 
  imageId?: string; 
  imageRepository?: string | null; 
  logProvider?: LogProvider; 
  origin?: ComponentOrigin; 
  serviceName?: string; 
  templateId?: string; 
};
