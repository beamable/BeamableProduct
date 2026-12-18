import Foundation

// MARK: - JSONValue
//
// A dependency-free, Codable representation of arbitrary JSON. Notification
// `userInfo` payloads are free-form, so we round-trip them through this type
// rather than forcing a fixed schema. It also bridges to/from the
// `[AnyHashable: Any]` dictionaries that UNNotification exposes.

public indirect enum JSONValue: Codable, Equatable {
    case string(String)
    case number(Double)
    case bool(Bool)
    case object([String: JSONValue])
    case array([JSONValue])
    case null

    public init(from decoder: Decoder) throws {
        let container = try decoder.singleValueContainer()
        if container.decodeNil() {
            self = .null
        } else if let b = try? container.decode(Bool.self) {
            self = .bool(b)
        } else if let n = try? container.decode(Double.self) {
            self = .number(n)
        } else if let s = try? container.decode(String.self) {
            self = .string(s)
        } else if let o = try? container.decode([String: JSONValue].self) {
            self = .object(o)
        } else if let a = try? container.decode([JSONValue].self) {
            self = .array(a)
        } else {
            self = .null
        }
    }

    public func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        switch self {
        case .string(let s): try container.encode(s)
        case .number(let n): try container.encode(n)
        case .bool(let b): try container.encode(b)
        case .object(let o): try container.encode(o)
        case .array(let a): try container.encode(a)
        case .null: try container.encodeNil()
        }
    }

    /// Bridge an arbitrary Foundation/`userInfo` value into a `JSONValue`.
    public init(any value: Any) {
        switch value {
        case let v as String: self = .string(v)
        case let v as Bool where type(of: value) == type(of: true): self = .bool(v)
        case let v as Int: self = .number(Double(v))
        case let v as Double: self = .number(v)
        case let v as NSNumber:
            // NSNumber tagged as bool vs numeric.
            if CFGetTypeID(v) == CFBooleanGetTypeID() {
                self = .bool(v.boolValue)
            } else {
                self = .number(v.doubleValue)
            }
        case let v as [Any]: self = .array(v.map { JSONValue(any: $0) })
        case let v as [String: Any]:
            var out: [String: JSONValue] = [:]
            for (k, val) in v { out[k] = JSONValue(any: val) }
            self = .object(out)
        case let v as [AnyHashable: Any]:
            var out: [String: JSONValue] = [:]
            for (k, val) in v { out["\(k)"] = JSONValue(any: val) }
            self = .object(out)
        default:
            self = .null
        }
    }

    /// Convert back to a Foundation value suitable for `UNNotificationContent.userInfo`.
    public var foundationValue: Any {
        switch self {
        case .string(let s): return s
        case .number(let n): return n
        case .bool(let b): return b
        case .null: return NSNull()
        case .array(let a): return a.map { $0.foundationValue }
        case .object(let o):
            var out: [String: Any] = [:]
            for (k, v) in o { out[k] = v.foundationValue }
            return out
        }
    }

    public var stringValue: String? {
        if case .string(let s) = self { return s }
        return nil
    }

    public subscript(_ key: String) -> JSONValue? {
        if case .object(let o) = self { return o[key] }
        return nil
    }
}

// MARK: - Deep link extraction

/// Completes a remote push's deep-link value into a full, openable URL before it is surfaced
/// to engine code, so every consumer receives a ready-to-route link rather than a schemeless
/// fragment. Remote journeys often carry the link as a schemeless value (`"details/55"`) or
/// with the app scheme prepended to the *key* (`"myapp://deeplink": "details/55"`); both should
/// resolve to `myapp://details/55`. The scheme is taken from the key when present, else from the
/// app's first `CFBundleURLSchemes` entry in `Info.plist`; when neither is available the value is
/// passed through unchanged.
enum BMNDeepLink {
    // "<scheme>://<rest>" where scheme follows RFC 3986 (letter, then letters/digits/+-.).
    static let schemePrefix = try! NSRegularExpression(pattern: "^([a-zA-Z][a-zA-Z0-9+.-]*)://(.*)$")
    static let deepLinkKeys: Set<String> = ["deeplink", "deep_link"]

