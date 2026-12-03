/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { datasetIdPlaceholder } from '@/__generated__/apis/constants';
import { endpointEncoder } from '@/utils/endpointEncoder';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { POST } from '@/constants';
import { PUT } from '@/constants';
import type { AnalyticsEventsImportSpec } from '@/__generated__/schemas/AnalyticsEventsImportSpec';
import type { CreateConnectorRequest } from '@/__generated__/schemas/CreateConnectorRequest';
import type { DatasetKeyView } from '@/__generated__/schemas/DatasetKeyView';
import type { DatasetView } from '@/__generated__/schemas/DatasetView';
import type { FirehoseRequest } from '@/__generated__/schemas/FirehoseRequest';
import type { FirehoseResponse } from '@/__generated__/schemas/FirehoseResponse';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `CreateConnectorRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostConnectors(requester: HttpRequester, payload: CreateConnectorRequest, gamertag?: string): Promise<HttpResponse<DatasetKeyView>> {
  let endpoint = "/api/datasets/connectors";
  
  // Make the API request
  return makeApiRequest<DatasetKeyView, CreateConnectorRequest>({
    r: requester,
    e: endpoint,
    m: POST,
    p: payload,
    g: gamertag,
    w: true
  });
}

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `AnalyticsEventsImportSpec` instance to use for the API request
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPutConnectorMappingByDatasetId(requester: HttpRequester, datasetId: string, payload: AnalyticsEventsImportSpec, gamertag?: string): Promise<HttpResponse<DatasetView>> {
  let endpoint = "/api/datasets/{datasetId}/connector/mapping".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<DatasetView, AnalyticsEventsImportSpec>({
    r: requester,
    e: endpoint,
    m: PUT,
    p: payload,
    g: gamertag,
    w: true
  });
}

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `FirehoseRequest` instance to use for the API request
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param root - The `root` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostConnectorFirehoseByDatasetId(requester: HttpRequester, datasetId: string, payload: FirehoseRequest, root?: string, gamertag?: string): Promise<HttpResponse<FirehoseResponse>> {
  let endpoint = "/api/datasets/{datasetId}/connector/firehose".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<FirehoseResponse, FirehoseRequest>({
    r: requester,
    e: endpoint,
    m: POST,
    q: {
      root
    },
    p: payload,
    g: gamertag,
    w: true
  });
}
