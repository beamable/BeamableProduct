using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;
using Beamable.Serialization;
using Beamable.Api.Analytics;
using Beamable.Common.Dependencies;

namespace Beamable.Notifications
{
    /// <summary>
    /// Unity entry point for Beamable notifications. One cross-platform API: on iOS it drives the
    /// BeamableNotifications Swift SDK (C ABI <c>bmn_*</c>); on Android it drives the Kotlin
    /// <c>com.beamable.push</c> library through the <c>UnityNotifications</c> facade. Both share the
    /// same DTOs (see Payloads.cs) and raise the same events on the Unity main thread.
    ///
    /// Call <see cref="Initialize"/> once at startup, subscribe to the events you care about, then
    /// drive the API. Methods/features with no Android equivalent are best-effort / no-op there.
    /// </summary>
    public static class BeamableNotifications
    {
        // Events (feature 3)
        public static event Action<PermissionResult> OnPermissionResult;
        public static event Action<string> OnTokenReceived;
        public static event Action<string> OnTokenError;
        public static event Action<NotificationData> OnNotificationPresented;
        public static event Action<NotificationData> OnNotificationReceived;
        public static event Action<NotificationData> OnNotificationTapped;
        public static event Action<List<NotificationData>> OnPendingNotifications;
        public static event Action<List<DeliveryReceipt>> OnDeliveryReceipts;

        private static bool _initialized;

        /// <summary>
        /// When true (the default), <see cref="Initialize"/> auto-wires the closed-app journey funnel
        /// auth to the default <see cref="BeamContext"/>: the player's token is pushed to the native
        /// layer on context-ready / login / token-refresh and cleared on logout, so game code never has
        /// to call <see cref="ConfigureAuthFromContext()"/> itself. Set to <c>false</c> before calling
        /// <see cref="Initialize"/> for local-notifications-only games that don't use Beamable auth (or
        /// that want to drive auth manually / from a non-default context).
        /// </summary>
        public static bool AutoConfigureAuth = true;

        private static bool _autoAuthWired;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            Dispatcher.Ensure();

#if UNITY_IOS && !UNITY_EDITOR
            // Register native callbacks. Delegate instances are held in static fields
            // (below) so the GC cannot collect them while native code holds pointers.
            Native.bmn_setOnPermissionResult(_permission);
            Native.bmn_setOnTokenReceived(_tokenReceived);
            Native.bmn_setOnTokenError(_tokenError);
            Native.bmn_setOnNotificationPresented(_presented);
            Native.bmn_setOnNotificationReceived(_received);
            Native.bmn_setOnNotificationTapped(_tapped);
            Native.bmn_setOnPendingNotifications(_pending);
            Native.bmn_setOnDeliveryReceipts(_receipts);

            Native.bmn_initialize();
#elif UNITY_ANDROID && !UNITY_EDITOR
            // Spawn the GameObject the native bridge targets via UnitySendMessage, then init.
            AndroidNotificationsRelay.Ensure();
            AndroidBackend.Initialize();
#endif

            if (AutoConfigureAuth) WireAutoAuth();
        }

        /// <summary>
        /// Best-effort one-time wiring of the funnel auth to the default <see cref="BeamContext"/>
        /// (see <see cref="AutoConfigureAuth"/>). Pushes the player's token on context-ready, login and
        /// reload (token-refresh), and clears it on logout. Wrapped in try/catch and never throws — a
        /// game without Beamable configured must still receive local notifications.
        /// </summary>
        private static void WireAutoAuth()
        {
            if (_autoAuthWired) return;
            _autoAuthWired = true;
            try
            {
                var ctx = BeamContext.Default;
                ctx.OnReady.Then(_ => ConfigureAuthFromContext());
                ctx.OnUserLoggedIn += _ => ConfigureAuthFromContext();
                ctx.OnReloadUser += () => ConfigureAuthFromContext();
                ctx.OnUserLoggingOut += _ => ClearAuth();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BeamableNotifications] Auto auth wiring skipped (Beamable context unavailable): " + e.Message);
            }
        }

        // MARK: API

        public static void RequestPermission(PermissionOptions options = null)
        {
            string json = JsonSerializable.ToJson(options ?? new PermissionOptions());
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_requestPermission(json);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("requestPermission", json);
#endif
        }

        public static void GetPermissionStatus()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_getPermissionStatus();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("getPermissionStatus");
#endif
        }

        public static void ScheduleLocal(LocalRequest request)
        {
            string json = JsonSerializable.ToJson(request);
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_scheduleLocal(json);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("scheduleLocal", json);
#endif
        }

        public static void CancelLocal(string id)
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_cancelLocal(id);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("cancelLocal", id);
#endif
        }

        public static void CancelAllLocal()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_cancelAllLocal();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("cancelAllLocal");