    /// (scheme, rest) when [key] begins with "<scheme>://", else nil.
    static func splitSchemePrefix(_ key: String) -> (scheme: String, rest: String)? {
        let range = NSRange(key.startIndex..., in: key)
        guard let m = schemePrefix.firstMatch(in: key, range: range),
              let sr = Range(m.range(at: 1), in: key),
              let rr = Range(m.range(at: 2), in: key) else { return nil }
        return (String(key[sr]), String(key[rr]))
    }

    /// Prepends [scheme] to a schemeless [value]; returns values that already carry a scheme
    /// (or when [scheme] is nil) unchanged. Scheme-only by design — mapping a bare id to an app
    /// route is app-specific and stays in the consuming app.
    static func normalize(_ value: String, scheme: String?) -> String {
        let trimmed = value.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed.isEmpty { return trimmed }
        if splitSchemePrefix(trimmed) != nil { return trimmed }
        guard let scheme = scheme, !scheme.isEmpty else { return trimmed }
        let rest = trimmed.drop { $0 == "/" }
        return "\(scheme)://\(rest)"
    }

    /// The app's primary custom URL scheme from `Info.plist` (CFBundleURLTypes → CFBundleURLSchemes).
    static var appURLScheme: String? = {
        guard let types = Bundle.main.object(forInfoDictionaryKey: "CFBundleURLTypes") as? [[String: Any]] else {
            return nil
        }
        for type in types {
            if let schemes = type["CFBundleURLSchemes"] as? [String], let first = schemes.first, !first.isEmpty {
                return first
            }
        }
        return nil
    }()
}

public extension Dictionary where Key == String, Value == JSONValue {
    /// Pull the deep link out of a payload, tolerant of key spelling, and complete it into a
    /// full scheme URL (see `BMNDeepLink`). Remote pushes from the backend (and the Android SDK)
    /// send `deeplink` (lowercase); locally scheduled notifications use `deepLink` (camelCase).
    /// We accept either, plus `deep_link`, and also recover the link when the tooling prepends
    /// the app scheme to the key itself (e.g. `"myapp://deeplink"`).
    var bmnDeepLink: String? {
        // 1) Canonical key spellings (value may already be a full URL — kept as-is).
        for variant in ["deepLink", "deeplink", "deep_link"] {
            if let value = self[variant]?.stringValue, !value.isEmpty {
                return BMNDeepLink.normalize(value, scheme: BMNDeepLink.appURLScheme)
            }
        }
        // 2) Scheme-prefixed key (e.g. `"myapp://deeplink": "details/55"`): the scheme on the
        //    key identifies the app scheme, so use it directly to complete the value.
        for (key, value) in self {
            guard let v = value.stringValue, !v.isEmpty,
                  let (scheme, rest) = BMNDeepLink.splitSchemePrefix(key),
                  BMNDeepLink.deepLinkKeys.contains(rest.lowercased()) else { continue }
            return BMNDeepLink.normalize(v, scheme: scheme)
        }
        return nil
    }
}

// MARK: - Journey intent-data schema

/// A single offer carried by a journey notification. `customData` is free-form
/// (the spec's generic `T`), so it travels as an opaque JSON object and is typed only at
/// the engine/SDK layer. `value` is `string|number` on the wire, kept as a `JSONValue`.
public struct NotificationOffer: Codable, Equatable {
    public var itemId: String?
    public var value: JSONValue?
    public var customData: [String: JSONValue]?

    public init(itemId: String? = nil,
                value: JSONValue? = nil,
                customData: [String: JSONValue]? = nil) {
        self.itemId = itemId
        self.value = value
        self.customData = customData
    }
}

