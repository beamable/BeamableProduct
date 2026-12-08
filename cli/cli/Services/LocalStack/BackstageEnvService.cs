using System.Diagnostics;
using System.Text.Json;

namespace cli.Services.LocalStack;

/// <summary>
/// What <c>beam local run</c> gives the Backstage step, as process variables, which SvelteKit puts ahead of the
/// checkout's <c>.env</c>. Nothing in the Backstage checkout is written.
///
/// Backstage signs in by itself on a local stack (its <c>/auth/local</c> route): it asks this stack's gateway for a
/// token with the gateway's own local key, as the checkout's git email, and only when it runs under its dev server
/// with <see cref="LocalStackKey"/> set and a loopback gateway. The key is the one BeamableAPI commits in
/// <c>appsettings.Local.json</c>, read at launch so it always matches the gateway the stack runs.
/// </summary>
public static class BackstageEnvService
{
	/// <summary>The gateway Backstage's Local environment talks to.</summary>
	public const string GatewayKey = "GATEWAY_BASE_URL";

	/// <summary>The key Backstage sends to the local gateway's <c>backstage/token</c>.</summary>
	public const string ApiKeyKey = "BACKSTAGE_API_KEY_LOCAL";

	/// <summary>Turns on Backstage's local-stack sign-in.</summary>
	public const string LocalStackKey = "BACKSTAGE_LOCAL_STACK";

	/// <summary>Who the local-stack sign-in signs in as.</summary>
	public const string EmailKey = "BACKSTAGE_LOCAL_EMAIL";

	/// <summary>The gateway's local settings file, relative to the BeamableAPI checkout.</summary>
	public static readonly string GatewaySettingsFile = Path.Combine("BeamableGateway", "appsettings.Local.json");

	/// <summary>The variables for the Backstage step. A value that can't be found is left out.</summary>
	public static Dictionary<string, string> Environment(string host, string apiKey, string email)
	{
		var env = new Dictionary<string, string> { [LocalStackKey] = "true" };
		if (!string.IsNullOrWhiteSpace(host)) env[GatewayKey] = host.TrimEnd('/');
		if (!string.IsNullOrWhiteSpace(apiKey)) env[ApiKeyKey] = apiKey;
		if (!string.IsNullOrWhiteSpace(email)) env[EmailKey] = email;
		return env;
	}

	/// <summary><c>Backstage.ApiKey</c> from the gateway's <c>appsettings.Local.json</c>, or null.</summary>
	public static string ReadApiKey(string apiDir)
	{
		if (!IsUsable(apiDir)) return null;
		var path = Path.Combine(apiDir, GatewaySettingsFile);
		if (!File.Exists(path)) return null;

		try
		{
			using var doc = JsonDocument.Parse(File.ReadAllText(path),
				new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
			return doc.RootElement.TryGetProperty("Backstage", out var backstage)
			       && backstage.ValueKind == JsonValueKind.Object
			       && backstage.TryGetProperty("ApiKey", out var key)
			       && key.ValueKind == JsonValueKind.String
			       && !string.IsNullOrWhiteSpace(key.GetString())
				? key.GetString()
				: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <summary><c>git config user.email</c> in the Backstage checkout, or null.</summary>
	public static string ReadGitEmail(string backstageDir)
	{
		if (!IsUsable(backstageDir)) return null;
		try
		{
			var psi = new ProcessStartInfo("git", "config user.email")
			{
				WorkingDirectory = backstageDir,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true
			};
			using var process = Process.Start(psi);
			if (process == null) return null;
			var output = process.StandardOutput.ReadToEnd().Trim();
			if (!process.WaitForExit(5000)) return null;
			return process.ExitCode == 0 && output.Length > 0 ? output : null;
		}
		catch
		{
			return null; // no git on PATH
		}
	}

	/// <summary>A folder that is set, isn't an <c>&lt;EDIT: ...&gt;</c> placeholder, and exists.</summary>
	public static bool IsUsable(string dir) =>
		!string.IsNullOrWhiteSpace(dir)
		&& !dir.Contains(LocalStackConfigIO.EditPlaceholder, StringComparison.Ordinal)
		&& Directory.Exists(dir);
}
