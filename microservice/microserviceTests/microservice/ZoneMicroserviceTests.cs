using System.Threading.Tasks;
using beamable.tooling.common.Microservice;
using Beamable.Common.Api;
using Beamable.Common.Dependencies;
using Beamable.Microservice.Tests.Socket;
using Beamable.Server;
using Beamable.Server.Api.Inventory;
using Beamable.Server.Api.Notifications;
using microserviceTests.microservice.Util;
using NUnit.Framework;

namespace microserviceTests.microservice
{
	/// <summary>
	/// A minimal zone-scoped service. It inherits <see cref="ZoneMicroservice"/> (not
	/// <see cref="Microservice"/>), so it has no realm SDK surface and is implicitly <c>[ZoneScoped]</c>.
	/// </summary>
	[Microservice("zone-test-service", EnableEagerContentLoading = false)]
	public class ZoneTestService : ZoneMicroservice
	{
		// NOTE(janky): client-callable is philosophically wrong for a zone service (no player/realm auth
		// context); the harness rounds-trips ClientCallable today. ServerCallable-only enforcement is future
		// work (analyzer / method scanner).
		[ClientCallable]
		public int Echo(int value) => value;
	}

	public class ZoneMicroserviceTests : CommonTest
	{
		[Test]
		public void ZoneContainer_RejectsRealmScopedService()
		{
			var builder = new ScopedDependencyBuilder(BeamServiceScope.Zone);
			// IMicroserviceInventoryApi is [RealmScoped]; registering it in a zone container must fail on Build.
			builder.AddScoped<IMicroserviceInventoryApi>(_ => null);

			var ex = Assert.Throws<ScopeValidationException>(() => builder.Build());
			StringAssert.Contains(nameof(IMicroserviceInventoryApi), ex.Message);
			StringAssert.Contains("Zone", ex.Message);
		}

		[Test]
		public void ZoneContainer_AcceptsZoneScopedService()
		{
			var builder = new ScopedDependencyBuilder(BeamServiceScope.Zone);
			// ZoneTestService inherits ZoneMicroservice's [ZoneScoped]; valid in a zone container.
			builder.AddScoped(typeof(ZoneTestService));

			Assert.DoesNotThrow(() => builder.Build());
		}

		[Test]
		public void ZoneContainer_AcceptsServerNotificationsApi()
		{
			var builder = new ScopedDependencyBuilder(BeamServiceScope.Zone);
			// Server events carry no realm-only surface, so a zone service may publish them (cid.zid).
			builder.AddScoped<IMicroserviceServerNotificationsApi, MicroserviceServerNotificationApi>(_ => null);

			Assert.DoesNotThrow(() => builder.Build());
		}

		[Test]
		public void ZoneContainer_RejectsRealmNotificationsApi_EvenAsServerNotifications()
		{
			var builder = new ScopedDependencyBuilder(BeamServiceScope.Zone);
			// The full notifications API (NotifyPlayer/NotifyGame) stays [RealmScoped], whatever it's registered as.
			builder.AddScoped<IMicroserviceServerNotificationsApi, MicroserviceNotificationApi>(_ => null);

			var ex = Assert.Throws<ScopeValidationException>(() => builder.Build());
			StringAssert.Contains(nameof(MicroserviceNotificationApi), ex.Message);
		}

		[Test]
		public void RealmContainer_RejectsZoneScopedService()
		{
			var builder = new ScopedDependencyBuilder(BeamServiceScope.Realm);
			builder.AddScoped(typeof(ZoneTestService));

			var ex = Assert.Throws<ScopeValidationException>(() => builder.Build());
			StringAssert.Contains(nameof(ZoneTestService), ex.Message);
		}

		[Test]
		public void ZoneRoot_ResolvesRequester_AndPerRequestScopeKeepsItsOwnContext()
		{
			var args = new TestArgs { ProjectName = "", Zid = "testzid" };
			var startupContext = new StartupContext
			{
				args = args,
				attributes = new DefaultMicroserviceAttributes { MicroserviceName = "zone-test-service", ServiceScope = "zone" },
				routeSources = new BeamRouteSource[0],
				logger = LoggingUtil.testLogger,
				logFactory = LoggingUtil.testFactory,
				activityProvider = new NoopActivityProvider(),
			};
			var collection = MicroserviceStartupUtil.ConfigureServices(startupContext, new BeamServiceConfig());
			// No socket here; the root registration reads startupContext.services[0], which this test has none of.
			collection.RemoveIfExists<SocketRequesterContext>();
			collection.AddSingleton(new SocketRequesterContext(() => null));
			var root = collection.Build();
			args.ServiceScope = root;

			// What an [InitializeServices] hook of a zone service does.
			var requester = root.GetService<IBeamableRequester>() as MicroserviceRequester;
			Assert.IsNotNull(requester);
			Assert.AreEqual("testcid", requester.Cid);
			Assert.AreEqual("testzid", requester.Pid);

			// The per-message scope (RouteSourceUtil) adds its own RequestContext; it must win over the root's,
			// and the fork must not log an "already existed" collision (CommonTest also fails on any error log).
			var perRequest = new MicroserviceRequestContext("testcid", "testzid", 7, 0, 0, "Echo", "post", "");
			var scope = RouteSourceUtil.ActivateInstance(typeof(IBeamableRequester), args, perRequest).provider;
			Assert.AreSame(perRequest, scope.GetService<RequestContext>());
			Assert.AreNotSame(root.GetService<RequestContext>(), scope.GetService<RequestContext>());
			Assert.IsEmpty(GetBadLogs());
		}

		/// <summary>
		/// Full websocket round-trip of a booted zone service. Marked Explicit: the DI/scope path is proven
		/// by the tests above, but the socket connect/handshake path is not yet zone-hardened (it still makes
		/// realm assumptions once the connection is established), so this crashes the host today. Kept as
		/// scaffolding for when the zone connect path is finished. Run with `--filter` explicitly.
		/// </summary>
		[Test]
		[Explicit("Zone socket connect/handshake path is not yet zone-hardened; groundwork only.")]
		[NonParallelizable]
		public async Task ZoneService_BootsInZoneScope_AndHandlesTraffic()
		{
			TestSocket testSocket = null;
			var ms = new TestSetup(new TestSocketProvider(socket =>
			{
				testSocket = socket;
				socket.AddStandardMessageHandlers()
					.AddMessageHandler(
						MessageMatcher.WithReqId(1).WithStatus(200).WithPayload<int>(n => n == 42),
						MessageResponder.NoResponse(),
						MessageFrequency.OnlyOnce()
					);
			}));

			await ms.StartZone<ZoneTestService>();

			testSocket.SendToClient(ClientRequest.ClientCallable(
				"micro_zone-test-service", nameof(ZoneTestService.Echo), 1, 1, 42));

			await ms.OnShutdown(this, null);
			Assert.IsTrue(testSocket.AllMocksCalled());
		}
	}
}
