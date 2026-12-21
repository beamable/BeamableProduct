using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using cli.Commands.LocalStack;
using cli.Services.LocalStack;
using cli.Services.LocalWeb;
using NUnit.Framework;

namespace tests;

/// <summary>
/// Covers reading the portal's gitignored <c>.env.local</c>, which decides which backend a plain <c>npm run dev</c>
/// logs in against. Stacks don't use it: they give the portal its API host as a process variable.
///
/// The failure this guards is deliberately specific: with no <c>VITE_API_BASE</c>, the portal's <c>API_BASE</c>
/// falls back to <c>https://api.beamable.com</c>, so a portal served from localhost sends its login to
/// PRODUCTION. The local seed account does not exist there, so login fails while every local service is healthy —
/// a symptom that reads as a broken backend rather than missing config.
/// </summary>
public class LocalStackManagementEnvTests
{
	private const string Host = "http://localhost:8080";

	[Test]
	public void ReadApiBaseIgnoresCommentsAndBlankLines()
	{
		var dir = Directory.CreateTempSubdirectory("beam-portal-env");
		try
		{
			File.WriteAllText(Path.Combine(dir.FullName, PortalEnvService.EnvFileName),
				$"# {PortalEnvService.ApiBaseKey}=https://commented-out.example\n\n" +
				$"  {PortalEnvService.ApiBaseKey}=\"{Host}\"  \n");

			Assert.That(PortalEnvService.ReadApiBase(dir.FullName), Is.EqualTo(Host));
		}
		finally
		{
			dir.Delete(recursive: true);
		}
	}

	[Test]
	public void MissingFileOrKeyBothMeanTheProductionFallback()
	{
		var dir = Directory.CreateTempSubdirectory("beam-portal-env");
		try
		{
			Assert.That(PortalEnvService.ReadApiBase(dir.FullName), Is.Null, "no file");
			Assert.That(PortalEnvService.PointsAwayFromLocalBackend(dir.FullName, Host), Is.True);

			File.WriteAllText(Path.Combine(dir.FullName, PortalEnvService.EnvFileName), "VITE_WINGMAN_URL=x\n");
			Assert.That(PortalEnvService.ReadApiBase(dir.FullName), Is.Null, "file without the key");
			Assert.That(PortalEnvService.PointsAwayFromLocalBackend(dir.FullName, Host), Is.True);

			File.WriteAllText(Path.Combine(dir.FullName, PortalEnvService.EnvFileName),
				$"{PortalEnvService.ApiBaseKey}={Host}\n");
			Assert.That(PortalEnvService.PointsAwayFromLocalBackend(dir.FullName, Host), Is.False);
		}
		finally
		{
			dir.Delete(recursive: true);
		}
	}

	[Test]
	public void TrailingSlashDoesNotCountAsADifferentHost()
	{
		var dir = Directory.CreateTempSubdirectory("beam-portal-env");
		try
		{
			File.WriteAllText(Path.Combine(dir.FullName, PortalEnvService.EnvFileName),
				$"{PortalEnvService.ApiBaseKey}={Host}/\n");

			Assert.That(PortalEnvService.PointsAwayFromLocalBackend(dir.FullName, Host), Is.False);
		}
		finally
		{
			dir.Delete(recursive: true);
		}
	}

	[Test]
	public void PortalConfigIsASelectableStep()
	{
		Assert.That(ToolchainPins.AllStepIds, Contains.Item(ToolchainPins.PortalConfig));
	}

	[Test]
	public void OperationFinishesWhileAProcessItLeftRunningHoldsItsOutput()
	{
		// `beam local run --detach` exits and leaves the steps running, with the operation's output pipes inherited.
		var (exe, args) = OperatingSystem.IsWindows()
			? ("cmd.exe", new[] { "/c", "start /b ping -n 20 127.0.0.1 & echo done" })
			: ("/bin/sh", new[] { "-c", "sleep 20 & echo done" });
		var operation = LocalStackManagementOperation.Start("run", exe, args, null, "test");

		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!operation.finished && DateTime.UtcNow < deadline) Thread.Sleep(100);

