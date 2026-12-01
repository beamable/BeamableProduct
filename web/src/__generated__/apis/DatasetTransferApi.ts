/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { datasetIdPlaceholder } from '@/__generated__/apis/constants';
import { endpointEncoder } from '@/utils/endpointEncoder';
import { fileIdPlaceholder } from '@/__generated__/apis/constants';
import { GET } from '@/constants';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { partNumberPlaceholder } from '@/__generated__/apis/constants';
import { POST } from '@/constants';
import type { ApiDatasetsTransferReportPostDatasetTransferResponse } from '@/__generated__/schemas/ApiDatasetsTransferReportPostDatasetTransferResponse';
import type { CompleteDatasetFileUploadRequest } from '@/__generated__/schemas/CompleteDatasetFileUploadRequest';
import type { DatasetFile } from '@/__generated__/schemas/DatasetFile';
import type { DatasetFilePartUploadUrlResponse } from '@/__generated__/schemas/DatasetFilePartUploadUrlResponse';
import type { DatasetFileUploadResponse } from '@/__generated__/schemas/DatasetFileUploadResponse';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';
import type { ListTransfersResponse } from '@/__generated__/schemas/ListTransfersResponse';
import type { RegisterDatasetFileRequest } from '@/__generated__/schemas/RegisterDatasetFileRequest';
import type { TransferReportRequest } from '@/__generated__/schemas/TransferReportRequest';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param after - The `after` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsGetTransferByDatasetId(requester: HttpRequester, datasetId: string, after?: string, limit?: number, gamertag?: string): Promise<HttpResponse<ListTransfersResponse>> {
  let endpoint = "/api/datasets/{datasetId}/transfer".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<ListTransfersResponse>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      after,
      limit
    },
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
 * @param payload - The `RegisterDatasetFileRequest` instance to use for the API request
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostTransferFilesByDatasetId(requester: HttpRequester, datasetId: string, payload: RegisterDatasetFileRequest, gamertag?: string): Promise<HttpResponse<DatasetFileUploadResponse>> {
  let endpoint = "/api/datasets/{datasetId}/transfer/files".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<DatasetFileUploadResponse, RegisterDatasetFileRequest>({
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
 * @param fileId - The `fileId` parameter to include in the API request.
 * @param partNumber - The `partNumber` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostTransferFilesPartsUploadUrl(requester: HttpRequester, datasetId: string, fileId: string, partNumber: number, gamertag?: string): Promise<HttpResponse<DatasetFilePartUploadUrlResponse>> {
  let endpoint = "/api/datasets/{datasetId}/transfer/files/{fileId}/parts/{partNumber}/upload-url".replace(datasetIdPlaceholder, endpointEncoder(datasetId)).replace(fileIdPlaceholder, endpointEncoder(fileId)).replace(partNumberPlaceholder, endpointEncoder(partNumber));
  
  // Make the API request
  return makeApiRequest<DatasetFilePartUploadUrlResponse>({
    r: requester,
    e: endpoint,
    m: POST,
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
 * @param payload - The `CompleteDatasetFileUploadRequest` instance to use for the API request
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param fileId - The `fileId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostTransferFilesComplete(requester: HttpRequester, datasetId: string, fileId: string, payload: CompleteDatasetFileUploadRequest, gamertag?: string): Promise<HttpResponse<DatasetFile>> {
  let endpoint = "/api/datasets/{datasetId}/transfer/files/{fileId}/complete".replace(datasetIdPlaceholder, endpointEncoder(datasetId)).replace(fileIdPlaceholder, endpointEncoder(fileId));
  
  // Make the API request
  return makeApiRequest<DatasetFile, CompleteDatasetFileUploadRequest>({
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
 * @param payload - The `TransferReportRequest` instance to use for the API request
 * @param datasetId - The `datasetId` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function datasetsPostTransferReportByDatasetId(requester: HttpRequester, datasetId: string, payload: TransferReportRequest, gamertag?: string): Promise<HttpResponse<ApiDatasetsTransferReportPostDatasetTransferResponse>> {
  let endpoint = "/api/datasets/{datasetId}/transfer/report".replace(datasetIdPlaceholder, endpointEncoder(datasetId));
  
  // Make the API request
  return makeApiRequest<ApiDatasetsTransferReportPostDatasetTransferResponse, TransferReportRequest>({
    r: requester,
    e: endpoint,
    m: POST,
    p: payload,
    g: gamertag,
    w: true
  });
}
