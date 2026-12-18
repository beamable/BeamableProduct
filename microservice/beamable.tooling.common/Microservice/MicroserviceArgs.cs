using Beamable.Common;
using Beamable.Common.Content;
using Beamable.Common.Dependencies;
using Beamable.Common.Util;
using Beamable.Server.Common;
using System;
using System.IO;
using System.Linq;

namespace Beamable.Server
{
	
	public class MicroserviceArgs : IMicroserviceArgs
	{
		public IDependencyProviderScope ServiceScope { get; set; }

		public int HealthPort { get; set; }
		public string CustomerID { get; set; }
		public string ProjectName { get; set; }
		public string Zid { get; set; }
		public string Secret { get; set; }
		public string Host { get; set; }
		public string NamePrefix { get; set; }
		public string SdkVersionBaseBuild { get; set; }
		public string SdkVersionExecution { get; set; }
		public bool WatchToken { get; set; }
		public bool DisableCustomInitializationHooks { get; set; }
		public string LogLevel { get; set; }
		public string OapiGenLogLevel { get; set; }
		public bool DisableLogTruncate { get; set; }
		public int LogTruncateLimit { get; set; }
		public int LogMaxCollectionSize { get; set; }
		public int LogMaxDepth { get; set; }
		public int LogDestructureMaxLength { get; set; }
		public bool RateLimitWebsocket { get; set; }
		public int RateLimitWebsocketTokens { get; set; }
		public int RateLimitWebsocketPeriodSeconds { get; set; }
		public int RateLimitWebsocketTokensPerPeriod { get; set; }
		public int RateLimitWebsocketMaxQueueSize { get; set; }
		public double RateLimitCPUMultiplierLow { get; set; }
		public double RateLimitCPUMultiplierHigh { get; set; }
		public int RateLimitCPUOffset { get; set; }
		public int ReceiveChunkSize { get; set; }
		public int SendChunkSize { get; set; }
		public int BeamInstanceCount { get; set; }
		public int RequestCancellationTimeoutSeconds { get; set; }
		public int OutboundRequestTimeoutSeconds { get; set; }
		public int SocketSendTimeoutSeconds { get; set; }
		public int SocketStallTimeoutSeconds { get; set; }
		public int WebSocketKeepAliveTimeoutSeconds { get; set; }
		public bool EnforceSocketReliability { get; set; }
		public bool DiscoveryBroadcast { get; set; }
		public LogOutputType LogOutputType { get; set; }
		public string LogOutputPath { get; set; }
		public bool EnableDangerousDeflateOptions { get; set; }
		public bool DisableOutboundWsCompression { get; set; }
		public string MetadataUrl { get; set; }
		public string RefreshToken { get; set; }
		public long AccountId { get; set; }
		public string AccountEmail { get; set; }
		public int RequireProcessId { get; set; }
		public string OtelExporterOtlpProtocol { get; set; }
		public string OtelExporterOtlpEndpoint { get; set; }
		public string OtelExporterOtlpHeaders { get; set; }
		public bool OtelExporterShouldRetry { get; set; }
		public bool UseLocalOtel { get; set; }
		public bool OtelExporterStandardEnabled { get; set; }
		public bool OtelExportAllSpans { get; set; }
		public string OtelExporterRetryMaxSize { get; set; }
		public bool AllowStartupWithoutBeamableSettings { get; set; }
		public int MaxUniqueEventBindingCount { get; set; }
		public bool SkipLocalEnv { get; set; }
		public bool SkipAliasResolve { get; set; }

		public void SetResolvedCid(string resolvedCid)
		{
			throw new NotImplementedException();
		}
	}

