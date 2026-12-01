/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import type { DatasetConnector } from './DatasetConnector';
import type { DatasetCsvOptions } from './DatasetCsvOptions';
import type { DatasetFilesView } from './DatasetFilesView';
import type { DatasetIdentity } from './DatasetIdentity';
import type { DatasetKit } from './DatasetKit';
import type { DatasetSchema } from './DatasetSchema';
import type { DatasetFormat } from './enums/DatasetFormat';
import type { DatasetState } from './enums/DatasetState';

export type DatasetView = { 
  files: DatasetFilesView; 
  format: DatasetFormat; 
  id: string; 
  name: string; 
  connector?: DatasetConnector; 
  createdAt?: Date; 
  createdBy?: string | null; 
  csvOptions?: DatasetCsvOptions; 
  description?: string | null; 
  identity?: DatasetIdentity; 
  kit?: DatasetKit; 
  schema?: DatasetSchema; 
  schemaVersion?: number; 
  state?: DatasetState; 
  updatedAt?: Date; 
};
