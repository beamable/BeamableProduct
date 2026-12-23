using Beamable.Common;
using Beamable.Common.Api;
using Beamable.Common.Api.Auth;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Beamable.Server.Common;
using Newtonsoft.Json;
using System.Text;
using Beamable.Server;
using System.Net.Http.Headers;
using TokenResponse = Beamable.Common.Api.Auth.TokenResponse;

namespace cli;

public class CliRequester : IRequester
{

	private readonly int ProgressiveDelayIncreaser = 5;
	private readonly IRequesterInfo _requesterInfo;

	/// <summary>
	/// How many times a rate-limited (429) request is retried before giving up. A parallel service
	/// launch (`beam project run --with-group`) fans every service's `generate-env` at the gateway
	/// at once, which trips the limiter; without a retry here the losing service dies outright.
	/// </summary>
	private const int MaxRateLimitRetries = 5;

	/// <summary>
	/// Exponential back-off with +/-20% jitter: ~2s, 4s, 8s, 16s, 32s. The jitter matters more than
	/// the curve — a fixed delay just re-synchronises the herd that caused the 429 in the first
	/// place. Mirrors <c>ContentService.PostBatchWithRetryAsync</c>.
	/// </summary>
	private static int RateLimitDelayMs(int attempt)
	{
		var baseDelayMs = 1000 << (attempt + 1);
		var jitterMs = Random.Shared.Next(-baseDelayMs / 5, baseDelayMs / 5);
		return Math.Max(500, baseDelayMs + jitterMs);
	}
	
	public IAccessToken AccessToken => _requesterInfo.Token;
	public string Pid => AccessToken.Pid;
	public string Cid => AccessToken.Cid;

	public Dictionary<string, string> GlobalHeaders { get; } = new Dictionary<string, string>();

	/// <summary>
	/// When set, overrides the <c>X-BEAM-SCOPE</c> header for every request instead of the default
	/// <c>{cid}.{pid}</c>. Used by zone-scoped operations (e.g. <c>beam deploy --scope zone</c>) to target
	/// the zone manifest via a <c>{cid}.{zid}</c> scope. Set it around the scoped operation and clear it
	/// (null/empty) afterward — see <see cref="WithBeamScope"/>.
	/// </summary>
	public string BeamScopeOverride { get; set; }

	/// <summary>
	/// Sets <see cref="BeamScopeOverride"/> for the lifetime of the returned handle and restores the prior
	/// value on dispose, so callers can scope a block of requests without leaking the override.
	/// </summary>
	public IDisposable WithBeamScope(string scope)
	{
		var previous = BeamScopeOverride;
		BeamScopeOverride = scope;
		return new ScopeResetter(this, previous);
	}

	/// <summary>
	/// The <c>X-BEAM-SCOPE</c> value the next request will send: <see cref="BeamScopeOverride"/> when set
	/// (e.g. a zone deploy's <c>{cid}.{zid}</c>), otherwise the default <c>{cid}.{pid}</c> (or just <c>{cid}</c>
	/// with no realm selected). Surfaced in the verbose request log so callers can confirm the scope.
	/// </summary>
	private string GetEffectiveScope(string uri)
	{
		if (!string.IsNullOrEmpty(BeamScopeOverride) && !IsAuthTokenRequest(uri))
		{
			return BeamScopeOverride;
		}
		var pid = AccessToken?.Pid ?? Pid;
		var cid = AccessToken?.Cid ?? Cid;
		return string.IsNullOrEmpty(pid) ? cid : $"{cid}.{pid}";
	}

	/// <summary>
	/// The cid and scope id the next request targets: parsed from <see cref="BeamScopeOverride"/> when set (a zone
	/// deploy's <c>{cid}.{zid}</c> gives the zid), otherwise the current cid and pid.
	/// </summary>
	public (string cid, string scopeId) GetEffectiveScopeIds()
	{
		if (string.IsNullOrEmpty(BeamScopeOverride))
		{
			return (AccessToken?.Cid ?? Cid, AccessToken?.Pid ?? Pid);
		}

		var scopeParts = BeamScopeOverride.Split('.', 2);
		return (scopeParts[0], scopeParts.Length > 1 ? scopeParts[1] : AccessToken?.Pid ?? Pid);
	}