/// The canonical notification intent-data schema, parsed out of a notification's
/// `userInfo`. Per Decision Q3 the nested objects (`offers`, `journeyData`) arrive as
/// JSON-encoded **strings** even on iOS, so this parser un-stringifies them. Scalar
/// fields are plain strings. All fields are optional — a notification is only treated as
/// part of a tracked journey when both `journeyId` and `nodeId` are present.
public struct JourneyIntentData: Codable, Equatable {
    public var journeyId: String?
    public var nodeId: String?
    public var gamerTag: String?
    public var accountId: String?
    /// "<cid>.<pid>" realm scope.
    public var cidPid: String?
    public var deeplink: String?
    /// The per-recipient message-rail join key, carried on the push as `beam_outreach`.
    public var outreachId: String?
    /// The send's coordinates, carried on the push as `trackId`
    /// ("journey:{journey}:{version}:{node}").
    public var trackId: String?
    /// The rail that delivered the push; nil on pushes sent before the rail stamped it.
    public var federationId: String?
    public var offers: [NotificationOffer]?
    public var journeyData: [String: JSONValue]?

    public init(journeyId: String? = nil,
                nodeId: String? = nil,
                gamerTag: String? = nil,
                accountId: String? = nil,
                cidPid: String? = nil,
                deeplink: String? = nil,
                outreachId: String? = nil,
                trackId: String? = nil,
                federationId: String? = nil,
                offers: [NotificationOffer]? = nil,
                journeyData: [String: JSONValue]? = nil) {
        self.journeyId = journeyId
        self.nodeId = nodeId
        self.gamerTag = gamerTag
        self.accountId = accountId
        self.cidPid = cidPid
        self.deeplink = deeplink
        self.outreachId = outreachId
        self.trackId = trackId
        self.federationId = federationId
        self.offers = offers
        self.journeyData = journeyData
    }

    /// True when this notification belongs to a tracked journey: both
    /// `journeyId` and `nodeId` are present and non-empty.
    public var isTrackedJourney: Bool {
        guard let c = journeyId, !c.isEmpty, let n = nodeId, !n.isEmpty else { return false }
        return true
    }

    /// Has enough context to authenticate + route a native funnel POST: a realm
    /// scope (`cidPid`) and a `gamerTag`, in addition to being a tracked journey.
    public var canEmitFunnel: Bool {
        guard isTrackedJourney else { return false }
        guard let scope = cidPid, scope.contains("."),
              let tag = gamerTag, !tag.isEmpty else { return false }
        return true
    }

    /// Split `cidPid` ("<cid>.<pid>") into its parts, if well-formed.
    public var cidAndPid: (cid: String, pid: String)? {
        guard let scope = cidPid else { return nil }
        let parts = scope.split(separator: ".", maxSplits: 1).map(String.init)
        guard parts.count == 2, !parts[0].isEmpty, !parts[1].isEmpty else { return nil }
        return (parts[0], parts[1])
    }
}

public extension Dictionary where Key == String, Value == JSONValue {
    /// Parse the journey intent-data schema out of a notification's `userInfo`.
    /// Nested `offers`/`journeyData` are accepted both as JSON-encoded strings (the
    /// canonical wire format per Decision Q3) and — defensively — as already-decoded
    /// objects/arrays, since locally-scheduled notifications may carry real nested values.
    var bmnJourneyIntent: JourneyIntentData {
        var intent = JourneyIntentData()
        intent.journeyId = self["journeyId"]?.stringValue
        intent.nodeId = self["nodeId"]?.stringValue
        intent.gamerTag = self["gamerTag"]?.stringValue
        intent.accountId = self["accountId"]?.stringValue
        intent.cidPid = self["cidPid"]?.stringValue
        intent.deeplink = bmnDeepLink
        // Attribution stamp written by the message rail (PushMessageRailService.WriteIntentData).
        // Echoed back verbatim on the funnel so the journey runtime can attribute the stage to the
        // exact recipient and send node; absent on a push that came from outside a journey.
        // The push spells it `beam_outreach`; engine code handing back an intent object uses the
        // field name, so both are accepted (mirrors Android's KEY_OUTREACH_ID/_ALT).
        intent.outreachId = self["beam_outreach"]?.stringValue ?? self["outreachId"]?.stringValue
        intent.trackId = self["trackId"]?.stringValue
        intent.federationId = self["federationId"]?.stringValue

        if let offers = self["offers"] {
            intent.offers = JSONValue.bmnDecodeStringified([NotificationOffer].self, from: offers)
        }
        if let journeyData = self["journeyData"] {
            switch journeyData {
            case .object(let o): intent.journeyData = o
            case .string(let s):
                if let obj = JSON.decode([String: JSONValue].self, from: s) {
                    intent.journeyData = obj
                }
            default: break
            }
        }
        return intent
    }
}

