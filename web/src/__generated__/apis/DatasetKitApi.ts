/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { datasetIdPlaceholder } from '@/__generated__/apis/constants';
import { DELETE } from '@/constants';
import { endpointEncoder } from '@/utils/endpointEncoder';
import { GET } from '@/constants';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { namePlaceholder } from '@/__generated__/apis/constants';
import { POST } from '@/constants';
import { PUT } from '@/constants';
import type { DatasetKeyView } from '@/__generated__/schemas/DatasetKeyView';
import type { DatasetView } from '@/__generated__/schemas/DatasetView';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';
import type { RotateKeyRequest } from '@/__generated__/schemas/RotateKeyRequest';
import type { SourceKit } from '@/__generated__/schemas/SourceKit';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsGetKitByDatasetId(requester: HttpRequester, datasetId: string, gamertag?: string): Promise<HttpResponse<SourceKit>> {
  let endpoint = "/api/datasets/{datasetId}/kit".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<SourceKit>({
    r: requester,
    e: endpoint,
    m: GET,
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
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsGetKitKeyByDatasetId(requester: HttpRequester, datasetId: string, gamertag?: string): Promise<HttpResponse<DatasetKeyView>> {
  let endpoint = "/api/datasets/{datasetId}/kit/key".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<DatasetKeyView>({
    r: requester,
    e: endpoint,
    m: GET,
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
 * @param payload - The `RotateKeyRequest` instance to use for the API request
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostKitKeyRotateByDatasetId(requester: HttpRequester, datasetId: string, payload: RotateKeyRequest, gamertag?: string): Promise<HttpResponse<DatasetKeyView>> {
  let endpoint = "/api/datasets/{datasetId}/kit/key/rotate".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<DatasetKeyView, RotateKeyRequest>({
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
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsDeleteKitKeyPreviousByDatasetId(requester: HttpRequester, datasetId: string, gamertag?: string): Promise<HttpResponse<DatasetView>> {
  let endpoint = "/api/datasets/{datasetId}/kit/key/previous".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<DatasetView>({
    r: requester,
    e: endpoint,
    m: DELETE,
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
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param name - The `name` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPutKitFiles(requester: HttpRequester, datasetId: string, name: string, gamertag?: string): Promise<HttpResponse<DatasetView>> {
  let endpoint = "/api/datasets/{datasetId}/kit/files/{name}".replace(datasetIdPlaceholder, endpointEncoder(datasetId)).replace(namePlaceholder, endpointEncoder(name));
  
  // Make the API request
  return makeApiRequest<DatasetView>({
    r: requester,
    e: endpoint,
    m: PUT,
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
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostKitRevokeByDatasetId(requester: HttpRequester, datasetId: string, gamertag?: string): Promise<HttpResponse<DatasetView>> {
  let endpoint = "/api/datasets/{datasetId}/kit/revoke".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<DatasetView>({
    r: requester,
    e: endpoint,
    m: POST,
    g: gamertag,
    w: true
  });
}
