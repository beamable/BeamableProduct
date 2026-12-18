using System.Linq;
using cli.Commands.LocalStack;
using cli.Services.LocalStack;
using NUnit.Framework;

namespace tests;

/// <summary>
/// Covers how `beam local run` turns a step's argument text into the arguments of its launcher. A user folder with a
/// space (<c>C:\Users\Gabriel Beamable</c>) broke `build: microservices`: the quoted solution path was split at the
/// space and the launcher got <c>"\"C:\Users\Gabriel" "Beamable\…\microservices.slnx\""</c>, which MSBuild refused
/// with MSB1008.
/// </summary>
public class LocalStackLaunchArgsTests
{
	[Test]
	public void SplitArgs_QuotedPathWithSpace_IsOneArgument()
	{
		var parts = LocalStackRunCommand.SplitArgs(
			@"build ""C:\Users\Gabriel Beamable\Projects\portal\.beamable\temp\local-stack\microservices.slnx"" -c Debug --verbosity minimal").ToList();

		Assert.That(parts, Is.EqualTo(new[]
		{
			"build", @"C:\Users\Gabriel Beamable\Projects\portal\.beamable\temp\local-stack\microservices.slnx",
			"-c", "Debug", "--verbosity", "minimal"
		}));
	}

	[Test]
	public void SplitArgs_PlainArguments_SplitOnAnyWhitespace()
	{
		Assert.That(LocalStackRunCommand.SplitArgs("  run   --port\t5173 \n -q "),
			Is.EqualTo(new[] { "run", "--port", "5173", "-q" }));
	}

	[Test]
	public void SplitArgs_EmptyOrBlank_IsNoArguments()
	{
		Assert.That(LocalStackRunCommand.SplitArgs(null), Is.Empty);
		Assert.That(LocalStackRunCommand.SplitArgs("   "), Is.Empty);
	}

	[Test]
	public void SplitArgs_EscapedQuote_IsLiteral_AndOtherBackslashesStay()
	{
		Assert.That(LocalStackRunCommand.SplitArgs(@"--name ""say \""hi\"""" C:\a\b"),
			Is.EqualTo(new[] { "--name", @"say ""hi""", @"C:\a\b" }));
	}

	[Test]
	public void SplitArgs_QuotesInsideAToken_GroupWithIt()
	{
		Assert.That(LocalStackRunCommand.SplitArgs(@"--out=""C:\My Dir\x"" """""),
			Is.EqualTo(new[] { @"--out=C:\My Dir\x", "" }));
	}

	[Test]
	public void MicroservicesBuildStep_WindowsLauncher_QuotesTheSolutionOnce()
	{
		var solution = @"C:\Users\Gabriel Beamable\Projects\portal\.beamable\temp\local-stack\microservices.slnx";
		var step = LocalStackTemplate.MicroservicesBuildStep(solution, new System.Collections.Generic.List<string>());

		var line = string.Join(" ", LocalStackRunCommand.SplitArgs(step.arguments).Select(LocalStackRunCommand.WinQuote));

		Assert.That(line, Is.EqualTo($"build \"{solution}\" -c Debug --verbosity minimal"));
	}
}
