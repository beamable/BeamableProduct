using Beamable.Api;
using Beamable.Api.Caches;
using Beamable.Api.Stats;
using Beamable.Common;
using Beamable.Common.Api;
using Beamable.Common.Api.Stats;
using Beamable.Common.Dependencies;
using Beamable.Platform.Tests;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TestTools;
using EmptyResponse = Beamable.Common.Api.EmptyResponse;
#pragma warning disable CS0618 // Type or member is obsolete

namespace Beamable.Tests.Runtime
{
	public class PlayerStatsSetTests : BeamContextTest
	{
		private MockPlatformRoute<EmptyResponse> _write;

		protected override void OnRegister(IDependencyBuilder builder)
		{
			base.OnRegister(builder);

			// The mock context replaces the concrete PlatformRequester used by the default registration.
			builder.RemoveIfExists<StatsService>();
			builder.AddScoped(provider => new StatsService(
				provider.GetService<IPlatformService>(),
				provider.GetService<IBeamableRequester>(),
				provider,
				UnityUserDataCache<Dictionary<string, string>>.CreateInstance,
				new OfflineCache(provider.GetService<IRuntimeConfigProvider>(), useOfflineCache: false)));
		}

		protected override void OnInit(MockBeamContext ctx)
		{
			base.OnInit(ctx);

			// Both initial and post-write refreshes need an entry for the player, even with no stats.
			var player = new BatchReadEntry { id = MockBeamContext.DEFAULT_DBID, stats = new List<StatEntry>() };
			ctx.Requester.MockRequest<BatchReadStatsResponse>(Method.GET)
			   .WithURIPrefix("/basic/stats/client/batch")
			   .WithToken(MockBeamContext.ACCESS_TOKEN)
			   .WithResponse(new BatchReadStatsResponse { results = new List<BatchReadEntry> { player } });

			_write = ctx.Requester.MockRequest<EmptyResponse>(Method.POST)
			            .WithURIPrefix($"/object/stats/client.public.player.{MockBeamContext.DEFAULT_DBID}")
			            .WithToken(MockBeamContext.ACCESS_TOKEN);
		}

		[UnitySetUp]
		public IEnumerator InitializeStats()
		{
			TriggerContextInit();
			yield return WaitFor(() => Context.OnReady.IsCompleted, "Context initialization");
			Context.OnReady.GetResult();
			yield return WaitFor(() => Context.Stats.OnReady.IsCompleted, "Initial stats refresh");
			Context.Stats.OnReady.GetResult();
		}

		[UnityTest]
		public IEnumerator Set_FailsWithTheRequestError()
		{
			var expected = new RequesterException("", "POST", "/object/stats", 503, "{}");
			_write.WithResponse(expected);

			var error = CaptureError(Context.Stats.Set("key", "value"));
			yield return WaitFor(() => _write.Called, "Stat POST");
			yield return WaitFor(() => error.IsCompleted, "Failed Set");

			Assert.AreSame(expected, error.GetResult());
			Assert.AreEqual(1, _write.CallCount);
		}

		[UnityTest]
		public IEnumerator Set_CompletesWhenTheRequestSucceeds()
		{
			_write.WithResponse(new EmptyResponse());

			var set = Context.Stats.Set("key", "value");
			yield return WaitFor(() => set.IsCompleted, "Successful Set");

			set.GetResult();
			Assert.AreEqual(1, _write.CallCount);
		}

		[UnityTest]
		public IEnumerator Set_SecondBatchFailsBeforeFirstSucceeds()
		{
			var firstResponse = new Promise<EmptyResponse>();
			_write.WithPendingResponse(firstResponse);
			var firstError = CaptureError(Context.Stats.Set("key", "first"));
			yield return WaitFor(() => _write.CallCount == 1, "First POST");

			var secondResponse = new Promise<EmptyResponse>();
			_write.WithPendingResponse(secondResponse);
			var secondError = CaptureError(Context.Stats.Set("key", "second"));
			yield return WaitFor(() => _write.CallCount == 2, "Second POST");

			Assert.IsFalse(secondError.IsCompleted);
			var expected = new BeamableConnectionNotEstablishedException(new SDKRequesterOptions<EmptyResponse>());
			secondResponse.CompleteError(expected);
			yield return WaitFor(() => secondError.IsCompleted, "Second Set");
			Assert.AreSame(expected, secondError.GetResult());
			Assert.IsFalse(firstError.IsCompleted, "The second POST settled the first batch.");

			firstResponse.CompleteSuccess(new EmptyResponse());
			yield return WaitFor(() => firstError.IsCompleted, "First Set");
			Assert.IsNull(firstError.GetResult());
			Assert.AreEqual(2, _write.CallCount);
		}

		private static async Promise<Exception> CaptureError(Promise set)
		{
			try
			{
				await set;
				return null;
			}
			catch (Exception error)
			{
				return error;
			}
		}

		private static IEnumerator WaitFor(Func<bool> done, string operation)
		{
			var deadline = Time.realtimeSinceStartup + 5f;
			while (!done())
			{
				if (Time.realtimeSinceStartup >= deadline) Assert.Fail($"{operation} timed out.");
				yield return null;
			}
		}
	}
}