	private sealed class ScopeResetter : IDisposable
	{
		private readonly CliRequester _requester;
		private readonly string _previous;
		public ScopeResetter(CliRequester requester, string previous)
		{
			_requester = requester;
			_previous = previous;
		}
		public void Dispose() => _requester.BeamScopeOverride = _previous;
	}

	public CliRequester(IRequesterInfo requesterInfo)
	{
		_requesterInfo = requesterInfo;
	}

	public async Promise<T> RequestJson<T>(Method method, string uri, JsonSerializable.ISerializable body,
		bool includeAuthHeader = true)
	{
		var jsonFields = JsonSerializable.Serialize(body);
		var json = Json.Serialize(jsonFields, new StringBuilder());

		return await CustomRequest<T>(method, uri, json, includeAuthHeader);
	}

	public async Promise<T> CustomRequest<T>(Method method, string uri, object body = null, bool includeAuthHeader = true,
										  Func<string, T> parser = null, bool customerScoped = false, IEnumerable<string> customHeaders = null)
	{
		Log.Verbose($"{method} call: {uri} (X-BEAM-SCOPE={GetEffectiveScope(uri)})");

		using HttpClient client = GetClient(_requesterInfo.Host, includeAuthHeader, AccessToken, GetEffectiveScope(uri));
		var request = PrepareRequest(method, _requesterInfo.Host, uri, body);
		
		if (GlobalHeaders != null)
		{
			foreach (var kvp in GlobalHeaders)
			{
				request.Headers.Add(kvp.Key, kvp.Value);
			}
		}
		
		if (customHeaders != null)
		{
			foreach (string customHeader in customHeaders)
			{
				var headers = customHeader.Split('=');
				var key = headers[0];
				var value = headers[1];
				if (headers.Length != 2)
					continue;
				
				if (request.Headers.Contains(key))
				{
					request.Headers.Remove(key);
				}
				request.Headers.Add(key, value);
			}
		}


		Log.Verbose($"Calling: {request}");

		if (_requesterInfo.IsDryRun)
		{
			Log.Verbose($"DRYRUN ENABLED: NO NETWORKING ALLOWED.");
			return default(T);
		}

		var result = await client.SendAsync(request);

		Log.Verbose($"RESULT: {result}");

		if (!result.IsSuccessStatusCode)
		{
			await using Stream stream = await result.Content.ReadAsStreamAsync();
			using var reader = new StreamReader(stream, Encoding.UTF8);
			var rawResponse = await reader.ReadToEndAsync();
			Log.Verbose($"RESPONSE BODY:\n{rawResponse}");
			throw new RequesterException("Cli", method.ToReadableString(), uri, (int)result.StatusCode, rawResponse);
		}

		T parsed;
		{
			await using Stream stream = await result.Content.ReadAsStreamAsync();
			using var reader = new StreamReader(stream, Encoding.UTF8);
			var rawResponse = await reader.ReadToEndAsync();
			Log.Verbose($"RESPONSE BODY:\n{rawResponse}");

			if (typeof(T) == typeof(string) && rawResponse is T response)
			{
				return response;
			}
			if (parser != null && string.IsNullOrWhiteSpace(rawResponse) && typeof(JsonSerializable.ISerializable).IsAssignableFrom(typeof(T)))
			{
				return default;
			}
			if (parser != null)
			{
				// if there is a custom parser, use that.
				parsed = parser(rawResponse);
			}
			else
			{
				// otherwise use JSON
				parsed = JsonConvert.DeserializeObject<T>(rawResponse, UnitySerializationSettings.Instance);
			}
		}
		return parsed;
	}

	public Promise<T> Request<T>(Method method, string uri, object body = null, bool includeAuthHeader = true, Func<string, T> parser = null,
		bool useCache = false)
	{
		return InternalRequest<T>(method, uri, body, includeAuthHeader, parser, useCache, 0);
	}

	/// <summary>
	/// Token requests always go to the realm (or customer) scope, whatever <see cref="BeamScopeOverride"/> says:
	/// a refresh carries no Authorization header, and the gateway answers 403 to a zone request without a zone role.
	/// </summary>
	private static bool IsAuthTokenRequest(string uri) =>
		uri?.Contains("auth/token", StringComparison.OrdinalIgnoreCase) == true;

