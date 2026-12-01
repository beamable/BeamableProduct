/**
 * ⚠️ THIS FILE IS AUTO-GENERATED. DO NOT EDIT MANUALLY.
 * All manual edits will be lost when this file is regenerated.
 */

import { DELETE } from '@/constants';
import { GET } from '@/constants';
import { makeApiRequest } from '@/utils/makeApiRequest';
import { POST } from '@/constants';
import { PUT } from '@/constants';
import type { ApiBeamoBundlesNoticesDeleteBeamoBundleResponse } from '@/__generated__/schemas/ApiBeamoBundlesNoticesDeleteBeamoBundleResponse';
import type { BundleNoticeResponse } from '@/__generated__/schemas/BundleNoticeResponse';
import type { BundleSummaryView } from '@/__generated__/schemas/BundleSummaryView';
import type { BundleSummaryViewCursorPagedResult } from '@/__generated__/schemas/BundleSummaryViewCursorPagedResult';
import type { CreateBundleNoticeRequest } from '@/__generated__/schemas/CreateBundleNoticeRequest';
import type { CreateBundleRequest } from '@/__generated__/schemas/CreateBundleRequest';
import type { HttpRequester } from '@/network/http/types/HttpRequester';
import type { HttpResponse } from '@/network/http/types/HttpResponse';
import type { ListReleasesResponse } from '@/__generated__/schemas/ListReleasesResponse';
import type { MarketplaceBundleResponse } from '@/__generated__/schemas/MarketplaceBundleResponse';
import type { PlacementBundlesCursorPagedResult } from '@/__generated__/schemas/PlacementBundlesCursorPagedResult';
import type { PublishReleaseRequest } from '@/__generated__/schemas/PublishReleaseRequest';
import type { PublishReleaseResponse } from '@/__generated__/schemas/PublishReleaseResponse';
import type { ReleaseContentResponse } from '@/__generated__/schemas/ReleaseContentResponse';
import type { ReleaseUploadTargetsRequest } from '@/__generated__/schemas/ReleaseUploadTargetsRequest';
import type { ReleaseUploadTargetsResponse } from '@/__generated__/schemas/ReleaseUploadTargetsResponse';
import type { SetBundleTagRequest } from '@/__generated__/schemas/SetBundleTagRequest';
import type { UpdateBundleNoticeRequest } from '@/__generated__/schemas/UpdateBundleNoticeRequest';
import type { UpdateBundleRequest } from '@/__generated__/schemas/UpdateBundleRequest';
import type { YankReleaseRequest } from '@/__generated__/schemas/YankReleaseRequest';
import type { YankReleaseResponse } from '@/__generated__/schemas/YankReleaseResponse';

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `CreateBundleRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostBundles(requester: HttpRequester, payload: CreateBundleRequest, gamertag?: string): Promise<HttpResponse<BundleSummaryView>> {
  let endpoint = "/api/beamo/bundles";
  
  // Make the API request
  return makeApiRequest<BundleSummaryView, CreateBundleRequest>({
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
 * @param payload - The `UpdateBundleRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPutBundles(requester: HttpRequester, payload: UpdateBundleRequest, gamertag?: string): Promise<HttpResponse<BundleSummaryView>> {
  let endpoint = "/api/beamo/bundles";
  
  // Make the API request
  return makeApiRequest<BundleSummaryView, UpdateBundleRequest>({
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
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetBundles(requester: HttpRequester, cursor?: string, limit?: number, gamertag?: string): Promise<HttpResponse<BundleSummaryViewCursorPagedResult>> {
  let endpoint = "/api/beamo/bundles";
  
  // Make the API request
  return makeApiRequest<BundleSummaryViewCursorPagedResult>({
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
 * @param payload - The `SetBundleTagRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPutBundlesTags(requester: HttpRequester, payload: SetBundleTagRequest, gamertag?: string): Promise<HttpResponse<BundleSummaryView>> {
  let endpoint = "/api/beamo/bundles/tags";
  
  // Make the API request
  return makeApiRequest<BundleSummaryView, SetBundleTagRequest>({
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
 * @param payload - The `CreateBundleNoticeRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostBundlesNotices(requester: HttpRequester, payload: CreateBundleNoticeRequest, gamertag?: string): Promise<HttpResponse<BundleNoticeResponse>> {
  let endpoint = "/api/beamo/bundles/notices";
  
  // Make the API request
  return makeApiRequest<BundleNoticeResponse, CreateBundleNoticeRequest>({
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
 * @param payload - The `UpdateBundleNoticeRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPutBundlesNotices(requester: HttpRequester, payload: UpdateBundleNoticeRequest, gamertag?: string): Promise<HttpResponse<BundleNoticeResponse>> {
  let endpoint = "/api/beamo/bundles/notices";
  
  // Make the API request
  return makeApiRequest<BundleNoticeResponse, UpdateBundleNoticeRequest>({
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
 * @param id - The `id` parameter to include in the API request.
 * @param name - The `name` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoDeleteBundlesNotices(requester: HttpRequester, id?: string, name?: string, gamertag?: string): Promise<HttpResponse<ApiBeamoBundlesNoticesDeleteBeamoBundleResponse>> {
  let endpoint = "/api/beamo/bundles/notices";
  
  // Make the API request
  return makeApiRequest<ApiBeamoBundlesNoticesDeleteBeamoBundleResponse>({
    r: requester,
    e: endpoint,
    m: DELETE,
    q: {
      id,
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
 * @param payload - The `ReleaseUploadTargetsRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostReleasesUploadTargets(requester: HttpRequester, payload: ReleaseUploadTargetsRequest, gamertag?: string): Promise<HttpResponse<ReleaseUploadTargetsResponse>> {
  let endpoint = "/api/beamo/releases/upload-targets";
  
  // Make the API request
  return makeApiRequest<ReleaseUploadTargetsResponse, ReleaseUploadTargetsRequest>({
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
 * @param payload - The `PublishReleaseRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostReleases(requester: HttpRequester, payload: PublishReleaseRequest, gamertag?: string): Promise<HttpResponse<PublishReleaseResponse>> {
  let endpoint = "/api/beamo/releases";
  
  // Make the API request
  return makeApiRequest<PublishReleaseResponse, PublishReleaseRequest>({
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
 * @param fromVersion - The `fromVersion` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param name - The `name` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetReleases(requester: HttpRequester, cursor?: string, fromVersion?: bigint | string, limit?: number, name?: string, gamertag?: string): Promise<HttpResponse<ListReleasesResponse>> {
  let endpoint = "/api/beamo/releases";
  
  // Make the API request
  return makeApiRequest<ListReleasesResponse>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
      fromVersion,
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
export async function beamoGetReleasesContent(requester: HttpRequester, name?: string, version?: bigint | string, gamertag?: string): Promise<HttpResponse<ReleaseContentResponse>> {
  let endpoint = "/api/beamo/releases/content";
  
  // Make the API request
  return makeApiRequest<ReleaseContentResponse>({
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

/**
 * @remarks
 * **Authentication:**
 * This method requires a valid bearer token in the `Authorization` header.
 * 
 * @param requester - The `HttpRequester` type to use for the API request.
 * @param payload - The `YankReleaseRequest` instance to use for the API request
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoPostReleasesYank(requester: HttpRequester, payload: YankReleaseRequest, gamertag?: string): Promise<HttpResponse<YankReleaseResponse>> {
  let endpoint = "/api/beamo/releases/yank";
  
  // Make the API request
  return makeApiRequest<YankReleaseResponse, YankReleaseRequest>({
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
 * @param category - The `category` parameter to include in the API request.
 * @param cursor - The `cursor` parameter to include in the API request.
 * @param limit - The `limit` parameter to include in the API request.
 * @param q - The `q` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetMarketplace(requester: HttpRequester, category?: string, cursor?: string, limit?: number, q?: string, gamertag?: string): Promise<HttpResponse<BundleSummaryViewCursorPagedResult>> {
  let endpoint = "/api/beamo/marketplace";
  
  // Make the API request
  return makeApiRequest<BundleSummaryViewCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      category,
      cursor,
      limit,
      q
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
 * @param page - The `page` parameter to include in the API request.
 * @param site - The `site` parameter to include in the API request.
 * @param gamertag - Override the playerId of the requester. This is only necessary when not using a JWT bearer token.
 * 
 */
export async function beamoGetMarketplacePlacements(requester: HttpRequester, cursor?: string, limit?: number, page?: string[], site?: string[], gamertag?: string): Promise<HttpResponse<PlacementBundlesCursorPagedResult>> {
  let endpoint = "/api/beamo/marketplace/placements";
  
  // Make the API request
  return makeApiRequest<PlacementBundlesCursorPagedResult>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      cursor,
      limit,
      page,
      site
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
export async function beamoGetMarketplaceBundle(requester: HttpRequester, name?: string, gamertag?: string): Promise<HttpResponse<MarketplaceBundleResponse>> {
  let endpoint = "/api/beamo/marketplace/bundle";
  
  // Make the API request
  return makeApiRequest<MarketplaceBundleResponse>({
    r: requester,
    e: endpoint,
    m: GET,
    q: {
      name
    },
    g: gamertag,
    w: true
  });
}