	public static class MicroserviceArgsExtensions
	{
		public static MicroserviceArgs Copy(this IMicroserviceArgs args, Action<MicroserviceArgs> configurator = null)
		{
			var next = new MicroserviceArgs
			{
				RefreshToken = args.RefreshToken,
				ServiceScope = args.ServiceScope,
				CustomerID = args.CustomerID,
				ProjectName = args.ProjectName,
				Zid = args.Zid,
				Secret = args.Secret,
				Host = args.Host,
				NamePrefix = args.NamePrefix,
				SdkVersionBaseBuild = args.SdkVersionBaseBuild,
				SdkVersionExecution = args.SdkVersionExecution,
				WatchToken = args.WatchToken,
				DisableCustomInitializationHooks = args.DisableCustomInitializationHooks,
				LogLevel = args.LogLevel,
				OapiGenLogLevel = args.OapiGenLogLevel,
				LogMaxDepth = args.LogMaxDepth,
				LogTruncateLimit = args.LogTruncateLimit,
				LogDestructureMaxLength = args.LogDestructureMaxLength,
				LogMaxCollectionSize = args.LogMaxCollectionSize,
				DisableLogTruncate = args.DisableLogTruncate,
				RateLimitWebsocket = args.RateLimitWebsocket,
				RateLimitWebsocketTokens = args.RateLimitWebsocketTokens,
				RateLimitWebsocketMaxQueueSize = args.RateLimitWebsocketMaxQueueSize,
				RateLimitWebsocketPeriodSeconds = args.RateLimitWebsocketPeriodSeconds,
				RateLimitWebsocketTokensPerPeriod = args.RateLimitWebsocketTokensPerPeriod,
				SendChunkSize = args.SendChunkSize,
				ReceiveChunkSize = args.ReceiveChunkSize,
				RateLimitCPUMultiplierLow = args.RateLimitCPUMultiplierLow,
				RateLimitCPUMultiplierHigh = args.RateLimitCPUMultiplierHigh,
				RateLimitCPUOffset = args.RateLimitCPUOffset,
				BeamInstanceCount = args.BeamInstanceCount,
				RequestCancellationTimeoutSeconds = args.RequestCancellationTimeoutSeconds,
				OutboundRequestTimeoutSeconds = args.OutboundRequestTimeoutSeconds,
				SocketSendTimeoutSeconds = args.SocketSendTimeoutSeconds,
				SocketStallTimeoutSeconds = args.SocketStallTimeoutSeconds,
				WebSocketKeepAliveTimeoutSeconds = args.WebSocketKeepAliveTimeoutSeconds,
				EnforceSocketReliability = args.EnforceSocketReliability,
				DiscoveryBroadcast = args.DiscoveryBroadcast,
				HealthPort = args.HealthPort,
				LogOutputType = args.LogOutputType,
				LogOutputPath = args.LogOutputPath,
				EnableDangerousDeflateOptions = args.EnableDangerousDeflateOptions,
				DisableOutboundWsCompression = args.DisableOutboundWsCompression,
				MetadataUrl = args.MetadataUrl,
				AccountId = args.AccountId,
				AccountEmail = args.AccountEmail,
				RequireProcessId = args.RequireProcessId,
				OtelExporterOtlpEndpoint = args.OtelExporterOtlpEndpoint,
				OtelExporterOtlpHeaders = args.OtelExporterOtlpHeaders,
				OtelExporterOtlpProtocol = args.OtelExporterOtlpProtocol,
				OtelExporterShouldRetry = args.OtelExporterShouldRetry,
				UseLocalOtel = args.UseLocalOtel,
				OtelExporterStandardEnabled = args.OtelExporterStandardEnabled,
				OtelExportAllSpans = args.OtelExportAllSpans,
				OtelExporterRetryMaxSize = args.OtelExporterRetryMaxSize,
				SkipLocalEnv = args.SkipLocalEnv,
				SkipAliasResolve = args.SkipAliasResolve,
				MaxUniqueEventBindingCount = args.MaxUniqueEventBindingCount,
				AllowStartupWithoutBeamableSettings = args.AllowStartupWithoutBeamableSettings,
			};
			configurator?.Invoke(next);
			return next;
		}
	}

