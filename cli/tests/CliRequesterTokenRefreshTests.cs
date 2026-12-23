using Beamable.Common.Api;
using Beamable.Common.Api.Auth;
using cli;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace tests;

/// <summary>
/// Zone commands pin the requester to a <c>{cid}.{zid}</c> scope. The gateway answers 403 to a zone request
/// without a zone role, which a token refresh never has because it carries no Authorization header.
/// </summary>
public class CliRequesterTokenRefreshTests
{
	private const string RealmScope = "1.DE_2";
	private const string ZoneScope = "1.ZO_3";
	private const string ResourceUri = "/api/beamo/manifests/current";
	private const string TokenUri = "/basic/auth/token";

	private HttpListener _gateway;
	private int _resourceStatus;
	private ConcurrentQueue<(string path, string scope, string auth)> _received;
	private CliRequester _requester;

	[SetUp]
	public void Setup()
	{
		var probe = new TcpListener(IPAddress.Loopback, 0);
		probe.Start();
		var host = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}";
		probe.Stop();

		_received = new ConcurrentQueue<(string, string, string)>();
		_gateway = new HttpListener();
		_gateway.Prefixes.Add(host + "/");
		_gateway.Start();
		_ = Serve(_gateway);
		_requester = new CliRequester(new ExpiredLogin(host));
	}

	[TearDown]
	public void TearDown() => _gateway.Close();

	[Test]
	public void NotFound_WithAnExpiredToken_ReachesTheCallerWithoutARefresh()
	{
		_resourceStatus = 404;
		using var _ = _requester.WithBeamScope(ZoneScope);

		var error = Assert.ThrowsAsync<RequesterException>(async () => await GetResource());

		Assert.That(error.Status, Is.EqualTo(404));
		Assert.That(_received.Select(r => r.path), Is.EqualTo(new[] { ResourceUri }));
	}

	[TestCase(401)]
	[TestCase(403)]
	public async Task Refresh_DuringAZoneCommand_GoesToTheRealmAndTheRetryToTheZone(int status)
	{
		_resourceStatus = status;
		using var _ = _requester.WithBeamScope(ZoneScope);

		await GetResource();

		Assert.That(_received, Is.EqualTo(new[]
		{
			(ResourceUri, ZoneScope, "Bearer old"),
			(TokenUri, RealmScope, null),
			(ResourceUri, ZoneScope, "Bearer new"),
		}));
	}

	private async Task GetResource() => await _requester.Request<string>(Method.GET, ResourceUri);

	private async Task Serve(HttpListener gateway)
	{
		while (gateway.IsListening)
		{
			HttpListenerContext context;
			try { context = await gateway.GetContextAsync(); }
			catch (Exception) when (!gateway.IsListening) { return; }

			var request = context.Request;
			var (path, scope, auth) = (request.Url!.AbsolutePath, request.Headers["X-BEAM-SCOPE"], request.Headers["Authorization"]);
			_received.Enqueue((path, scope, auth));

			var (status, body) = path == TokenUri
				? scope == ZoneScope && auth == null
					? (403, "{\"status\":403,\"error\":\"UnauthorizedError\"}")
					: (200, "{\"access_token\":\"new\",\"refresh_token\":\"refresh\",\"token_type\":\"token\",\"expires_in\":60000}")
				: auth == "Bearer new"
					? (200, "{}")
					: (_resourceStatus, "{\"error\":\"Refused\"}");
			context.Response.StatusCode = status;
			context.Response.Close(Encoding.UTF8.GetBytes(body), willBlock: false);
		}
	}

	private class ExpiredLogin : IRequesterInfo
	{
		public IAccessToken Token { get; private set; } =
			new CliToken("old", "refresh", "1", "DE_2") { ExpiresAt = DateTime.Now.AddMinutes(-1) };
		public string Host { get; }
		public bool IsDryRun => false;

		public ExpiredLogin(string host) => Host = host;
		public void SetToken(TokenResponse tokenResponse) => Token = new CliToken(tokenResponse, "1", "DE_2");
		public void SaveCurrentTokenToFile() { }
	}
}
