using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Golden;

/// <summary>
/// A checked-in file of expected outputs, one named block per case.
///
/// The file pins down what the library produces today, so that a refactor can be shown to change
/// nothing. A block starts with a line "### name" and runs until the next such line.
///
/// To regenerate a file after an intended behaviour change, run the tests with the environment
/// variable SMALLERJSON_UPDATE_GOLDEN=1, then review the diff of the .golden.txt file.
/// </summary>
public class GoldenFile
{
	private const string HEADER_PREFIX = "### ";
	private const string UPDATE_VARIABLE = "SMALLERJSON_UPDATE_GOLDEN";

	private readonly string _path;
	private readonly Dictionary<string, string> _expected = new Dictionary<string, string>();
	private readonly List<KeyValuePair<string, string>> _actual = new List<KeyValuePair<string, string>>();
	private readonly HashSet<string> _seen = new HashSet<string>();

	public static bool IsUpdating => Environment.GetEnvironmentVariable(UPDATE_VARIABLE) == "1";

	public GoldenFile(string fileName, [CallerFilePath] string callerPath = "")
	{
		// the file sits next to this source file, so that an update writes back into the repository.
		_path = Path.Combine(Path.GetDirectoryName(callerPath)!, fileName);
		if (!File.Exists(_path))
		{
			return;
		}

		string name = null;
		var block = new StringBuilder();
		foreach (var rawLine in File.ReadAllLines(_path))
		{
			if (rawLine.StartsWith(HEADER_PREFIX))
			{
				Store(name, block);
				name = rawLine.Substring(HEADER_PREFIX.Length);
				block.Clear();
				continue;
			}

			block.Append(rawLine).Append('\n');
		}

		Store(name, block);
	}

	private void Store(string name, StringBuilder block)
	{
		if (name == null)
		{
			return;
		}

		_expected[name] = TrimOneNewline(block.ToString());
	}

	private static string TrimOneNewline(string value) =>
		value.EndsWith("\n") ? value.Substring(0, value.Length - 1) : value;

	private static string Normalize(string value) => (value ?? "<null string>").Replace("\r\n", "\n");

	/// <summary>
	/// Record the output of one case. The comparison happens in <see cref="Verify"/>, so that one
	/// run reports every case that changed instead of stopping at the first.
	/// </summary>
	public void Record(string name, string actual)
	{
		if (name.Contains("\n") || !_seen.Add(name))
		{
			throw new ArgumentException($"golden case names must be unique single lines. name=[{name}]");
		}

		_actual.Add(new KeyValuePair<string, string>(name, Normalize(actual)));
	}

	/// <summary>
	/// Run a case and record what it returned, or the type of the exception it threw.
	/// </summary>
	public void RecordOutcome(string name, Func<string> produce)
	{
		string outcome;
		try
		{
			outcome = produce();
		}
		catch (Exception ex)
		{
			outcome = "THROWS " + ex.GetType().Name;
		}

		Record(name, outcome);
	}

	public void Verify()
	{
		if (IsUpdating)
		{
			var content = new StringBuilder();
			foreach (var kvp in _actual)
			{
				content.Append(HEADER_PREFIX).Append(kvp.Key).Append('\n');
				content.Append(kvp.Value).Append('\n');
			}

			File.WriteAllText(_path, content.ToString());
			Assert.Inconclusive($"updated golden file {_path}");
			return;
		}

		var problems = new List<string>();
		foreach (var kvp in _actual)
		{
			if (!_expected.TryGetValue(kvp.Key, out var expected))
			{
				problems.Add($"[{kvp.Key}] has no recorded output. actual=[{kvp.Value}]");
			}
			else if (!string.Equals(expected, kvp.Value, StringComparison.Ordinal))
			{
				problems.Add($"[{kvp.Key}]\n   expected=[{expected}]\n     actual=[{kvp.Value}]");
			}
		}

		foreach (var name in _expected.Keys)
		{
			if (!_seen.Contains(name))
			{
				problems.Add($"[{name}] is recorded in the golden file, but the test no longer produces it");
			}
		}

		if (problems.Count > 0)
		{
			Assert.Fail($"{problems.Count} case(s) differ from {Path.GetFileName(_path)}. " +
			            $"If the change is intended, run with {UPDATE_VARIABLE}=1 and review the diff.\n" +
			            string.Join("\n", problems));
		}
	}
}