extension JSONValue {
    /// Decode a `Codable` from a `JSONValue` that may be either a JSON-encoded string
    /// (the stringified wire format) or an already-structured value. Returns nil on
    /// mismatch so a malformed field is skipped rather than failing the whole parse.
    static func bmnDecodeStringified<T: Decodable>(_ type: T.Type, from value: JSONValue) -> T? {
        switch value {
        case .string(let s):
            return JSON.decode(type, from: s)
        case .array, .object:
            guard let data = try? JSON.encoder.encode(value) else { return nil }
            return try? JSON.decoder.decode(type, from: data)
        default:
            return nil
        }
    }
}

// MARK: - Inbound payload (callbacks / get-intent)

/// A normalized view of a notification, delivered to engine code as JSON.
public struct NotificationData: Codable, Equatable {
    public var id: String
    public var title: String?
    public var body: String?
    public var subtitle: String?
    /// Convenience field lifted out of `userInfo` when present (see `bmnDeepLink` — accepts
    /// `deepLink` / `deeplink` / `deep_link`).
    public var deepLink: String?
    /// The action button identifier, when the event originated from a tap on an action.
    public var actionId: String?
    /// Set when this notification launched the app (cold start).
    public var wasLaunch: Bool?

    // MARK: Journey intent-data — additive. Lifted out of `userInfo` and surfaced
    // to engines alongside the existing fields. All optional, so the synthesized Codable
    // uses `encodeIfPresent` and omits them when absent — keeping the existing JSON shape
    // (no new keys appear for non-journey notifications) for backward compatibility.
    public var journeyId: String?
    public var nodeId: String?
    public var gamerTag: String?
    public var accountId: String?
    public var cidPid: String?
    /// The push's attribution stamp, surfaced so engine code can echo it back on `trackOffer*`.
    public var outreachId: String?
    public var trackId: String?
    /// Parsed offers (un-stringified from the wire format).
    public var offers: [NotificationOffer]?
    /// Parsed free-form journey data (un-stringified).
    public var journeyData: [String: JSONValue]?

    /// Free-form payload (remote `aps` siblings or local `userInfo`).
    public var userInfo: [String: JSONValue]

    public init(id: String,
                title: String? = nil,
                body: String? = nil,
                subtitle: String? = nil,
                deepLink: String? = nil,
                actionId: String? = nil,
                wasLaunch: Bool? = nil,
                journeyId: String? = nil,
                nodeId: String? = nil,
                gamerTag: String? = nil,
                accountId: String? = nil,
                cidPid: String? = nil,
                outreachId: String? = nil,
                trackId: String? = nil,
                offers: [NotificationOffer]? = nil,
                journeyData: [String: JSONValue]? = nil,
                userInfo: [String: JSONValue] = [:]) {
        self.id = id
        self.title = title
        self.body = body
        self.subtitle = subtitle
        self.deepLink = deepLink
        self.actionId = actionId
        self.wasLaunch = wasLaunch
        self.journeyId = journeyId
        self.nodeId = nodeId
        self.gamerTag = gamerTag
        self.accountId = accountId
        self.cidPid = cidPid
        self.outreachId = outreachId
        self.trackId = trackId
        self.offers = offers
        self.journeyData = journeyData
        self.userInfo = userInfo
    }

