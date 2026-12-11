using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;

namespace SmallerJsonCompare
{
	/// <summary>
	/// Runs the scenarios in a built player and writes one line for each to the file given with
	/// <c>-benchOut</c>. Without that argument it does nothing.
	/// </summary>
	public static class UnityBench
	{
		private const int Batches = 15;
		private const int WarmUpMs = 400;
		private const int BatchMs = 100;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Start()
		{
			string[] args = Environment.GetCommandLineArgs();
			string output = null;
			for (int i = 0; i < args.Length - 1; i++)
			{
				if (args[i] == "-benchOut")
				{
					output = args[i + 1];
				}
			}

			if (output == null)
			{
				return;
			}

			try
			{
				File.WriteAllText(output, Run());
			}
			catch (Exception e)
			{
				File.WriteAllText(output, "ERROR\t" + e);
			}

			Application.Quit();
		}

		public static string Run()
		{
			var sb = new StringBuilder();
			sb.Append("# unity\t").Append(Application.unityVersion).Append('\n');
			sb.Append("# platform\t").Append(Application.platform).Append('\n');
			sb.Append("# cpu\t").Append(SystemInfo.processorType).Append('\n');
			sb.Append("# runtime\t").Append(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription).Append('\n');
			sb.Append("# debug\t").Append(UnityEngine.Debug.isDebugBuild).Append('\n');
			sb.Append("# name\tmedian ns\tmin ns\tbytes (thread counter)\tbytes (heap growth)\n");

			List<Scenario> scenarios = Scenarios.Build();
			var times = new double[Batches];
			var watch = new Stopwatch();
			foreach (Scenario scenario in scenarios)
			{
				if (scenario.Unsupported != null)
				{
					sb.Append(scenario.Name).Append("\tunsupported\t").Append(scenario.Unsupported).Append('\n');
					continue;
				}

				Func<object> run = scenario.Run;

				// warm up, and find how many calls fill a batch.
				long calls = 0;
				watch.Restart();
				while (watch.ElapsedMilliseconds < WarmUpMs)
				{
					run();
					calls++;
				}

				long perBatch = Math.Max(1, calls * BatchMs / WarmUpMs);
				for (int batch = 0; batch < Batches; batch++)
				{
					GC.Collect();
					watch.Restart();
					for (long i = 0; i < perBatch; i++)
					{
						run();
					}

					watch.Stop();
					times[batch] = watch.Elapsed.TotalMilliseconds * 1000000.0 / perBatch;
				}

				Array.Sort(times);

				// allocations, two ways: the counter of the thread, and how much the heap grows
				// while the collector is off.
				GC.Collect();
				long counterBefore = GC.GetAllocatedBytesForCurrentThread();
				for (long i = 0; i < perBatch; i++)
				{
					run();
				}

				long byCounter = (GC.GetAllocatedBytesForCurrentThread() - counterBefore) / perBatch;

				long heapCalls = Math.Min(perBatch, 2000);
				GC.Collect();
				long byHeap = 0;
				try
				{
					GarbageCollector.GCMode = GarbageCollector.Mode.Disabled;
					long heapBefore = GC.GetTotalMemory(false);
					for (long i = 0; i < heapCalls; i++)
					{
						run();
					}

					byHeap = (GC.GetTotalMemory(false) - heapBefore) / heapCalls;
					GarbageCollector.GCMode = GarbageCollector.Mode.Enabled;
				}
				catch (Exception)
				{
					// a runtime that cannot switch its collector off. The counter above is then the number.
				}
				GC.Collect();

				sb.Append(scenario.Name).Append('\t')
					.Append(times[Batches / 2].ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
					.Append(times[0].ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
					.Append(byCounter).Append('\t')
					.Append(byHeap).Append('\n');
			}

			return sb.ToString();
		}
	}
}
