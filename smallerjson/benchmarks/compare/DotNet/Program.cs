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
using SmallerJsonCompare.Microservice;

namespace SmallerJsonCompare
{
	public class Compare
	{
		private Dictionary<string, Func<object>> _run;

		/// <summary>when set, only the scenarios whose name starts with this are run</summary>
		public static string Only = Environment.GetEnvironmentVariable("COMPARE_ONLY");

		public static List<Scenario> All()
		{
			var all = Scenarios.Build();
			all.AddRange(ServiceScenarios.Build());
			return all;
		}

		public static IEnumerable<string> Names() => All()
			.Where(s => s.Unsupported == null && (string.IsNullOrEmpty(Only) || s.Name.StartsWith(Only)))
			.Select(s => s.Name);

		[ParamsSource(nameof(Names))]
		public string Scenario;

		private Func<object> _current;

		[GlobalSetup]
		public void Setup()
		{
			_run = All().ToDictionary(s => s.Name, s => s.Run);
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
			// <tsv file> load <size> <rate, 0 for as fast as possible> <seconds> <backend delay ms>
			if (args.Length > 1 && args[1] == "load") return LoadRun.Run(output, args);

			Directory.CreateDirectory(output);
			var all = Compare.All();
			File.WriteAllText(Path.Combine(output, "service-fingerprint.txt"), ServiceScenarios.Fingerprint() + "\n");
			File.WriteAllLines(Path.Combine(output, "unsupported.txt"), all.Where(s => s.Unsupported != null).Select(s => s.Name + "\t" + s.Unsupported));
			File.WriteAllLines(Path.Combine(output, "scenarios.txt"), all.Select(s => s.Name + "\t" + s.What));

			if (args.Length > 1 && args[1] == "check")
			{
				foreach (var s in all) Console.WriteLine(s.Name + " " + (s.Unsupported ?? "ok"));
				Console.WriteLine(string.Join(",", Compare.Names()));
				Console.WriteLine("service fingerprint " + ServiceScenarios.Fingerprint());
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