    /// The journey intent view of this notification.
    public var journeyIntent: JourneyIntentData {
        JourneyIntentData(journeyId: journeyId, nodeId: nodeId, gamerTag: gamerTag,
                           accountId: accountId, cidPid: cidPid,
                           deeplink: deepLink ?? userInfo.bmnDeepLink,
                           outreachId: outreachId, trackId: trackId,
                           federationId: userInfo["federationId"]?.stringValue,
                           offers: offers, journeyData: journeyData)
    }
}

// MARK: - Local scheduling request

public struct TriggerSpec: Codable, Equatable {
    public enum Kind: String, Codable {
        case immediate
        case timeInterval
        case calendar
    }
    public var type: Kind
    /// For `.timeInterval`: seconds from now (>= 1 when repeating).
    public var seconds: Double?
    public var repeats: Bool?
    /// For `.calendar`: explicit components (any subset).
    public var year: Int?
    public var month: Int?
    public var day: Int?
    public var hour: Int?
    public var minute: Int?
    public var second: Int?
    public var weekday: Int?

    public init(type: Kind = .immediate) { self.type = type }
}

public struct AttachmentSpec: Codable, Equatable {
    public var identifier: String?
    /// Local file path or file URL string. Remote URLs are handled by the NSE, not here.
    public var url: String
    public var typeHint: String?
}

public struct LocalRequest: Codable, Equatable {
    public var id: String
    public var title: String?
    public var body: String?
    public var subtitle: String?
    public var badge: Int?
    public var sound: String?            // "default", "none", or a bundled filename
    public var categoryId: String?
    public var threadId: String?
    public var interruptionLevel: String? // passive | active | timeSensitive | critical
    public var trigger: TriggerSpec?
    public var attachments: [AttachmentSpec]?
    public var userInfo: [String: JSONValue]?
    /// When set, the named template supplies defaults; `templateValues` fills placeholders.
    public var templateId: String?
    public var templateValues: [String: String]?
}

// MARK: - Templates & categories

public struct TemplateSpec: Codable, Equatable {
    public var id: String
    public var titleFormat: String?
    public var bodyFormat: String?
    public var subtitleFormat: String?
    public var sound: String?
    public var categoryId: String?
    public var badge: Int?
    public var defaultAttachments: [AttachmentSpec]?
}

public struct ActionSpec: Codable, Equatable {
    public var id: String
    public var title: String
    public var foreground: Bool?
    public var destructive: Bool?
    public var authenticationRequired: Bool?
}

public struct CategorySpec: Codable, Equatable {
    public var id: String
    public var actions: [ActionSpec]
    /// Placeholder shown when notifications of this category are hidden on the lock screen.
    public var hiddenPreviewsBodyPlaceholder: String?
}

// MARK: - Permission

public struct PermissionOptions: Codable, Equatable {
    public var alert: Bool?
    public var badge: Bool?
    public var sound: Bool?
    public var provisional: Bool?
    public var criticalAlert: Bool?
    public var carPlay: Bool?

    // A struct's memberwise/empty init is implicitly `internal`, so cross-module callers (the
    // RN bridge) can't write `PermissionOptions()`. Declare a public init so they can.
    public init(alert: Bool? = nil,
                badge: Bool? = nil,
                sound: Bool? = nil,
                provisional: Bool? = nil,
                criticalAlert: Bool? = nil,
                carPlay: Bool? = nil) {
        self.alert = alert
        self.badge = badge
        self.sound = sound
        self.provisional = provisional
        self.criticalAlert = criticalAlert
        self.carPlay = carPlay
    }
}

