using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SmallerJsonCompare
{
	public class Compare
	{
		private Dictionary<string, Func<object>> _run;

		public static IEnumerable<string> Names() => Scenarios.Build().Where(s => s.Unsupported == null).Select(s => s.Name);

		[ParamsSource(nameof(Names))]
		public string Scenario;

		private Func<object> _current;

		[GlobalSetup]
		public void Setup()
		{
			_run = Scenarios.Build().ToDictionary(s => s.Name, s => s.Run);
			_current = _run[Scenario];
		}

		[Benchmark]
		public object Run() => _current();
	}

	public static class Program
	{
		public static int Main(string[] args)
		{
			string output = args.Length > 0 ? args[0] : "results";
			Directory.CreateDirectory(output);
			var all = Scenarios.Build();
			File.WriteAllLines(Path.Combine(output, "unsupported.txt"), all.Where(s => s.Unsupported != null).Select(s => s.Name + "\t" + s.Unsupported));
			File.WriteAllLines(Path.Combine(output, "scenarios.txt"), all.Select(s => s.Name + "\t" + s.What));

			if (args.Length > 1 && args[1] == "check")
			{
				foreach (var s in Scenarios.Build()) Console.WriteLine(s.Name + " " + (s.Unsupported ?? "ok"));
				Console.WriteLine(string.Join(",", Compare.Names()));
				return 0;
			}

			var job = Job.Default
				.WithToolchain(InProcessEmitToolchain.Instance)
				.WithWarmupCount(6)
				.WithIterationCount(12)
				.WithLaunchCount(1);
			var config = ManualConfig.CreateEmpty()
				.AddJob(job)
				.AddDiagnoser(MemoryDiagnoser.Default)
				.AddColumnProvider(DefaultColumnProviders.Instance)
				.AddLogger(ConsoleLogger.Default)
				.AddExporter(BenchmarkDotNet.Exporters.Json.JsonExporter.Full)
				.WithArtifactsPath(output);
			BenchmarkRunner.Run<Compare>(config);
			return 0;
		}
	}
}
