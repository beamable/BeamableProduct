using Services = Beamable.Common.Constants.Features.Services;
using Beamable.Server;
using cli;
using cli.Services;
using Moq;
using Newtonsoft.Json;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace tests.DiscoveryTests;

/// <summary>
/// Tests for <see cref="DiscoveryService.StartHostDiscoveryTask"/>, the listener behind <c>beam project ps</c>,
/// <c>beam project logs</c>, <c>beam project stop</c> and the startup cleanup in <c>generate-env</c>.
/// Services announce themselves on the loopback multicast group, and also by network broadcast when
/// <c>BEAM_DISCOVERY_BROADCAST</c> is set. The listener must accept both and report each service once.
/// </summary>
public class HostDiscoveryListenerTests
{
	private const int AnnouncementCount = 20;
	private static readonly TimeSpan WaitFor = TimeSpan.FromSeconds(3);

	private string _cid;
	private string _pid;
	private CancellationTokenSource _cts;
	private ConcurrentQueue<HostServiceEvent> _events;
	private Task _listenTask;

	[SetUp]
	public void SetUp()
	{
		// A unique realm keeps announcements from services running on the test machine out of the results.
		_cid = "test-cid-" + Guid.NewGuid().ToString("N");
		_pid = "test-pid-" + Guid.NewGuid().ToString("N");
		_cts = new CancellationTokenSource();
		_events = new ConcurrentQueue<HostServiceEvent>();

		var appContext = new Mock<IAppContext>();
		appContext.SetupGet(c => c.Cid).Returns(_cid);
		appContext.SetupGet(c => c.Pid).Returns(_pid);

		// Only the manifest is read by the host listener; the constructor would connect to Docker.
		var localSystem = (BeamoLocalSystem)RuntimeHelpers.GetUninitializedObject(typeof(BeamoLocalSystem));
		localSystem.BeamoManifest = new BeamoLocalManifest
		{
			ServiceDefinitions = new List<BeamoServiceDefinition>(),
			HttpMicroserviceLocalProtocols = new BeamoLocalProtocolMap<HttpMicroserviceLocalProtocol>(),
			EmbeddedMongoDbLocalProtocols = new BeamoLocalProtocolMap<EmbeddedMongoDbLocalProtocol>(),
		};

		var discovery = new DiscoveryService(localSystem, appContext.Object);
		_listenTask = discovery.StartHostDiscoveryTask(_cts.Token, _events);
	}

	[TearDown]
	public void TearDown()
	{
		_cts.Cancel();
		_cts.Dispose();
	}

	[Test]
	public async Task ListsService_FromMulticastAnnouncement()
	{
		var serviceName = "DiscoveryTest_" + Guid.NewGuid().ToString("N");

		await Announce(serviceName, multicast: true, broadcast: false);

		var running = await WaitForRunning(serviceName);
		Assert.That(running, Has.Count.EqualTo(1), "a service announcing on the loopback group must be listed");
	}

	[Test]
	public async Task ListsService_FromBroadcastAnnouncement()
	{
		var serviceName = "DiscoveryTest_" + Guid.NewGuid().ToString("N");

		await Announce(serviceName, multicast: false, broadcast: true);

		var running = await WaitForRunning(serviceName);
		Assert.That(running, Has.Count.EqualTo(1), "a service built on an older runtime only broadcasts and must still be listed");
	}

	[Test]
	public async Task ListsServiceOnce_WhenAnnouncedBothWays()
	{
		var serviceName = "DiscoveryTest_" + Guid.NewGuid().ToString("N");

		await Announce(serviceName, multicast: true, broadcast: true);

		var running = await WaitForRunning(serviceName);
		// Let any late duplicates drain before counting.
		await Task.Delay(Services.DISCOVERY_RECEIVE_PERIOD_MS * 10);
		running = RunningEvents(serviceName);
		Assert.That(running, Has.Count.EqualTo(1), "receiving the same announcement by multicast and broadcast must not list the service twice");
	}

	private async Task Announce(string serviceName, bool multicast, bool broadcast)
	{
		var entry = new ServiceDiscoveryEntry
		{
			// The listener drops processes that are not running on this machine, so use the test's own.
			processId = Environment.ProcessId,
			cid = _cid,
			pid = _pid,
			serviceName = serviceName,
			healthPort = 6565,
		};
		var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(entry));

		var sockets = new List<UdpClient>();
		if (multicast)
		{
			var multicastSocket = new UdpClient(AddressFamily.InterNetwork);
			multicastSocket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, System.Net.IPAddress.Loopback.GetAddressBytes());
			multicastSocket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
			multicastSocket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true);
			multicastSocket.Connect(new System.Net.IPEndPoint(System.Net.IPAddress.Parse(Services.DISCOVERY_MULTICAST_ADDRESS), Services.DISCOVERY_PORT));
			sockets.Add(multicastSocket);
		}

		if (broadcast)
		{
			var broadcastSocket = new UdpClient();
			broadcastSocket.Connect(new System.Net.IPEndPoint(System.Net.IPAddress.Broadcast, Services.DISCOVERY_PORT));
			sockets.Add(broadcastSocket);
		}

		try
		{
			for (var i = 0; i < AnnouncementCount; i++)
			{
				foreach (var socket in sockets)
				{
					await socket.SendAsync(bytes, bytes.Length);
				}
				await Task.Delay(Services.DISCOVERY_BROADCAST_PERIOD_MS);
			}
		}
		finally
		{
			foreach (var socket in sockets)
			{
				socket.Dispose();
			}
		}
	}

	private async Task<List<HostServiceEvent>> WaitForRunning(string serviceName)
	{
		var deadline = DateTime.UtcNow + WaitFor;
		while (DateTime.UtcNow < deadline)
		{
			var running = RunningEvents(serviceName);
			if (running.Count > 0)
			{
				return running;
			}
			await Task.Delay(20);
		}
		if (_listenTask.IsFaulted)
		{
			Assert.Fail("host discovery listener failed: " + _listenTask.Exception);
		}
		return RunningEvents(serviceName);
	}

	private List<HostServiceEvent> RunningEvents(string serviceName)
	{
		return _events
			.Where(e => e.type == ServiceEventType.Running && e.descriptor.service == serviceName)
			.ToList();
	}
}