public struct PermissionResult: Codable, Equatable {
    /// notDetermined | denied | authorized | provisional | ephemeral
    public var status: String
    public var granted: Bool
    public var alert: Bool?
    public var badge: Bool?
    public var sound: Bool?
}

// MARK: - Delivery receipts (feature 8)

public struct DeliveryReceipt: Codable, Equatable {
    public var id: String
    /// Seconds since 1970, recorded by whichever process observed delivery.
    public var timestamp: Double
    public var source: String   // "nse" | "app"
    public var userInfo: [String: JSONValue]?
}

// MARK: - Beamable analytics auth + funnel

/// Player session credentials + realm routing, persisted by the SDK into the App Group so
/// the native funnel POST (and the closed-app NSE) can authenticate without the engine VM
/// being alive (Decision Q5). The SDK keeps this updated on login/refresh and clears
/// it on logout. No realm secret is ever stored here.
public struct AuthConfig: Codable, Equatable {
    public var accessToken: String?
    public var refreshToken: String?
    /// Absolute epoch **milliseconds** when `accessToken` expires. This is the canonical
    /// cross-platform contract: the engine SDKs (Unity C#, React Native TS) write this field
    /// as absolute epoch-ms via `bmn_configureAuth`, matching Android. The native refresh
    /// path (`BeamableAnalytics.refresh`) also stores the new expiry as epoch-ms.
    public var accessTokenExpiresAt: Double?
    public var cid: String?
    public var pid: String?
    /// API host, e.g. "https://api.beamable.com" (no trailing slash required).
    public var host: String?

    public init(accessToken: String? = nil,
                refreshToken: String? = nil,
                accessTokenExpiresAt: Double? = nil,
                cid: String? = nil,
                pid: String? = nil,
                host: String? = nil) {
        self.accessToken = accessToken
        self.refreshToken = refreshToken
        self.accessTokenExpiresAt = accessTokenExpiresAt
        self.cid = cid
        self.pid = pid
        self.host = host
    }

    /// True when the access token is missing or within `skew` seconds of expiry.
    ///
    /// `accessTokenExpiresAt` is absolute epoch **milliseconds** (canonical contract), so the
    /// `now` (epoch seconds, the default) and `skew` (seconds) are converted to milliseconds
    /// before the comparison. The default `skew` is 60s to match Android.
    public func isAccessTokenStale(now: Double = Date().timeIntervalSince1970,
                                   skew: Double = 60) -> Bool {
        guard let token = accessToken, !token.isEmpty else { return true }
        // A nil or <= 0 expiry means "unknown" — do NOT proactively refresh; rely on the
        // 401/403 retry path instead. Only compute staleness against a real positive expiry
        // (matches Android's `expiresAt in 1 until (now + skew)`).
        guard let expMs = accessTokenExpiresAt, expMs > 0 else { return false }
        let nowMs = now * 1000.0
        let skewMs = skew * 1000.0
        return nowMs >= (expMs - skewMs)
    }
}

/// One funnel event — the engine-facing / wire param bag. `op`/`e`/`p` are
/// assembled by `BeamableAnalytics` when POSTing; this struct is what we persist for replay
/// when a closed-app POST can't finish in the NSE budget (fallback).
public struct FunnelEvent: Codable, Equatable {
    /// The stage LABEL (`FunnelType.label`: Sent | Received | Opened | Clicked), reported on
    /// `FunnelResult`. The event name on the wire is `eventName`, never this.
    public var funnelType: String
    public var journeyId: String
    public var nodeId: String
    public var gamerTag: String?
    public var accountId: String?
    public var cidPid: String?
    public var deeplink: String?
    /// The push's attribution stamp, echoed back verbatim. Together these are what let the journey
    /// runtime count this stage against the send node that produced the push; both are absent when
    /// the funnel wasn't triggered by a journey push.
    public var outreachId: String?
    public var trackId: String?
    public var federationId: String?
    /// The offer(s) this event concerns (omitted when none). Stage events (Sent/Received/Opened)
    /// carry every offer the push held; Clicked carries only the concerned offer. Emitted
    /// as a single `offerData` JSON-array column so any offer shape survives intact.
    public var offers: [NotificationOffer]?
    /// Free-form journey metadata carried by the push (omitted when absent). Emitted on every
    /// stage as a stringified-JSON `journeyData` column.
    public var journeyData: [String: JSONValue]?
    /// Timestamp the event was observed (seconds since 1970).
    public var timestamp: Double

