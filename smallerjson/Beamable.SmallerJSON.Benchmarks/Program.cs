using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Reflection;
using System.Runtime.Versioning;

namespace Beamable.SmallerJSON.Benchmarks
{
	public static class Program
	{
		public static int Main(string[] args)
		{
			var library = typeof(Json).Assembly;
			Console.WriteLine($"library build: {library.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName}");
			Console.WriteLine($"library version: {library.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion}");

			if (args.Length > 0 && args[0] == "sizes")
			{
				// the size of the payloads the benchmarks use, for the notes in BASELINE.md.
				var large = Payloads.ToJson(Payloads.BuildInventory(500));
				var small = Payloads.ToJson(Payloads.BuildInventory(1).items[0]);
				Console.WriteLine($"small: {small.Length} characters, {System.Text.Encoding.UTF8.GetByteCount(small)} bytes");
				Console.WriteLine($"large: {large.Length} characters, {System.Text.Encoding.UTF8.GetByteCount(large)} bytes");
				return 0;
			}

			// The benchmarks run inside this process. The default toolchain writes a new project
			// for each benchmark and builds it, which would have to repeat the choice of library
			// build made on the command line of this project.
			//
			// "short" (pass "short" as the first argument) takes about a tenth of the time, and
			// gives numbers that are good enough to see a change of 10% or more.
			var isShort = args.Length > 0 && args[0] == "short";
			if (isShort)
			{
				args = args[1..];
			}

			var job = (isShort ? Job.ShortRun : Job.Default).WithToolchain(InProcessEmitToolchain.Instance);
			var config = ManualConfig.Create(DefaultConfig.Instance)
			                         .AddJob(job)
			                         .AddDiagnoser(MemoryDiagnoser.Default)
			                         .WithOptions(ConfigOptions.JoinSummary);

			var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
			return summaries == null ? 1 : 0;
		}
	}
}
