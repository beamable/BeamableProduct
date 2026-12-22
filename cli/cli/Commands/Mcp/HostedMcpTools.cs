using cli.Commands.Mcp;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Net.Http.Headers;

namespace cli.Mcp;

/// <summary>
/// Mirrors the tools of Beamable's hosted MCP server (knowledge, guides, SDK code search, platform operations)
/// as <c>beam_platform_*</c> tools of the local server, called as the workspace's signed-in user.
/// The hosted server is reached with a token from <see cref="McpPlatformTokenCommand"/>, swapped again shortly
/// before it expires, and after every <c>beam_exec</c> (<see cref="AfterCommand"/>), which may have signed in as someone
/// else or changed the host. When there is no workspace, no sign-in or no hosted server, the tools are simply missing;
/// <see cref="AfterCommand"/> tries again and tells the client its tool list changed.
/// </summary>
public class HostedMcpTools
{
	public const string Prefix = "beam_platform_";

	private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(1);
	// How long a tool listing waits for the hosted server before answering with the local tools alone.
	private static readonly TimeSpan ListWait = TimeSpan.FromSeconds(10);
	private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

	private readonly McpToolExecutor _executor;
	private readonly SemaphoreSlim _clientLock = new(1, 1);
	private readonly SemaphoreSlim _tokenLock = new(1, 1);
	private McpClient _client;
	private string _clientUrl;
	private McpPlatformTokenCommandResult _token;
	private DateTimeOffset _tokenExpires;
	// 1 while the last listing left the hosted tools out; 1 while a retry runs; 1 once a command ran since the token.
	private int _missing;
	private int _retrying;
	private int _stale;

	public HostedMcpTools(McpToolExecutor executor)
	{
		_executor = executor;
	}

	/// <summary>
	/// The hosted tools for the client's listing, next to the local ones. Any failure, a timeout included, leaves them
	/// out rather than failing the listing; a hosted server slower than <see cref="ListWait"/> is left out too, and the
	/// client is told to list again once it answers.
	/// </summary>
	public async ValueTask<ListToolsResult> ListAsync(RequestContext<ListToolsRequestParams> context, CancellationToken ct)
	{
		// Not bound to this request, so a listing that outlasts ListWait can finish in the background.
		var listing = ListHosted(context.Server);
		try
		{
			var tools = await listing.WaitAsync(ListWait, ct);
			Volatile.Write(ref _missing, 0);
			return new ListToolsResult { Tools = tools };
		}
		catch (Exception e) when (!ct.IsCancellationRequested)
		{
			Volatile.Write(ref _missing, 1);
			await Console.Error.WriteLineAsync($"beam mcp: hosted Beamable tools unavailable: {e.Message}");
			if (e is TimeoutException)
			{
				_ = NotifyWhenListed(listing, context.Server);
			}

			return new ListToolsResult { Tools = new List<Tool>() };
		}
	}

	private async Task<List<Tool>> ListHosted(McpServer server)
	{
		var client = await GetClient(server, CancellationToken.None);
		try
		{
			var tools = await client.ListToolsAsync();
			return tools.Select(t => Renamed(t.ProtocolTool)).ToList();
		}
		catch (Exception e) when (e is not McpException)
		{
			await Forget(client);
			throw;
		}
	}

	private async Task NotifyWhenListed(Task listing, McpServer server)
	{
		try
		{
			await listing;
			Volatile.Write(ref _missing, 0);
			await server.SendNotificationAsync(NotificationMethods.ToolListChangedNotification);
		}
		catch (Exception)
		{
			// Already reported as unavailable; AfterCommand tries again.
		}
	}

	/// <summary>
	/// After a <c>beam_exec</c> (e.g. <c>beam login</c>, <c>beam logout</c> or <c>beam init</c>): the next hosted call
	/// exchanges a new token, so it runs as the workspace's current user on its current host. When the hosted tools
	/// were left out of the last listing, connects in the background and, once connected, sends
	/// <c>notifications/tools/list_changed</c> so the client lists the tools again. One retry at a time.
	/// </summary>
	public void AfterCommand(McpServer server)
	{
		Volatile.Write(ref _stale, 1);
		if (Volatile.Read(ref _missing) == 0 || Interlocked.Exchange(ref _retrying, 1) == 1)
		{
			return;
		}

		_ = Task.Run(async () =>
		{
			try
			{
				await GetClient(server, CancellationToken.None);
				Volatile.Write(ref _missing, 0);
				await server.SendNotificationAsync(NotificationMethods.ToolListChangedNotification);
			}
			catch (Exception e)
			{
				await Console.Error.WriteLineAsync($"beam mcp: hosted Beamable tools still unavailable: {e.Message}");
			}
			finally
			{
				Volatile.Write(ref _retrying, 0);
			}
		});
	}

	public async ValueTask<CallToolResult> CallAsync(RequestContext<CallToolRequestParams> context, CancellationToken ct)
	{
		var name = context.Params?.Name ?? "";
		if (!name.StartsWith(Prefix, StringComparison.Ordinal))
		{
			return Error($"Unknown tool '{name}'.");
		}

		McpClient client = null;
		try
		{
			client = await GetClient(context.Server, ct);
			return await client.CallToolAsync(new CallToolRequestParams
			{
				Name = name.Substring(Prefix.Length),
				Arguments = context.Params.Arguments
			}, ct);
		}
		catch (McpException e)
		{
			return Error($"The hosted Beamable MCP server refused the call: {e.Message}");
		}
		catch (Exception e) when (!ct.IsCancellationRequested)
		{
			// A timeout too: only the client's own cancellation is passed on.
			if (client != null)
			{
				await Forget(client);
			}

			return Error($"The hosted Beamable MCP server could not be reached: {e.Message}");
		}
	}