		Assert.That(operation.finished, Is.True);
		Assert.That(operation.exitCode, Is.EqualTo(0));
	}

	[Test]
	public void CancelEndsAnOperationStillRunning()
	{
		// What Stop does to a `beam local run` that is still starting the stack.
		var (exe, args) = OperatingSystem.IsWindows()
			? ("cmd.exe", new[] { "/c", "ping -n 60 127.0.0.1" })
			: ("/bin/sh", new[] { "-c", "sleep 60" });
		var operation = LocalStackManagementOperation.Start("run", exe, args, null, "test");

		operation.Cancel();
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!operation.finished && DateTime.UtcNow < deadline) Thread.Sleep(100);

		Assert.That(operation.finished, Is.True);
		Assert.That(operation.exitCode, Is.Not.EqualTo(0));
	}

	[TestCase("part of the tree survives")]
	[TestCase("the command survives")]
	[TestCase("the command does not exit in time")]
	public void StopDoesNotStartWhenTheRunningCommandCannotBeEnded(string failure)
	{
		// Stop used to start anyway, beside a `beam local run` that was still at work on the same stack.
		var operations = new LocalStackOperationSlot();
		var running = operations.Start("run", false, StartLongCommand);
		var kill = running.KillProcess;
		running.CancelWait = TimeSpan.FromMilliseconds(300);
		running.KillProcess = failure switch
		{
			"part of the tree survives" => _ => throw new AggregateException("Not all processes in process tree could be terminated.", new Win32Exception(5, "Access is denied.")),
			"the command survives" => _ => throw new Win32Exception(5, "Access is denied."),
			_ => _ => { },
		};
		var started = 0;
		try
		{
			var refused = Assert.Throws<LocalWebRequestException>(() => operations.Start("stop", true, () =>
			{
				started++;
				return StartQuickCommand("stop");
			}));

			Assert.That(refused.Status, Is.EqualTo(409));
			Assert.That(refused.Message, Does.Contain(running.commandLine));
			Assert.That(started, Is.EqualTo(0), "Stop was started");
			Assert.That(operations.Current, Is.SameAs(running));
			Assert.That(running.finished, Is.False);
		}
		finally
		{
			running.KillProcess = kill;
			running.CancelWait = TimeSpan.FromSeconds(10);
			running.Cancel();
		}
	}

	[Test]
	public void StopStartsOnceTheCommandItCouldNotEndIsOver()
	{
		// The command itself is ended, a process it started is not: Stop reports that, and the next Stop goes ahead.
		var operations = new LocalStackOperationSlot();
		var running = operations.Start("run", false, StartLongCommand);
		var kill = running.KillProcess;
		running.CancelWait = TimeSpan.FromSeconds(10);
		running.KillProcess = process =>
		{
			kill(process);
			throw new AggregateException("Not all processes in process tree could be terminated.", new Win32Exception(5, "Access is denied."));
		};

		var refused = Assert.Throws<LocalWebRequestException>(() => operations.Start("stop", true, () => StartQuickCommand("stop")));
		Assert.That(refused.Status, Is.EqualTo(409));
		Assert.That(operations.Current, Is.SameAs(running));
		Assert.That(running.finished, Is.True);

		var stop = operations.Start("stop", true, () => StartQuickCommand("stop"));
		Assert.That(operations.Current, Is.SameAs(stop));
		WaitUntilFinished(stop);
	}

	[Test]
	public void StopReplacesARunningCommandItCouldEnd()
	{
		var operations = new LocalStackOperationSlot();
		var running = operations.Start("run", false, StartLongCommand);
		running.CancelWait = TimeSpan.FromSeconds(10);

		var stop = operations.Start("stop", true, () => StartQuickCommand("stop"));

		Assert.That(running.finished, Is.True);
		Assert.That(operations.Current, Is.SameAs(stop));
		WaitUntilFinished(stop);
	}

	/// <summary>Stands in for a `beam local run` that is still starting the stack.</summary>
	static LocalStackManagementOperation StartLongCommand()
	{
		var (exe, args) = OperatingSystem.IsWindows()
			? ("cmd.exe", new[] { "/c", "ping -n 60 127.0.0.1" })
			: ("/bin/sh", new[] { "-c", "sleep 60" });
		return LocalStackManagementOperation.Start("run", exe, args, null, "beam local run test --detach");
	}

	static LocalStackManagementOperation StartQuickCommand(string op)
	{
		var (exe, args) = OperatingSystem.IsWindows()
			? ("cmd.exe", new[] { "/c", "echo done" })
			: ("/bin/sh", new[] { "-c", "echo done" });
		return LocalStackManagementOperation.Start(op, exe, args, null, $"beam local {op}");
	}

	static void WaitUntilFinished(LocalStackManagementOperation operation)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!operation.finished && DateTime.UtcNow < deadline) Thread.Sleep(50);
		Assert.That(operation.finished, Is.True);
	}
}
