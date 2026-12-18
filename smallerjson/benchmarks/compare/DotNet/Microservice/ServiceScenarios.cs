using Beamable.Serialization;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SmallerJsonCompare.Microservice
{
	/// <summary>
	/// The scenarios of the replayed microservice request. Only in the .NET harness: Unity has
	/// neither Newtonsoft nor System.Text.Json, and a game does not serve requests.
	/// </summary>
	public static class ServiceScenarios
	{
		/// <summary>
		/// A short hash of everything one request sends (three calls to the backend and the response)
		/// for each size. It must be the same for every version of the library.
		/// </summary>
		public static string Fingerprint()
		{
			var text = new StringBuilder();
			foreach (var data in new[] { ServiceData.Typical(), ServiceData.Heavy() })
			{
				ServiceRequest.Sent = new List<string>();
				byte[] response = ServiceRequest.Run(data);
				foreach (string message in ServiceRequest.Sent) text.Append(message).Append('\n');
				text.Append(Encoding.UTF8.GetString(response)).Append('\n');
				text.Append(data.InventoryBody).Append('\n');
				ServiceRequest.Sent = null;
			}

			using (var sha = SHA256.Create())
			{
				byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
				return BitConverter.ToString(hash, 0, 8).Replace("-", "").ToLowerInvariant() + " (" + text.Length + " chars)";
			}
		}

		// names stay at 20 characters or less: BenchmarkDotNet shortens longer ones in its result file.
		public static List<Scenario> Build()
		{
			var typical = ServiceData.Typical();
			var heavy = ServiceData.Heavy();
			var list = new List<Scenario>();
			Action<string, string, Func<object>, Func<object, bool>> add = (name, what, run, check) =>
			{
				var scenario = new Scenario { Name = name, What = what, Run = run };
				try
				{
					if (!check(run())) scenario.Unsupported = "gives a wrong result";
				}
				catch (Exception e)
				{
					scenario.Unsupported = "throws " + e.GetType().Name + ": " + e.Message;
				}

				list.Add(scenario);
			};

			foreach (var data in new[] { typical, heavy })
			{
				var d = data;
				string sizes = d.ItemCount + " items, inventory reply " + (d.InventoryReply.Length / 1024.0).ToString("0.0") + " KB";
				add("Svc_Request_" + d.Size, "the whole request: call in, three backend calls, response (" + sizes + ")",
					() => ServiceRequest.Run(d), r => ResponseIsRight(d, (byte[])r));
				add("Svc_SJOnly_" + d.Size, "only the steps of that request that SmallerJSON does",
					() => ServiceRequest.SmallerJsonSteps(d), r => SmallerJsonStepsAreRight(d, (object[])r));
			}

			var t = typical;
			add("Svc_Inbound", "the call of the client: envelope, headers, arguments",
				() => ServiceRequest.Inbound(t.Inbound),
				r => ((InboundCall)r).Reason == "daily login \"gold\" chest" && ((InboundCall)r).Request.amount == 250 &&
				     ((InboundCall)r).Request.source.kind == "login" && ((InboundCall)r).Context.From == ServiceData.PlayerId &&
				     ((InboundCall)r).Headers["X-KS-GAME-VERSION"] == "1.4.2");
			add("Svc_InventoryGet", "backend call, generated client: no body, inventory reply",
				() => ServiceRequest.GetInventory(t), r => JsonSerializable.ToJson((InventoryView)r) == t.InventoryBody);
			add("Svc_InventoryPut", "backend call, generated client: update body, small reply",
				() => ServiceRequest.PutInventory(t, t.SampleUpdate),
				r => ((InventoryUpdateResponse)r).result == "ok" && ((InventoryUpdateResponse)r).data["trxn"] == "reward-1042");
			add("Svc_Stats", "backend call, hand-written API: Newtonsoft both ways",
				() => ServiceRequest.GetStats(t),
				r => ((Dictionary<string, string>)r).Count == 31 && ((Dictionary<string, string>)r)["STAT_9"] == "[\"a\",\"b\",9]");
			add("Svc_Response", "the response of the callable",
				() => ServiceRequest.Respond(1042, t.SampleResult), r => ResponseIsRight(t, (byte[])r));
			return list;
		}

		private static bool ResponseIsRight(ServiceData data, byte[] response)
		{
			string expected = "{\"id\":1042,\"status\":200,\"body\":{\"granted\":true,\"reason\":\"daily login \\\"gold\\\" chest\"," +
			                  "\"transaction\":\"reward-1042\",\"gems\":" + (data.Gems + 250) + ",\"itemCount\":" + (data.ItemCount + 2) +
			                  ",\"logins\":\"42\",\"newItems\":[\"items.chest.gold\",\"items.ticket.raid\"]}}";
			return Encoding.UTF8.GetString(response) == expected;
		}

		private static bool SmallerJsonStepsAreRight(ServiceData data, object[] steps)
		{
			return (string)steps[0] == "daily login \"gold\" chest" &&
			       ((string)steps[1]).Contains("\"body\":{}") &&
			       JsonSerializable.ToJson((InventoryView)steps[2]) == data.InventoryBody &&
			       ((string)steps[3]).Contains("\"currencies\":{\"currency.gems\":250}") &&
			       ((InventoryUpdateResponse)steps[4]).result == "ok" &&
			       ((string)steps[5]).Contains("TOTAL_LOGINS");
		}
	}
}
