/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { DELETE } from '@/constants';
import { GET } from '@/constants';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { POST } from '@/constants';
import type { AcquireBundleRequest } from '@/__generated__/schemas/AcquireBundleRequest';
import type { AcquisitionPlanResponse } from '@/__generated__/schemas/AcquisitionPlanResponse';
import type { AcquisitionView } from '@/__generated__/schemas/AcquisitionView';
import type { ApiBeamoAcquisitionsDeleteBeamoInstallationResponse } from '@/__generated__/schemas/ApiBeamoAcquisitionsDeleteBeamoInstallationResponse';
import type { ApplyInstallationRequest } from '@/__generated__/schemas/ApplyInstallationRequest';
import type { ApplyInstallationResponse } from '@/__generated__/schemas/ApplyInstallationResponse';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';
import type { InstallationDependenciesResponse } from '@/__generated__/schemas/InstallationDependenciesResponse';
import type { InstallationHistoryResponse } from '@/__generated__/schemas/InstallationHistoryResponse';
import type { InstallationPlan } from '@/__generated__/schemas/InstallationPlan';
import type { InstallationRequest } from '@/__generated__/schemas/InstallationRequest';
import type { InstallationViewCursorPagedResult } from '@/__generated__/schemas/InstallationViewCursorPagedResult';
import type { LibraryEntryCursorPagedResult } from '@/__generated__/schemas/LibraryEntryCursorPagedResult';
import type { ManifestChecksum } from '@/__generated__/schemas/ManifestChecksum';
import type { SourceDeliveryRequest } from '@/__generated__/schemas/SourceDeliveryRequest';
import type { SourceDeliveryView } from '@/__generated__/schemas/SourceDeliveryView';
import type { SourceDeliveryViewCursorPagedResult } from '@/__generated__/schemas/SourceDeliveryViewCursorPagedResult';
import type { ZoneNoticesCursorPagedResult } from '@/__generated__/schemas/ZoneNoticesCursorPagedResult';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `AcquireBundleRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostAcquisitionsPlan(requester: HttpRequester, payload: AcquireBundleRequest, gamertag?: string): Promise<HttpResponse<AcquisitionPlanResponse>> {
  let endpoint = "/api/beamo/acquisitions/plan";
  
  // Make the API request
  return makeApiRequest<AcquisitionPlanResponse, AcquireBundleRequest>({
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
 * @param payload - The `AcquireBundleRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostAcquisitions(requester: HttpRequester, payload: AcquireBundleRequest, gamertag?: string): Promise<HttpResponse<AcquisitionView>> {
  let endpoint = "/api/beamo/acquisitions";
  
  // Make the API request
  return makeApiRequest<AcquisitionView, AcquireBundleRequest>({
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
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetAcquisitions(requester: HttpRequester, cursor?: string, limit?: number, gamertag?: string): Promise<HttpResponse<LibraryEntryCursorPagedResult>> {
  let endpoint = "/api/beamo/acquisitions";
  
  // Make the API request
  return makeApiRequest<LibraryEntryCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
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
 * @param name - The `name` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoDeleteAcquisitions(requester: HttpRequester, name?: string, gamertag?: string): Promise<HttpResponse<ApiBeamoAcquisitionsDeleteBeamoInstallationResponse>> {
  let endpoint = "/api/beamo/acquisitions";
  
  // Make the API request
  return makeApiRequest<ApiBeamoAcquisitionsDeleteBeamoInstallationResponse>({
    r: requester,
    e: endpoint,
    m: DELETE,
    q: {
      name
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
 * @param payload - The `InstallationRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostInstallationsPlan(requester: HttpRequester, payload: InstallationRequest, gamertag?: string): Promise<HttpResponse<InstallationPlan>> {
  let endpoint = "/api/beamo/installations/plan";
  
  // Make the API request
  return makeApiRequest<InstallationPlan, InstallationRequest>({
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
 * @param payload - The `ApplyInstallationRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostInstallationsApply(requester: HttpRequester, payload: ApplyInstallationRequest, gamertag?: string): Promise<HttpResponse<ApplyInstallationResponse>> {
  let endpoint = "/api/beamo/installations/apply";
  
  // Make the API request
  return makeApiRequest<ApplyInstallationResponse, ApplyInstallationRequest>({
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
 * @param component - The `component` parameter to include in the API request.
 * @param name - The `name` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoDeleteInstallationsOverrides(requester: HttpRequester, component?: string, name?: string, gamertag?: string): Promise<HttpResponse<ManifestChecksum>> {
  let endpoint = "/api/beamo/installations/overrides";
  
  // Make the API request
  return makeApiRequest<ManifestChecksum>({
    r: requester,
    e: endpoint,
    m: DELETE,
    q: {
      component,
      name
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
 * @param payload - The `SourceDeliveryRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostSourceDeliveries(requester: HttpRequester, payload: SourceDeliveryRequest, gamertag?: string): Promise<HttpResponse<SourceDeliveryView>> {
  let endpoint = "/api/beamo/source-deliveries";
  
  // Make the API request
  return makeApiRequest<SourceDeliveryView, SourceDeliveryRequest>({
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
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetSourceDeliveries(requester: HttpRequester, cursor?: string, limit?: number, gamertag?: string): Promise<HttpResponse<SourceDeliveryViewCursorPagedResult>> {
  let endpoint = "/api/beamo/source-deliveries";
  
  // Make the API request
  return makeApiRequest<SourceDeliveryViewCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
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
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetInstallations(requester: HttpRequester, cursor?: string, limit?: number, gamertag?: string): Promise<HttpResponse<InstallationViewCursorPagedResult>> {
  let endpoint = "/api/beamo/installations";
  
  // Make the API request
  return makeApiRequest<InstallationViewCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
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
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetInstallationsNotices(requester: HttpRequester, cursor?: string, limit?: number, gamertag?: string): Promise<HttpResponse<ZoneNoticesCursorPagedResult>> {
  let endpoint = "/api/beamo/installations/notices";
  
  // Make the API request
  return makeApiRequest<ZoneNoticesCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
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
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param name - The `name` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetInstallationsHistory(requester: HttpRequester, cursor?: string, limit?: number, name?: string, gamertag?: string): Promise<HttpResponse<InstallationHistoryResponse>> {
  let endpoint = "/api/beamo/installations/history";
  
  // Make the API request
  return makeApiRequest<InstallationHistoryResponse>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
      limit,
      name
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
 * @param name - The `name` parameter to include in the API request.
 * @param version - The `version` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetInstallationsDependencies(requester: HttpRequester, name?: string, version?: bigint | string, gamertag?: string): Promise<HttpResponse<InstallationDependenciesResponse>> {
  let endpoint = "/api/beamo/installations/dependencies";
  
  // Make the API request
  return makeApiRequest<InstallationDependenciesResponse>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      name,
      version
    },
    g: gamertag,
    w: true
  });
}