	public class EnvironmentArgs : IMicroserviceArgs
	{
		static bool IsEnvironmentVariableTrue(string key) =>
			(Environment.GetEnvironmentVariable(key)?.ToLowerInvariant() ?? string.Empty) == "true";

		static int GetIntFromEnvironmentVariable(string key, int defaultValue)
		{
			if (!int.TryParse(Environment.GetEnvironmentVariable(key), out int val))
			{
				val = defaultValue;
			}

			return val;
		}
		
		static long GetLongFromEnvironmentVariable(string key, long defaultValue)
		{
			if (!long.TryParse(Environment.GetEnvironmentVariable(key), out long val))
			{
				val = defaultValue;
			}

			return val;
		}

		static double GetDoubleFromEnvironmentVariable(string key, double defaultValue)
		{
			if (!double.TryParse(Environment.GetEnvironmentVariable(key), out double val))
			{
				val = defaultValue;
			}

			return val;
		}

		public string RefreshToken => Environment.GetEnvironmentVariable("REFRESH_TOKEN");
		public string CustomerID => Environment.GetEnvironmentVariable("CID");
		public string ProjectName => Environment.GetEnvironmentVariable("PID");
		// A deployed zone service only gets PID (holding the zone id); ZID is set by `generate-env` for local runs.
		public string Zid
		{
			get
			{
				var zid = Environment.GetEnvironmentVariable("ZID");
				if (!string.IsNullOrEmpty(zid))
				{
					return zid;
				}

				var pid = ProjectName;
				return pid != null && pid.StartsWith("ZONE_", StringComparison.OrdinalIgnoreCase) ? pid : null;
			}
		}
		public IDependencyProviderScope ServiceScope { get; }

		private int? _freeHealthPort = null;
		public int HealthPort
		{
			get
			{
				var inDocker = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
				var defaultPort = Constants.Features.Services.HEALTH_PORT;
				if (!inDocker)
				{
					// Per-instance cache: multiple BeamServers in the same process (e.g. several portal
					// extensions hosted by one `beam project run`) must each bind a distinct port, or
					// EmbedIO throws "Prefix already in use".
					_freeHealthPort ??= PortUtil.FreeTcpPort();
					defaultPort = _freeHealthPort.Value;
				}
				return GetIntFromEnvironmentVariable("HEALTH_PORT", defaultPort);
			}
		}

		public long AccountId => GetLongFromEnvironmentVariable("USER_ACCOUNT_ID", 0);
		public string AccountEmail => Environment.GetEnvironmentVariable("USER_EMAIL");

		public int RequireProcessId =>
			GetIntFromEnvironmentVariable(Beamable.Common.Constants.EnvironmentVariables.BEAM_REQUIRE_PROCESS_ID, 0);


		/// <summary>
		/// Sets the protocol in which the Otlp exporter will try sending telemetry data
		/// </summary>
		public string OtelExporterOtlpProtocol => Environment.GetEnvironmentVariable("BEAM_OTEL_EXPORTER_OTLP_PROTOCOL");

		/// <summary>
		/// Sets the endpoint in which the Otlp exporter will try sending telemetry data.
		/// In case the protocol is Http, then it should look like this: http://127.0.0.1:4348
		/// In case the protocol is Grpc, then it should look like this: 127.0.0.1:4348
		/// </summary>
		public string OtelExporterOtlpEndpoint => Environment.GetEnvironmentVariable("BEAM_OTEL_EXPORTER_OTLP_ENDPOINT");

		public bool OtelExporterShouldRetry =>
			string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BEAM_DISABLE_RETRY_OTEL"));

		public bool OtelExporterStandardEnabled => (this.InDocker() || UseLocalOtel) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BEAM_DISABLE_STANDARD_OTEL"));