    public init(funnelType: String,
                journeyId: String,
                nodeId: String,
                gamerTag: String? = nil,
                accountId: String? = nil,
                cidPid: String? = nil,
                deeplink: String? = nil,
                outreachId: String? = nil,
                trackId: String? = nil,
                federationId: String? = nil,
                offers: [NotificationOffer]? = nil,
                journeyData: [String: JSONValue]? = nil,
                timestamp: Double = Date().timeIntervalSince1970) {
        self.funnelType = funnelType
        self.journeyId = journeyId
        self.nodeId = nodeId
        self.gamerTag = gamerTag
        self.accountId = accountId
        self.cidPid = cidPid
        self.deeplink = deeplink
        self.outreachId = outreachId
        self.trackId = trackId
        self.federationId = federationId
        self.offers = offers
        self.journeyData = journeyData
        self.timestamp = timestamp
    }

    /// The analytics event name (`e`) this stage is reported under — the `beam_*` wire name. Derived
    /// rather than stored so events persisted for replay by an older build (which stored only the
    /// label) still go out under the name the platform watches. An unknown value passes through.
    public var eventName: String {
        FunnelType.from(funnelType)?.rawValue ?? funnelType
    }

    /// Stable identity for replay dedup. The same Received event can be enqueued twice
    /// — once by the NSE safety-timer persist and once by `emit`'s own persist-on-failure —
    /// which would otherwise replay (and double-count) the same funnel stage. Keyed on the
    /// journey coordinates + funnel stage + gamerTag + the specific offer it concerns (so
    /// distinct Clicked events for different offers of the same journey are NOT
    /// collapsed). `gamerTag` is included so an offline account-switch on a shared device
    /// doesn't collapse two players' otherwise-identical events.
    /// Deliberately excludes `timestamp`, which differs between the two enqueue paths.
    public var dedupKey: String {
        [funnelType, journeyId, nodeId, gamerTag ?? "", offers?.first?.itemId ?? ""].joined(separator: "|")
    }
}

/// The outcome of a native funnel-analytics POST, reported once per emitted `FunnelEvent`.
/// Mirrors Android's `onFunnelResult(funnelType, ok, statusCode, message)` so the engine
/// wrappers surface one shape on both platforms. `statusCode` is 0 when no HTTP attempt was
/// made (missing auth/scope, or the request couldn't be built).
public struct FunnelResult: Codable, Equatable {
    public var funnelType: String
    public var ok: Bool
    public var statusCode: Int
    public var message: String

    public init(funnelType: String, ok: Bool, statusCode: Int, message: String) {
        self.funnelType = funnelType
        self.ok = ok
        self.statusCode = statusCode
        self.message = message
    }
}

/// The device-reported funnel stages. No `converted`: the platform concludes a conversion when
/// the player meets a journey objective, and ignores any a device reports.
///
/// The raw value is the analytics event NAME (`e`) the platform watches. Every platform-emitted
/// name lives in the reserved `beam_` namespace, so an authored game event can never collide with
/// a stage. The handset's arrival receipt and the rail's delivery ack are one fact, one name:
/// `beam_delivered`. An old spelling is not an error on the server — it is simply never watched,
/// so the funnel reads zero while the POST still returns 202.
public enum FunnelType: String, CaseIterable {
    case sent = "beam_sent"
    case delivered = "beam_delivered"
    case opened = "beam_opened"
    case clicked = "beam_clicked"

