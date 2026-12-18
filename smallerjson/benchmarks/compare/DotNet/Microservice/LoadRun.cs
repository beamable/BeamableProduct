using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace SmallerJsonCompare.Microservice
{
	/// <summary>
	/// The replayed request under load, in one of two ways.
	///
	/// At a fixed rate: a request is started at each point of a fixed schedule, each on the thread
	/// pool as the microservice starts one for each message, and its latency is counted from the
	/// scheduled time. So when the process falls behind, for example in a collection, the requests
	/// that had to wait show it. Each request waits after each backend call, as for the network.
	///
	/// As fast as possible: one loop per processor, no waiting. This gives the highest rate.
	/// </summary>
	public static class LoadRun
	{
		private const double WarmupSeconds = 3;

		public static int Run(string file, string[] args)
		{
			var data = ServiceData.BySize(args[2]);
			int rate = int.Parse(args[3], CultureInfo.InvariantCulture);
			double seconds = double.Parse(args[4], CultureInfo.InvariantCulture);
			int delayMs = args.Length > 5 ? int.Parse(args[5], CultureInfo.InvariantCulture) : 0;

			// everything compiled and every cache filled before anything is counted.
			for (int i = 0; i < 2000; i++) ServiceRequest.Run(data);
			ServiceRequest.RunAsync(data, 1).GetAwaiter().GetResult();

			long[] latency;
			long done;
			double elapsed;
			if (rate > 0) Fixed(data, rate, WarmupSeconds, delayMs, out _, out _);
			else Fastest(data, WarmupSeconds, out _);
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();

			long bytes = GC.GetTotalAllocatedBytes(true);
			int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
			TimeSpan pause = GC.GetTotalPauseDuration();
			TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime;
			if (rate > 0)
			{
				latency = Fixed(data, rate, seconds, delayMs, out done, out elapsed);
			}
			else
			{
				latency = new long[0];
				done = Fastest(data, seconds, out elapsed);
			}

			cpu = Process.GetCurrentProcess().TotalProcessorTime - cpu;
			pause = GC.GetTotalPauseDuration() - pause;
			bytes = GC.GetTotalAllocatedBytes(true) - bytes;
			gen0 = GC.CollectionCount(0) - gen0;
			gen1 = GC.CollectionCount(1) - gen1;
			gen2 = GC.CollectionCount(2) - gen2;

			Array.Sort(latency);
			Func<double, string> at = p => latency.Length == 0
				? ""
				: (latency[Math.Min(latency.Length - 1, (int)(latency.Length * p))] * 1e6 / Stopwatch.Frequency).ToString("0.0", CultureInfo.InvariantCulture);
			Func<double, string> n = v => v.ToString("0.###", CultureInfo.InvariantCulture);

			bool fresh = !File.Exists(file);
			using (var writer = new StreamWriter(file, true))
			{
				if (fresh)
				{
					writer.WriteLine("size\ttargetRate\tdelayMs\tgc\tprocessors\trequests\tachievedRate\tp50us\tp95us\tp99us\tmaxus\t" +
					                 "bytesPerRequest\tgen0\tgen1\tgen2\tpauseMs\tcpuUsPerRequest\truntime");
				}

				writer.WriteLine(string.Join("\t", data.Size, rate, delayMs, GCSettings.IsServerGC ? "server" : "workstation",
					Environment.ProcessorCount, done, n(done / elapsed), at(0.50), at(0.95), at(0.99), at(1.0),
					n(bytes / (double)done), gen0, gen1, gen2, n(pause.TotalMilliseconds),
					n(cpu.TotalMilliseconds * 1000 / done), RuntimeInformation.FrameworkDescription));
			}

			Console.WriteLine($"{data.Size} rate={rate} delay={delayMs} done={done} achieved={done / elapsed:0} p50={at(0.5)} p99={at(0.99)} max={at(1.0)} bytes/req={bytes / done} gen0={gen0} gen1={gen1} gen2={gen2} pause={pause.TotalMilliseconds:0.0}ms");
			return 0;
		}

		private static long[] Fixed(ServiceData data, int rate, double seconds, int delayMs, out long done, out double elapsed)
		{
			int count = (int)(rate * seconds);
			var latency = new long[count];
			double ticksPerRequest = Stopwatch.Frequency / (double)rate;
			long sleepMargin = Stopwatch.Frequency / 500;
			using (var finished = new CountdownEvent(count))
			{
				var clock = Stopwatch.StartNew();
				for (int i = 0; i < count; i++)
				{
					long due = (long)(i * ticksPerRequest);
					while (true)
					{
						long left = due - clock.ElapsedTicks;
						if (left <= 0) break;
						if (left > sleepMargin) Thread.Sleep(1);
						else Thread.SpinWait(50);
					}

					int index = i;
					Task.Run(async () =>
					{
						try
						{
							if (delayMs > 0) await ServiceRequest.RunAsync(data, delayMs).ConfigureAwait(false);
							else ServiceRequest.Run(data);
						}
						finally
						{
							latency[index] = clock.ElapsedTicks - due;
							finished.Signal();
						}
					});
				}

				finished.Wait();
				elapsed = clock.Elapsed.TotalSeconds;
			}

			done = count;
			return latency;
		}

		private static long Fastest(ServiceData data, double seconds, out double elapsed)
		{
			int threads = Environment.ProcessorCount;
			long total = 0;
			var clock = Stopwatch.StartNew();
			long until = (long)(seconds * Stopwatch.Frequency);
			var workers = new List<Thread>();
			for (int t = 0; t < threads; t++)
			{
				var worker = new Thread(() =>
				{
					long mine = 0;
					while (clock.ElapsedTicks < until)
					{
						ServiceRequest.Run(data);
						mine++;
					}

					Interlocked.Add(ref total, mine);
				});
				worker.Start();
				workers.Add(worker);
			}

			foreach (var worker in workers) worker.Join();
			elapsed = clock.Elapsed.TotalSeconds;
			return total;
		}
	}
}