#endif
        }

        public static void GetPending()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_getPending();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("getPending");
#endif
        }

        public static void RegisterForRemote()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_registerForRemote();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("registerForRemote");
#endif
        }

        public static void UnregisterForRemote()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_unregisterForRemote();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("unregisterForRemote");
#endif
        }

        // MARK: Auth credentials (closed-app journey funnel)

        /// <summary>
        /// Push the player's auth credentials to the native layer so the native push/journey
        /// pipeline can attribute conversions while the app is closed/backgrounded. Field names are
        /// sent as the canonical camelCase contract both natives expect (<c>accessToken</c>,
        /// <c>refreshToken</c>, <c>accessTokenExpiresAt</c>, <c>cid</c>, <c>pid</c>, <c>host</c>).
        ///
        /// As of the auto-configure change, <see cref="Initialize"/> wires this up automatically from
        /// the default <see cref="BeamContext"/> (see <see cref="AutoConfigureAuth"/>), so most games
        /// never need to call it directly. Call this overload manually only to push credentials from a
        /// source other than the default context, or when <see cref="AutoConfigureAuth"/> is disabled.
        /// </summary>
        /// <param name="accessTokenExpiresAtMs">Absolute token expiry as epoch time in MILLISECONDS.</param>
        public static void ConfigureAuth(string accessToken, string refreshToken,
            long accessTokenExpiresAtMs, string cid, string pid, string host)
        {
            var creds = new AuthCredentials
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                AccessTokenExpiresAt = accessTokenExpiresAtMs,
                Cid = cid,
                Pid = pid,
                Host = host,
            };
            string json = JsonSerializable.ToJson(creds);
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_configureAuth(json);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("configureAuth", json);
#endif
        }

        /// <summary>
        /// Convenience that pulls the current player's token from <see cref="BeamContext.Default"/>
        /// and forwards it to <see cref="ConfigureAuth(string,string,long,string,string,string)"/>,
        /// resolving the Beamable API host automatically from <see cref="BeamableEnvironment.ApiUrl"/>.
        ///
        /// This is wired automatically on <see cref="Initialize"/> (context-ready / login / refresh;
        /// see <see cref="AutoConfigureAuth"/>), so games typically don't call it. Call it manually
        /// only as an override or when auto-configuration is disabled. No-op if no token exists yet.
        /// </summary>
        public static void ConfigureAuthFromContext() =>
            ConfigureAuthFromContext(BeamableEnvironment.ApiUrl);

        /// <summary>
        /// Convenience that pulls the current player's token from <see cref="BeamContext.Default"/>
        /// and forwards it to <see cref="ConfigureAuth(string,string,long,string,string,string)"/>.
        /// <paramref name="host"/> is the Beamable API host (from the game's environment config), not
        /// part of the access token. No-op if no token exists. Prefer the parameterless
        /// <see cref="ConfigureAuthFromContext()"/> overload, which resolves the host automatically and
        /// is what <see cref="Initialize"/> wires up by default (see <see cref="AutoConfigureAuth"/>).
        /// </summary>
        public static void ConfigureAuthFromContext(string host)
        {
            var token = BeamContext.Default?.AccessToken;
            if (token == null || string.IsNullOrEmpty(token.Token))
            {
                Debug.LogWarning("[BeamableNotifications] ConfigureAuthFromContext: no access token on the default context.");
                return;
            }
            long expiresAtMs = (long)(token.ExpiresAt.ToUniversalTime() - DateTime.UnixEpoch).TotalMilliseconds;
            ConfigureAuth(token.Token, token.RefreshToken, expiresAtMs, token.Cid, token.Pid, host);
        }

        /// <summary>
        /// Clear any auth credentials previously pushed via <see cref="ConfigureAuth"/>. Call on logout.
        /// </summary>
        public static void ClearAuth()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_clearAuth();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("clearAuth");
#endif
        }

        public static void GetDeliveryReceipts()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_getDeliveryReceipts();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("getDeliveryReceipts");
#endif
        }

        public static void RegisterTemplate(TemplateSpec template)
        {
            string json = JsonSerializable.ToJson(template);
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_registerTemplate(json);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("registerTemplate", json);
#endif
        }

        public static void RegisterCategory(CategorySpec category)
        {
            string json = JsonSerializable.ToJson(category);
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_registerCategory(json);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("registerCategory", json);
#endif
        }

        public static void SetBadge(int count)
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_setBadge(count);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("setBadge", count);
#endif
        }

        public static void ClearDelivered()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Native.bmn_clearDelivered();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidBackend.Call("clearDelivered");
