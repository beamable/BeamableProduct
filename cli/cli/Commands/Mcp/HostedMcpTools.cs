using cli.Commands.Mcp;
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
/// before it expires. When there is no workspace, no sign-in or no hosted server, the tools are simply missing;
/// <see cref="RetryIfMissing"/> tries again after a local tool call and tells the client its tool list changed.
/// </summary>
public class HostedMcpTools
{
	public const string Prefix = "beam_platform_";

	private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(1);

	private readonly McpToolExecutor _executor;
	private readonly SemaphoreSlim _clientLock = new(1, 1);
	private readonly SemaphoreSlim _tokenLock = new(1, 1);
	private McpClient _client;
	private McpPlatformTokenCommandResult _token;
	private DateTimeOffset _tokenExpires;
	// 1 while the last listing left the hosted tools out; 1 while a retry runs.
	private int _missing;
	private int _retrying;

	public HostedMcpTools(McpToolExecutor executor)
	{
		_executor = executor;
	}

	public async ValueTask<ListToolsResult> ListAsync(RequestContext<ListToolsRequestParams> context, CancellationToken ct)
	{
		try
		{
			var client = await GetClient(context.Server, ct);
			var tools = await client.ListToolsAsync(cancellationToken: ct);
			Volatile.Write(ref _missing, 0);
			return new ListToolsResult
			{
				Tools = tools.Select(t => Renamed(t.ProtocolTool)).ToList()
			};
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			Volatile.Write(ref _missing, 1);
			await Console.Error.WriteLineAsync($"beam mcp: hosted Beamable tools unavailable: {e.Message}");
			return new ListToolsResult { Tools = new List<Tool>() };
		}
	}

	/// <summary>
	/// After a local tool call (e.g. <c>beam login</c> or <c>beam init</c> through <c>beam_exec</c>): when the hosted
	/// tools were left out of the last listing, connects in the background and, once connected, sends
	/// <c>notifications/tools/list_changed</c> so the client lists the tools again. One retry at a time.
	/// </summary>
	public void RetryIfMissing(McpServer server)
	{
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

		try
		{
			var client = await GetClient(context.Server, ct);
			return await client.CallToolAsync(new CallToolRequestParams
			{
				Name = name.Substring(Prefix.Length),
				Arguments = context.Params.Arguments
			}, ct);
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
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

	/// <summary>One client for the server's lifetime; its requests carry a current token (<see cref="BearerHandler"/>).</summary>
	private async Task<McpClient> GetClient(McpServer server, CancellationToken ct)
	{
		await McpServerBuilder.EnsureWorkspaceFromRootsAsync(server);
		await _clientLock.WaitAsync(ct);
		try
		{
			if (_client != null)
			{
				return _client;
			}

			var token = await GetToken(ct);
			var http = new HttpClient(new BearerHandler(this) { InnerHandler = new HttpClientHandler() });
			var transport = new HttpClientTransport(new HttpClientTransportOptions
			{
				Endpoint = new Uri(token.mcpUrl),
				Name = "beamable-hosted",
				TransportMode = HttpTransportMode.StreamableHttp
			}, http, ownsHttpClient: true);
			_client = await McpClient.CreateAsync(transport, cancellationToken: ct);
			return _client;
		}
		finally
		{
			_clientLock.Release();
		}
	}

	/// <summary>The current token, swapped again from the workspace's platform token shortly before it expires.</summary>
	private async Task<McpPlatformTokenCommandResult> GetToken(CancellationToken ct)
	{
		await _tokenLock.WaitAsync(ct);
		try
		{
			if (_token == null || DateTimeOffset.UtcNow >= _tokenExpires - RenewBefore)
			{
				var output = await _executor.ExecuteAsync("mcp platform-token");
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

	/// <summary>Puts a current hosted MCP token on every request, so a long session outlives each token.</summary>
	private sealed class BearerHandler : DelegatingHandler
	{
		private readonly HostedMcpTools _owner;

		public BearerHandler(HostedMcpTools owner)
		{
			_owner = owner;
		}

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", (await _owner.GetToken(ct)).accessToken);
			return await base.SendAsync(request, ct);
		}
	}
}
