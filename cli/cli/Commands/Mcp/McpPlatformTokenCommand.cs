using Beamable.Common.Api.Auth;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace cli.Mcp;

public class McpPlatformTokenCommandArgs : CommandArgs { }

[Serializable]
public class McpPlatformTokenCommandResult
{
	public string mcpUrl;
	public string accessToken;
	public long expiresIn;
	public string scope;
}

/// <summary>
/// Exchanges the workspace's platform access token for an access token to Beamable's hosted MCP server
/// (RFC 8693 token exchange as the public <c>beam-cli</c> client, no secret), so <c>beam mcp serve</c> can
/// forward the hosted tools for the signed-in user.
/// </summary>
public class McpPlatformTokenCommand
	: AtomicCommand<McpPlatformTokenCommandArgs, McpPlatformTokenCommandResult>
	, ISkipManifest
{
	public const string ClientId = "beam-cli";
	public const string Scopes = "beamable.read beamable.write";

	private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

	public override bool IsForInternalUse => true;

	public McpPlatformTokenCommand() : base("platform-token", "Get an access token for Beamable's hosted MCP server")
	{
	}

	public override void Configure() { }

	public override async Task<McpPlatformTokenCommandResult> GetResult(McpPlatformTokenCommandArgs args)
	{
		var host = args.AppContext.Host.TrimEnd('/');
		var mcpUrl = $"{host}/mcp";

		var response = await Exchange(args, host, mcpUrl);
		if (response.Value<string>("error") == "invalid_grant" && !string.IsNullOrEmpty(args.AppContext.Token.RefreshToken))
		{
			// The platform token expired: refresh it as CliRequester does on a 401, then exchange again.
			var refreshed = await new AuthApi(args.Requester).LoginRefreshToken(args.AppContext.Token.RefreshToken);
			args.AppContext.SetToken(refreshed);
			args.AppContext.SaveCurrentTokenToFile();
			response = await Exchange(args, host, mcpUrl);
		}

		var accessToken = response.Value<string>("access_token");
		if (string.IsNullOrEmpty(accessToken))
		{
			throw new CliException(
				$"Could not get a token for the hosted MCP server at {mcpUrl}: {response.Value<string>("error")} {response.Value<string>("error_description")}".Trim());
		}

		return new McpPlatformTokenCommandResult
		{
			mcpUrl = mcpUrl,
			accessToken = accessToken,
			expiresIn = response.Value<long>("expires_in"),
			scope = response.Value<string>("scope")
		};
	}

	private static async Task<JObject> Exchange(McpPlatformTokenCommandArgs args, string host, string mcpUrl)
	{
		var request = new HttpRequestMessage(HttpMethod.Post, $"{host}/api/oauth/token")
		{
			Content = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["grant_type"] = "urn:ietf:params:oauth:grant-type:token-exchange",
				["client_id"] = ClientId,
				["subject_token"] = args.AppContext.Token.Token,
				["subject_token_type"] = "urn:ietf:params:oauth:token-type:access_token",
				["resource"] = mcpUrl,
				["scope"] = Scopes
			})
		};
		// A legacy (GUID) access token is looked up in this realm.
		var cid = args.AppContext.Cid;
		var pid = args.AppContext.Pid;
		request.Headers.Add("X-BEAM-SCOPE", string.IsNullOrEmpty(pid) ? cid : $"{cid}.{pid}");

		using var response = await Http.SendAsync(request);
		var body = await response.Content.ReadAsStringAsync();
		try
		{
			return JObject.Parse(body);
		}
		catch (JsonException)
		{
			return new JObject { ["error"] = $"HTTP {(int)response.StatusCode}" };
		}
	}
}