#endif
        }

        /// <summary>The notification that launched the app (feature 6, "get intent"), or null.</summary>
        public static NotificationData GetLaunchNotification()
        {
#if UNITY_IOS && !UNITY_EDITOR
            IntPtr ptr = Native.bmn_getLaunchNotification();
            if (ptr == IntPtr.Zero) return null;
            try
            {
                string json = Marshal.PtrToStringAnsi(ptr);
                return string.IsNullOrEmpty(json) ? null : JsonSerializable.FromJson<NotificationData>(json);
            }
            finally
            {
                Native.bmn_free(ptr);
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            string json = AndroidBackend.CallStr("getLaunchNotification");
            return string.IsNullOrEmpty(json) ? null : JsonSerializable.FromJson<NotificationData>(json);
#else
            return null;
#endif
        }

        // MARK: Offer / conversion analytics helpers

        /// <summary>
        /// The click stage, spelled as the platform watches it. Cross-platform wire contract, matched by
        /// iOS/Android <c>FunnelType.Clicked</c> and the web SDK's <c>FunnelStage.Clicked</c>. Every
        /// platform-emitted name lives under the reserved <c>beam_</c> prefix; the old unprefixed
        /// <c>Clicked</c> is no longer watched and silently counts nothing.
        /// </summary>
        private const string ClickedStage = "beam_clicked";

        /// <summary>Human-readable stage label used in log messages.</summary>
        private const string ClickedLabel = "Clicked";

        /// <summary>
        /// Low-cardinality producer label. The platform no longer routes on the category — the reserved
        /// stage name is what marks a funnel event — so this is a BI descriptor only.
        /// </summary>
        private const string OfferCategory = "notification";

        /// <summary>
        /// Record that the player clicked an offer that came from a journey notification.
        /// Emits a <c>beam_clicked</c> funnel <see cref="CoreEvent"/> via the player's Beamable
        /// analytics service. <paramref name="journey"/> carries the context that arrived in the
        /// notification's intent data (see <see cref="NotificationData.JourneyIntent"/>) so the
        /// click attributes back to the originating notification — the platform matches it on the
        /// push's <c>OutreachId</c>. No-op when the journey is not tracked (missing journeyId/nodeId).
        /// There is deliberately no conversion counterpart: the platform concludes a conversion when
        /// the player meets a journey objective, and ignores any a device reports.
        /// </summary>
        /// <param name="journey">The journey intent data the notification carried.</param>
        /// <param name="offer">The single offer that was clicked (optional).</param>
        public static void TrackOfferClicked(NotificationIntentData journey, Offer offer = null) =>
            TrackOfferFunnel(ClickedStage, ClickedLabel, journey, offer);

        /// <summary>
        /// Convenience overload taking the raw journey/node ids plus the optional offer, for callers
        /// that only kept the ids from the originating notification.
        /// </summary>
        public static void TrackOfferClicked(string journeyId, string nodeId, Offer offer = null) =>
            TrackOfferFunnel(ClickedStage, ClickedLabel, BuildIntent(journeyId, nodeId), offer);

        private static NotificationIntentData BuildIntent(string journeyId, string nodeId) =>
            new NotificationIntentData { JourneyId = journeyId, NodeId = nodeId };

        // Builds the funnel CoreEvent and sends it through the player's analytics service.
        // `stage` is the event name the platform watches; `funnelType` is the readable label for logs.
        private static void TrackOfferFunnel(string stage, string funnelType, NotificationIntentData journey, Offer offer)
        {
            if (journey == null || !journey.IsTrackedJourney)
            {
                Debug.LogWarning("[BeamableNotifications] TrackOffer" + funnelType +
                                 " ignored: intent data is not a tracked journey (journeyId + nodeId required).");
                return;
            }

            // Single offer relevant to this event: the explicit one, else the first carried.
            Offer effectiveOffer = offer;
            if (effectiveOffer == null && journey.Offers != null && journey.Offers.Count > 0)
                effectiveOffer = journey.Offers[0];

            var p = new Dictionary<string, object>();
            if (journey.JourneyId != null) p["journeyId"] = journey.JourneyId;
            if (journey.NodeId != null) p["nodeId"] = journey.NodeId;
            // The beam_* stage schemas type gamerTag as an integer; the push carries it as a string.
            if (long.TryParse(journey.GamerTag, out var gamerTag)) p["gamerTag"] = gamerTag;
            if (journey.AccountId != null) p["accountId"] = journey.AccountId;
            if (journey.CidPid != null) p["cidPid"] = journey.CidPid;
            if (effectiveOffer != null) p["offerData"] = JsonSerializable.Serialize(effectiveOffer);
            if (journey.Deeplink != null) p["deeplink"] = journey.Deeplink;
            // Echo the message-rail per-recipient join key so the funnel attributes back to the exact
            // recipient the notification was delivered to (matches the backend funnel's outreachId key).
            if (journey.OutreachId != null) p["outreachId"] = journey.OutreachId;
            // The schema's trackId is the outreach id when the send gave none.
            var trackId = string.IsNullOrEmpty(journey.TrackId) ? journey.OutreachId : journey.TrackId;
            if (!string.IsNullOrEmpty(trackId)) p["trackId"] = trackId;
            // A push sent before the rail stamped federationId came from the push rail.
            p["federationId"] = journey.FederationId ?? "push";
            p["funnelType"] = "notification"; // the schema's enum value for push

            try
            {
                var analytics = ResolveAnalyticsService();
                if (analytics == null)
                {
                    Debug.LogWarning("[BeamableNotifications] No IBeamAnalyticsService on the Beamable context; " +
                                     "offer " + funnelType + " event was not sent.");
                    return;
                }
                var coreEvent = new CoreEvent(OfferCategory, stage, p);
                analytics.SendAnalyticsEvent(analytics.BuildRequest(coreEvent));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BeamableNotifications] Failed to send offer " + funnelType +
                                 " analytics event: " + e.Message);
            }
        }

        // Pulls the analytics service off the default Beamable context. Lives in Unity.Beamable
        // (BeamContext) + Unity.Beamable.Runtime.Common (IBeamAnalyticsService); both are referenced
        // by this assembly (see Beamable.Notifications.asmdef).
        private static IBeamAnalyticsService ResolveAnalyticsService()
        {
            var ctx = BeamContext.Default;
            return ctx?.ServiceProvider?.GetService<IBeamAnalyticsService>();
        }

        // MARK: Event raisers (used by the Android relay; iOS uses the trampolines below)

        internal static void RaisePermissionResult(PermissionResult r) => OnPermissionResult?.Invoke(r);
        internal static void RaiseTokenReceived(string t) => OnTokenReceived?.Invoke(t);
        internal static void RaiseTokenError(string e) => OnTokenError?.Invoke(e);
        internal static void RaiseNotificationPresented(NotificationData d) => OnNotificationPresented?.Invoke(d);
        internal static void RaiseNotificationReceived(NotificationData d) => OnNotificationReceived?.Invoke(d);
        internal static void RaiseNotificationTapped(NotificationData d) => OnNotificationTapped?.Invoke(d);
        internal static void RaisePendingNotifications(List<NotificationData> l) => OnPendingNotifications?.Invoke(l);
        internal static void RaiseDeliveryReceipts(List<DeliveryReceipt> l) => OnDeliveryReceipts?.Invoke(l);

        // MARK: Native callback trampolines (iOS; static, AOT-safe)

        private static readonly Native.BMNCallback _permission = Permission;
        private static readonly Native.BMNCallback _tokenReceived = TokenReceived;
        private static readonly Native.BMNCallback _tokenError = TokenError;
        private static readonly Native.BMNCallback _presented = Presented;
        private static readonly Native.BMNCallback _received = Received;
        private static readonly Native.BMNCallback _tapped = Tapped;
        private static readonly Native.BMNCallback _pending = Pending;
        private static readonly Native.BMNCallback _receipts = Receipts;

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void Permission(string json)
        {
            var data = JsonSerializable.FromJson<PermissionResult>(json);
            Dispatcher.Run(() => RaisePermissionResult(data));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void TokenReceived(string json)
        {
            var token = JsonSerializable.FromJson<TokenWrapper>(json)?.token;
            Dispatcher.Run(() => RaiseTokenReceived(token));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void TokenError(string json)
        {
            var error = JsonSerializable.FromJson<ErrorWrapper>(json)?.error;
            Dispatcher.Run(() => RaiseTokenError(error));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void Presented(string json)
        {
            var data = JsonSerializable.FromJson<NotificationData>(json);
            Dispatcher.Run(() => RaiseNotificationPresented(data));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void Received(string json)
        {
            var data = JsonSerializable.FromJson<NotificationData>(json);
            Dispatcher.Run(() => RaiseNotificationReceived(data));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void Tapped(string json)
        {
            var data = JsonSerializable.FromJson<NotificationData>(json);
            Dispatcher.Run(() => RaiseNotificationTapped(data));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void Pending(string json)
        {
            var list = NotificationJson.FromJsonArray<NotificationData>(json);
            Dispatcher.Run(() => RaisePendingNotifications(list));
        }

        [MonoPInvokeCallback(typeof(Native.BMNCallback))]
        private static void Receipts(string json)
        {
            var list = NotificationJson.FromJsonArray<DeliveryReceipt>(json);
            Dispatcher.Run(() => RaiseDeliveryReceipts(list));
        }

        private class TokenWrapper : JsonSerializable.ISerializable
        {
            public string token;
            public void Serialize(JsonSerializable.IStreamSerializer s) => s.Serialize("token", ref token);
        }

        private class ErrorWrapper : JsonSerializable.ISerializable
        {
            public string error;
            public void Serialize(JsonSerializable.IStreamSerializer s) => s.Serialize("error", ref error);
        }
    }
}