		public string OtelExporterRetryMaxSize => Environment.GetEnvironmentVariable("BEAM_OTEL_RETRY_MAX_SIZE");
		public bool AllowStartupWithoutBeamableSettings => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BEAM_ALLOW_STARTUP_WITHOUT_ATTRIBUTES_RESOURCE"));

		public int MaxUniqueEventBindingCount =>
			GetIntFromEnvironmentVariable("BEAMABLE_MAX_UNIQUE_EVENT_BINDING_COUNT", 100);

		public string OtelExporterOtlpHeaders => Environment.GetEnvironmentVariable("BEAM_OTEL_EXPORTER_OTLP_HEADERS");
		public void SetResolvedCid(string resolvedCid)
		{
			//CustomerID = resolvedCid;
		}

		public string Host => Environment.GetEnvironmentVariable("HOST");
		public string Secret => Environment.GetEnvironmentVariable("SECRET");
		public string NamePrefix => Environment.GetEnvironmentVariable("NAME_PREFIX") ?? "";
		public string SdkVersionExecution => Environment.GetEnvironmentVariable("BEAMABLE_SDK_VERSION_EXECUTION") ?? "";
		public bool WatchToken => IsEnvironmentVariableTrue("WATCH_TOKEN");

		public bool DisableCustomInitializationHooks =>
			IsEnvironmentVariableTrue("DISABLE_CUSTOM_INITIALIZATION_HOOKS");

		public int RequestCancellationTimeoutSeconds => GetIntFromEnvironmentVariable("REQUEST_TIMEOUT_SECONDS", 10);

		public int OutboundRequestTimeoutSeconds => GetSecondsFromEnvironmentVariable("BEAM_OUTBOUND_REQUEST_TIMEOUT_SECONDS", 30);
		public int SocketSendTimeoutSeconds => GetSecondsFromEnvironmentVariable("WS_SEND_TIMEOUT_SECONDS", 30);
		public int SocketStallTimeoutSeconds => GetSecondsFromEnvironmentVariable("WS_STALL_TIMEOUT_SECONDS", 60);
		public int WebSocketKeepAliveTimeoutSeconds => GetSecondsFromEnvironmentVariable("WS_KEEPALIVE_TIMEOUT_SECONDS", 0);
		public bool EnforceSocketReliability => IsEnvironmentVariableTrue("BEAM_SOCKET_RELIABILITY_ENFORCE");
		public bool DiscoveryBroadcast => IsEnvironmentVariableTrue(Constants.Features.Services.ENV_DISCOVERY_BROADCAST);

		/// <summary>
		/// A duration in whole seconds, where 0 turns the feature off. Values that don't parse, or are negative, fall back
		/// to the default; values above an hour are capped at an hour.
		/// </summary>
		static int GetSecondsFromEnvironmentVariable(string key, int defaultValue)
		{
			var val = GetIntFromEnvironmentVariable(key, defaultValue);
			if (val < 0) return defaultValue;
			return Math.Min(val, 3600);
		}

		public LogOutputType LogOutputType
		{
			get
			{
				var hasFilePath = !string.IsNullOrEmpty(LogOutputPath);
				

				var arg = Environment.GetEnvironmentVariable("LOG_TYPE")?.ToLowerInvariant();
				if (arg == null && hasFilePath)
				{
					return LogOutputType.FILE;
				}
				if (hasFilePath && !arg.Contains("file"))
				{
					arg += "+file";
				}
				
				switch (arg)
				{
					case "structured":
						return LogOutputType.STRUCTURED;
					case "unstructured":
						return LogOutputType.UNSTRUCTURED;
					case "file":
						return LogOutputType.FILE;
					
					case "structured+file":
					case "file+structured":
						return LogOutputType.STRUCTURED_AND_FILE;
					default:
						return LogOutputType.DEFAULT;
				}
			}
		}