    /// The human-readable stage label carried in `FunnelResult`. Kept at its pre-`beam_` spelling
    /// on purpose: engine wrappers surface it on `funnelResult`.
    public var label: String {
        switch self {
        case .sent: return "Sent"
        case .delivered: return "Received"
        case .opened: return "Opened"
        case .clicked: return "Clicked"
        }
    }

    /// Resolve a stage from either spelling: the wire name (`beam_opened`) or a label (`Opened`).
    /// Labels matter because `FunnelEvent.funnelType` stores the label, and events persisted for
    /// replay by an older build do too. `Delivered` is accepted as the rail's spelling of `Received`.
    public static func from(_ value: String) -> FunnelType? {
        if let type = FunnelType(rawValue: value) { return type }
        if value == "Delivered" { return .delivered }
        return allCases.first { $0.label == value }
    }
}

/// Engine-facing request for the offer-tracking helpers. Carries the journey
/// context that arrived in the notification's intent data so an in-app offer click
/// can be attributed back to the originating journey. The `offer` is the single offer the
/// user acted on. `gamerTag`/`accountId`/`cidPid` are optional here because the helper
/// falls back to the persisted `AuthConfig` (cid/pid) when the caller omits the scope.
public struct OfferTrackRequest: Codable, Equatable {
    public var journeyId: String
    public var nodeId: String
    public var gamerTag: String?
    public var accountId: String?
    public var cidPid: String?
    public var deeplink: String?
    /// The attribution stamp the caller read off the notification that started this flow. Optional:
    /// without it the funnel still records in the warehouse, it just can't be attributed to a
    /// journey send node (so the portal's funnel counters won't move).
    public var outreachId: String?
    public var trackId: String?
    public var offer: NotificationOffer?

    public init(journeyId: String,
                nodeId: String,
                gamerTag: String? = nil,
                accountId: String? = nil,
                cidPid: String? = nil,
                deeplink: String? = nil,
                outreachId: String? = nil,
                trackId: String? = nil,
                offer: NotificationOffer? = nil) {
        self.journeyId = journeyId
        self.nodeId = nodeId
        self.gamerTag = gamerTag
        self.accountId = accountId
        self.cidPid = cidPid
        self.deeplink = deeplink
        self.outreachId = outreachId
        self.trackId = trackId
        self.offer = offer
    }

    /// Convert to a `JourneyIntentData`, filling scope from the persisted auth config when
    /// the caller didn't supply it (cid/pid → cidPid).
    public func intent(fallbackAuth: AuthConfig?) -> JourneyIntentData {
        var resolvedCidPid = cidPid
        if resolvedCidPid == nil, let cid = fallbackAuth?.cid, let pid = fallbackAuth?.pid {
            resolvedCidPid = "\(cid).\(pid)"
        }
        return JourneyIntentData(journeyId: journeyId,
                                  nodeId: nodeId,
                                  gamerTag: gamerTag,
                                  accountId: accountId,
                                  cidPid: resolvedCidPid,
                                  deeplink: deeplink,
                                  outreachId: outreachId,
                                  trackId: trackId,
                                  offers: offer.map { [$0] },
                                  journeyData: nil)
    }
}

// MARK: - JSON helpers

public enum JSON {
    public static let encoder: JSONEncoder = {
        let e = JSONEncoder()
        e.outputFormatting = [.sortedKeys]
        return e
    }()

    public static let decoder = JSONDecoder()

    public static func encode<T: Encodable>(_ value: T) -> String {
        guard let data = try? encoder.encode(value),
              let str = String(data: data, encoding: .utf8) else {
            return "{}"
        }
        return str
    }

    public static func decode<T: Decodable>(_ type: T.Type, from string: String) -> T? {
        guard let data = string.data(using: .utf8) else { return nil }
        return try? decoder.decode(type, from: data)
    }
}