	private static Tool Renamed(Tool tool) => new()
	{
		Name = Prefix + tool.Name,
		Title = tool.Title,
		Description = tool.Description,
		InputSchema = tool.InputSchema,
		OutputSchema = tool.OutputSchema,
		Annotations = tool.Annotations
	};

	private static CallToolResult Error(string message) => new()
	{
		IsError = true,
		Content = new List<ContentBlock> { new TextContentBlock { Text = message } }
	};

	/// <summary>
	/// One client per hosted server; its requests carry a current token (<see cref="BearerHandler"/>). When the token
	/// names another server (the workspace's host changed), the client is replaced.
	/// </summary>
	private async Task<McpClient> GetClient(McpServer server, CancellationToken ct)
	{
		await McpServerBuilder.EnsureWorkspaceFromRootsAsync(server);
		await _clientLock.WaitAsync(ct);
		try
		{
			var token = await GetToken(ct);
			if (_client != null && _clientUrl == token.mcpUrl)
			{
				return _client;
			}

			if (_client != null)
			{
				await _client.DisposeAsync();
				_client = null;
			}

			var http = new HttpClient(new BearerHandler(this)
			{
				InnerHandler = new SocketsHttpHandler { ConnectTimeout = ConnectTimeout }
			});
			var transport = new HttpClientTransport(new HttpClientTransportOptions
			{
				Endpoint = new Uri(token.mcpUrl),
				Name = "beamable-hosted",
				TransportMode = HttpTransportMode.StreamableHttp
			}, http, ownsHttpClient: true);
			_client = await McpClient.CreateAsync(transport, cancellationToken: ct);
			_clientUrl = token.mcpUrl;
			return _client;
		}
		finally
		{
			_clientLock.Release();
		}
	}

	/// <summary>Drops a client whose request failed, so the next call connects afresh.</summary>
	private async Task Forget(McpClient failed)
	{
		await _clientLock.WaitAsync();
		try
		{
			if (_client != failed)
			{
				return;
			}

			_client = null;
			_clientUrl = null;
			await failed.DisposeAsync();
		}
		catch (Exception)
		{
			// Disposing a broken connection may fail too; it is dropped either way.
		}
		finally
		{
			_clientLock.Release();
		}
	}

	/// <summary>
	/// The current token, swapped again from the workspace's platform token shortly before it expires or after a
	/// command. <c>--no-redirect</c>: a workspace pinned to another CLI version would otherwise forward the process's
	/// own command line (<c>mcp serve</c>) instead of this one.
	/// </summary>
	private async Task<McpPlatformTokenCommandResult> GetToken(CancellationToken ct)
	{
		await _tokenLock.WaitAsync(ct);
		try
		{
			if (Interlocked.Exchange(ref _stale, 0) == 1 || _token == null
			    || DateTimeOffset.UtcNow >= _tokenExpires - RenewBefore)
			{
				// Dropped first, so a failed exchange (e.g. after a sign-out) never leaves the previous user's token.
				_token = null;
				var output = await _executor.ExecuteAsync("mcp platform-token --no-redirect");
				_token = ParseToken(output);
				_tokenExpires = DateTimeOffset.UtcNow.AddSeconds(_token.expiresIn);
			}

			return _token;
		}
		finally
		{
			_tokenLock.Release();
		}
	}

	/// <summary>The command's result from the executor's output: one JSON line per report, the result on <c>stream</c>.</summary>
	private static McpPlatformTokenCommandResult ParseToken(string output)
	{
		string error = null;
		foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			JObject json;
			try
			{
				json = JObject.Parse(line);
			}
			catch (JsonException)
			{
				continue;
			}

			if (json.Value<string>("type") == "stream" && json["data"] is JObject data)
			{
				var token = data.ToObject<McpPlatformTokenCommandResult>();
				if (!string.IsNullOrEmpty(token?.accessToken))
				{
					return token;
				}
			}

			error ??= json["error"]?.ToString() ?? json["data"]?["message"]?.ToString();
		}

		throw new InvalidOperationException(error ?? "no token for the hosted MCP server");
	}

	/// <summary>
	/// Puts a current hosted MCP token on every request, so a long session outlives each token. A token is only sent
	/// to the server it was issued for: after a host change, a request still bound for the old one fails instead.
	/// </summary>
	private sealed class BearerHandler : DelegatingHandler
	{
		private readonly HostedMcpTools _owner;

		public BearerHandler(HostedMcpTools owner)
		{
			_owner = owner;
		}

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			var token = await _owner.GetToken(ct);
			if (request.RequestUri == null
			    || Uri.Compare(request.RequestUri, new Uri(token.mcpUrl), UriComponents.SchemeAndServer,
				    UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0)
			{
				throw new InvalidOperationException("The workspace's Beamable host changed; call the tool again.");
			}

			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.accessToken);
			return await base.SendAsync(request, ct);
		}
	}
}