	private Promise<T> InternalRequest<T>(Method method, string uri, object body = null, bool includeAuthHeader = true,
		Func<string, T> parser = null,
		bool useCache = false, int retryCount = 0)
	{
		// A request to the auth-token endpoint must never itself trigger a token refresh:
		// GetTokenAndRetry -> LoginRefreshToken -> POST /basic/auth/token, so if that POST
		// fails (e.g. auth host down -> 401/502/timeout) and re-entered the refresh path it
		// would mutually recurse (token POST -> refresh -> token POST -> ...) into a
		// StackOverflow. Fail such requests fast instead of refreshing.
		var isAuthTokenRequest = IsAuthTokenRequest(uri);

		return CustomRequest(method, uri, body, includeAuthHeader, parser, false).RecoverWith(error =>
		{
			switch (error)
			{
				case RequesterException e when e.Status == 401:
					Log.Warning(
						$"Unauthorized access with token: [{AccessToken.Token}], please make sure you're logged in");

					if (retryCount >= 1 || string.IsNullOrEmpty(AccessToken.RefreshToken) || isAuthTokenRequest)
					{
						break;
					}

					return GetTokenAndRetry<T>(method, uri, body, includeAuthHeader, parser, useCache, retryCount);
				case RequesterException { RequestError.error: "TimeOutError" }:
					if (isAuthTokenRequest)
					{
						break;
					}

					BeamableLogger.LogWarning("Timeout error, retrying in few seconds... ");
					// Carry retryCount forward: routing through Request<T> resets it to 0, turning this
					// into an unbounded fixed-delay loop instead of a progressive one.
					return Task.Delay(TimeSpan.FromSeconds(ProgressiveDelayIncreaser * (retryCount + 1))).ToPromise().FlatMap(_ =>
						InternalRequest<T>(method, uri, body, includeAuthHeader, parser, useCache, retryCount + 1));
				case RequesterException e when e.Status == 429:
					// The gateway rate-limits bursts; a 429 is transient by definition, so retry it
					// rather than failing the caller. Note RequesterException carries no headers, so
					// Retry-After cannot be honoured — the back-off is purely exponential.
					if (retryCount >= MaxRateLimitRetries || isAuthTokenRequest)
					{
						BeamableLogger.LogWarning(
							$"Rate limited by {_requesterInfo.Host} on [{uri}] and out of retries after {retryCount} attempt(s).");
						break;
					}

					var rateLimitDelayMs = RateLimitDelayMs(retryCount);
					BeamableLogger.LogWarning(
						$"Rate limited (429) on [{uri}] — retrying in {rateLimitDelayMs}ms (attempt {retryCount + 1}/{MaxRateLimitRetries}).");
					return Task.Delay(rateLimitDelayMs).ToPromise().FlatMap(_ =>
						InternalRequest<T>(method, uri, body, includeAuthHeader, parser, useCache, retryCount + 1));
				// ExpiresAt is a local estimate, shorter than the token's real lifetime, so on its own it doesn't
				// explain a failure. A 404 is an answer about the resource that callers handle (a scope with no
				// manifest yet), and a refresh would replace it with whatever the refresh itself fails with.
				case RequesterException e when e.RequestError?.error is "ExpiredTokenError" ||
				                               e.Status == 403 ||
				                               (e.Status != 404 && !string.IsNullOrWhiteSpace(AccessToken.RefreshToken) &&
				                                AccessToken.ExpiresAt < DateTime.Now):
					Log.Debug(
						"Got failure for token " + AccessToken.Token + " because " + e.RequestError?.error);

					if (retryCount >= 1 || string.IsNullOrEmpty(AccessToken.RefreshToken) || isAuthTokenRequest)
					{
						break;
					}

					return GetTokenAndRetry<T>(method, uri, body, includeAuthHeader, parser, useCache, retryCount);
				case RequesterException e when e.Status == 502:
					BeamableLogger.LogWarning(
						$"Problems with host {_requesterInfo.Host}. Got a [{e.Status}] and Message = [{e.Message}]");
					if (retryCount >= 5 || string.IsNullOrEmpty(AccessToken.RefreshToken) || isAuthTokenRequest)
					{
						break;
					}

					return GetTokenAndRetry<T>(method, uri, body, includeAuthHeader, parser, useCache, retryCount);
				case RequesterException e when e.Status > 500 && e.Status < 510:
					BeamableLogger.LogWarning(
						$"Problems with host {_requesterInfo.Host}. Got a [{e.Status}] and Message = [{e.Message}]");
					break;
			}

			return Promise<T>.Failed(error);
		}).ReportInnerException();
	}