		public string LogOutputPath => Environment.GetEnvironmentVariable("LOG_PATH");
		public string LogLevel => Environment.GetEnvironmentVariable("LOG_LEVEL") ?? "info";
		public string OapiGenLogLevel => Environment.GetEnvironmentVariable("BEAM_OAPI_LOG_LEVEL") ?? "info";
		public bool DisableLogTruncate => IsEnvironmentVariableTrue("DISABLE_LOG_TRUNCATE");
		public int LogTruncateLimit => GetIntFromEnvironmentVariable("LOG_TRUNCATE_LIMIT", 1000);
		public int LogMaxCollectionSize => GetIntFromEnvironmentVariable("LOG_DESTRUCTURE_MAX_COLLECTION_SIZE", 15);
		public int LogMaxDepth => GetIntFromEnvironmentVariable("LOG_DESTRUCTURE_MAX_DEPTH", 3);

		public int LogDestructureMaxLength => GetIntFromEnvironmentVariable("LOG_DESTRUCTURE_MAX_LENGTH", 250);

		/// <summary>
		/// By default, rate limiting is on, so if you pass anything to WS_DISABLE_RATE_LIMIT, it'll disable it.
		/// </summary>
		public bool RateLimitWebsocket =>
			string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WS_DISABLE_RATE_LIMIT"));

		public int RateLimitWebsocketTokens => GetIntFromEnvironmentVariable("WS_RATE_LIMIT_TOKENS", 1000);
		public int RateLimitWebsocketPeriodSeconds => GetIntFromEnvironmentVariable("WS_RATE_LIMIT_PERIOD_SECONDS", 1);

		public int RateLimitWebsocketTokensPerPeriod =>
			GetIntFromEnvironmentVariable("WS_RATE_LIMIT_TOKENS_PER_PERIOD", 1000);

		public int BeamInstanceCount => GetIntFromEnvironmentVariable("BEAM_INSTANCE_COUNT", 10);

		public int RateLimitWebsocketMaxQueueSize =>
			GetIntFromEnvironmentVariable("WS_RATE_LIMIT_MAX_QUEUE_SIZE", 100000);

		public double RateLimitCPUMultiplierLow => GetDoubleFromEnvironmentVariable("WS_RATE_LIMIT_CPU_MULT_LOW", -.2);
		public double RateLimitCPUMultiplierHigh => GetDoubleFromEnvironmentVariable("WS_RATE_LIMIT_CPU_MULT_HIGH", .1);
		public int RateLimitCPUOffset => GetIntFromEnvironmentVariable("WS_RATE_LIMIT_CPU_OFFSET", 0);
		public int ReceiveChunkSize => GetIntFromEnvironmentVariable("WS_RECEIVE_CHUNK_SIZE", 65536);
		public int SendChunkSize => GetIntFromEnvironmentVariable("WS_SEND_CHUNK_SIZE", 65536);
		public string SdkVersionBaseBuild => BeamAssemblyVersionUtil.GetVersion<MicroserviceArgs>();

		public bool EnableDangerousDeflateOptions => IsEnvironmentVariableTrue("WS_ENABLE_DANGEROUS_DEFLATE_OPTIONS");
		public bool DisableOutboundWsCompression => IsEnvironmentVariableTrue("WS_DISABLE_OUTBOUND_COMPRESSION");
		public bool UseLocalOtel => IsEnvironmentVariableTrue("BEAM_LOCAL_OTEL");
		/// <summary>Send every span to the endpoint override, not only failed ones; for a local collector.</summary>
		public bool OtelExportAllSpans => IsEnvironmentVariableTrue("BEAM_OTEL_EXPORT_ALL_SPANS");
		public string MetadataUrl => Environment.GetEnvironmentVariable("ECS_CONTAINER_METADATA_URI_V4");
		
		public bool SkipLocalEnv => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BEAM_SKIP_LOCAL_ENV"));
		public bool SkipAliasResolve => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BEAM_SKIP_ALIAS_RESOLVE"));
	}

}
