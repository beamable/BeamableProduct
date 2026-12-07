/**
 * Pure, app-agnostic parsers for notification payloads. No native imports and no
 * app-specific linking — safe to call on any platform. Exposed on the
 * `BeamNotifications` façade and as flat named exports. Params are plain structural
 * shapes (not `Pick<NotificationData>`) so a full `NotificationData` — which carries an
 * index signature — assigns cleanly.
 */

/**
 * Pull a routable deep-link URL out of a notification payload. Returns the raw value
 * as-is (a full `<scheme>://…` URL): the native SDK already completes schemeless
 * remote deep links, and local notifications should carry a full URL. Reads the
 * canonical `deeplink`, tolerating `deepLink` and a `userInfo` fallback. Returns null
 * when no deep link is present.
 */
export function deepLinkFromNotification(n: {
  deeplink?: string;
  deepLink?: string;
  userInfo?: Record<string, unknown>;
}): string | null {
  const primary = n.deeplink ?? n.deepLink;
  if (typeof primary === 'string' && primary.length > 0) return primary;
  const info = n.userInfo ?? {};
  for (const key of ['deeplink', 'deepLink', 'deep_link']) {
    const value = info[key];
    if (typeof value === 'string' && value.length > 0) return value;
  }
  return null;
}

/**
 * Pull journey coordinates out of a notification payload: the human-facing journeyId / nodeId
 * plus the attribution stamp (`outreachId` / `trackId`) the message rail wrote onto the push. The
 * native SDK lifts these onto top-level fields for tracked journey pushes; falls back to
 * `userInfo` (where outreachId is still spelled `beam_outreach`, its wire key). Returns only the
 * keys actually present.
 *
 * Pass the whole result back into `trackOfferClicked` — without `outreachId` the funnel event
 * cannot be matched to a send, so the portal's journey funnel will not count it.
 */
export function journeyCoordsFromNotification(n: {
  journeyId?: string;
  nodeId?: string;
  outreachId?: string;
  trackId?: string;
  userInfo?: Record<string, unknown>;
}): { journeyId?: string; nodeId?: string; outreachId?: string; trackId?: string } {
  const out: { journeyId?: string; nodeId?: string; outreachId?: string; trackId?: string } = {};
  const info = n.userInfo ?? {};
  const journeyId = n.journeyId ?? (info.journeyId as string | undefined);
  const nodeId = n.nodeId ?? (info.nodeId as string | undefined);
  const outreachId =
    n.outreachId ?? ((info.outreachId ?? info.beam_outreach) as string | undefined);
  const trackId = n.trackId ?? (info.trackId as string | undefined);
  if (typeof journeyId === 'string' && journeyId.length > 0) out.journeyId = journeyId;
  if (typeof nodeId === 'string' && nodeId.length > 0) out.nodeId = nodeId;
  if (typeof outreachId === 'string' && outreachId.length > 0) out.outreachId = outreachId;
  if (typeof trackId === 'string' && trackId.length > 0) out.trackId = trackId;
  return out;
}