	private async Promise<T> GetTokenAndRetry<T>(Method method, string uri, object body = null, bool includeAuthHeader = true, Func<string, T> parser = null,
		bool useCache = false, int retryCount = 0)
	{
		var authService = new AuthApi(this);

		TokenResponse tokenResponse = await authService.LoginRefreshToken(AccessToken.RefreshToken);
		Log.Debug(
			$"Got new token: access=[{tokenResponse.access_token}] refresh=[{tokenResponse.refresh_token}] type=[{tokenResponse.token_type}] ");
		
		_requesterInfo.SetToken(tokenResponse);
		_requesterInfo.SaveCurrentTokenToFile();
		
		return await InternalRequest<T>(method, uri, body, includeAuthHeader, parser, useCache, ++retryCount);
	}

	private static HttpRequestMessage PrepareRequest(Method method, string basePath, string uri, object body = null)
	{
		var address = uri.Contains("://") ? uri : $"{basePath}{uri}";
		var request = new HttpRequestMessage(FromMethod(method), address);

		if (body == null)
		{
			return request;
		}

		if (body is string s)
		{
			byte[] bodyBytes = Encoding.UTF8.GetBytes(s);
			request.Content = new ByteArrayContent(bodyBytes);
			request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");
		}
		else
		{
			var ss = JsonConvert.SerializeObject(body, UnitySerializationSettings.Instance);
			request.Content = new StringContent(ss, Encoding.UTF8, "application/json");
		}
		return request;
	}

	static string GetSuffixFilter(string host)
	{
		if (string.IsNullOrEmpty(host) || host.Contains("localhost"))
		{
			return ".beamable.com";
		}

		var hostLike = host.Replace("dev.api", "dev-api");
		var filter = "." + string.Join(".", hostLike
			.Split(".")
			.Skip(1));
			   
		// trim off any pathing in the host 
		int idx = filter.IndexOf('/');
		if (idx != -1)
			filter = filter.Substring(0, idx);
		return filter;
	}
	
	private static HttpClient GetClient(string host, bool includeAuthHeader, IAccessToken token, string scope)
	{
		var handler = new HttpClientHandler();
		handler.ServerCertificateCustomValidationCallback = (message, _, _, _) =>
		{
			if (message?.RequestUri == null) return false;
			
			var filter = GetSuffixFilter(host);
			var isBeamableEndpoint = message.RequestUri.Host.EndsWith(filter);
			var isContentRelated = message.RequestUri.Fragment.Contains("content/", StringComparison.InvariantCultureIgnoreCase);

			var shouldAvoidSslDueToContentInfra = isBeamableEndpoint && isContentRelated;
			if (shouldAvoidSslDueToContentInfra)
			{
				return false;
			}
			
			return true;
		};

		var client = new HttpClient(handler);

		client.DefaultRequestHeaders.Add("contentType", "application/json"); // confirm that it is required

		if (!string.IsNullOrEmpty(scope))
		{
			client.DefaultRequestHeaders.Add("X-BEAM-SCOPE", scope);
		}

		if (includeAuthHeader && !string.IsNullOrWhiteSpace(token?.Token))
		{
			client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token.Token}");
		}

		return client;
	}

	public IBeamableRequester WithAccessToken(TokenResponse tokenResponse)
	{
		throw new NotImplementedException();
	}

	public string EscapeURL(string url)
	{
		return url == null ? null : Uri.EscapeDataString(url);
	}

	public Promise<T> BeamableRequest<T>(SDKRequesterOptions<T> req)
	{
		return Request<T>(req.Method, req.uri, req.body, req.includeAuthHeader, req.parser, req.useCache);
	}

	private static HttpMethod FromMethod(Method method)
	{
		return method switch
		{
			Method.GET => HttpMethod.Get,
			Method.POST => HttpMethod.Post,
			Method.PUT => HttpMethod.Put,
			Method.DELETE => HttpMethod.Delete,
			_ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
		};
	}
}
