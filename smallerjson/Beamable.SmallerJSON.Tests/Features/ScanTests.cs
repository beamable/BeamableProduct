using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Features;

/// <summary>
/// The searches of <see cref="JsonScan"/> look at several characters in one step. Each is
/// compared here with a loop that looks at one character at a time, on inputs of every length
/// from nothing to a few steps long, from every starting index, with the character to find at
/// every place. That covers the first step, the last one, and what is left over after it.
/// </summary>
public class ScanTests
{
	private const int MaxLength = 70;
	private const int MaxStart = 9;

	// characters that are plain for every search.
	private const string Filler = "abcXYZ019 ~!#[]{}:,";

	// characters at the edges of what the searches look for. The ones in the second row have the
	// code of a quote, a backslash, a space or a control character in one of their two bytes.
	private static readonly char[] Probes =
	{
		'"', '\\', '\0', '\u0001', '\b', '\t', '\n', '\f', '\r', '\u001f', ' ', '!', '#', '[', ']', '}', '~', '\u007f', '\u0080', 'é',
		'Ģ', '∀', '∢', 'Ŝ', '尀', '屜', 'Ġ', ' ', '\u001f', 'ἀ', '翿', '耀', '耟', '￿'
	};

	private delegate int StringSearch(string value, int start);

	private static int Reference(string value, int start, Func<char, bool> isFound)
	{
		for (int pos = start; pos < value.Length; pos++)
		{
			if (isFound(value[pos]))
			{
				return pos;
			}
		}

		return value.Length;
	}

	private static IEnumerable<string> Inputs()
	{
		var random = new Random(31337);
		for (int length = 0; length <= MaxLength; length++)
		{
			var chars = new char[length];
			for (int i = 0; i < length; i++)
			{
				chars[i] = Filler[random.Next(Filler.Length)];
			}

			yield return new string(chars);

			// one probe, at every place.
			for (int place = 0; place < length; place++)
			{
				char probe = Probes[random.Next(Probes.Length)];
				char kept = chars[place];
				chars[place] = probe;
				yield return new string(chars);
				chars[place] = kept;
			}

			// and a few with probes all over.
			for (int round = 0; round < 4; round++)
			{
				var mixed = (char[])chars.Clone();
				for (int i = 0; i < length; i++)
				{
					if (random.Next(6) == 0)
					{
						mixed[i] = Probes[random.Next(Probes.Length)];
					}
				}

				yield return new string(mixed);
			}
		}

		// every probe at every place of a word, on its own.
		foreach (char probe in Probes)
		{
			for (int place = 0; place < 24; place++)
			{
				var chars = new string('a', 24).ToCharArray();
				chars[place] = probe;
				yield return new string(chars);
			}
		}
	}

	private static void Compare(StringSearch search, Func<char, bool> isFound, string name)
	{
		foreach (string input in Inputs())
		{
			for (int start = 0; start <= Math.Min(MaxStart, input.Length); start++)
			{
				int expected = Reference(input, start, isFound);
				int actual = search(input, start);
				if (actual != expected)
				{
					Assert.Fail($"{name}: expected {expected}, got {actual}, from {start} in {Describe(input)}");
				}
			}
		}
	}

	private static string Describe(string input)
	{
		var builder = new StringBuilder();
		foreach (char c in input)
		{
			builder.Append(c >= 32 && c < 127 ? c.ToString() : "\\u" + ((int)c).ToString("x4"));
		}

		return "\"" + builder + "\" (" + input.Length + " characters)";
	}

	[Test]
	public void IndexOfQuoteOrBackslash_in_a_string()
	{
		Compare((value, start) => JsonScan.IndexOfQuoteOrBackslash(value, start, value.Length),
		        c => c == '"' || c == '\\',
		        nameof(JsonScan.IndexOfQuoteOrBackslash));
	}

	[Test]
	public void IndexOfQuoteOrBackslash_stops_at_the_length_it_is_given()
	{
		foreach (string input in Inputs())
		{
			for (int length = 0; length <= input.Length; length += 3)
			{
				for (int start = 0; start <= Math.Min(MaxStart, length); start++)
				{
					int expected = Math.Min(length, Reference(input, start, c => c == '"' || c == '\\'));
					Assert.That(JsonScan.IndexOfQuoteOrBackslash(input, start, length), Is.EqualTo(expected), Describe(input));
				}
			}
		}
	}

	[Test]
	public void IndexOfEscapedInString()
	{
		Compare(JsonScan.IndexOfEscapedInString,
		        c => !(c >= 32 && c <= 126 && c != '"' && c != '\\'),
		        nameof(JsonScan.IndexOfEscapedInString));
	}

	[Test]
	public void IndexOfQuoteBackslashOrControl()
	{
		Compare(JsonScan.IndexOfQuoteBackslashOrControl,
		        c => c < 32 || c == '"' || c == '\\',
		        nameof(JsonScan.IndexOfQuoteBackslashOrControl));
	}

	[Test]
	public void IndexOfNonPrintableAscii()
	{
		Compare(JsonScan.IndexOfNonPrintableAscii,
		        c => c < 32 || c > 126,
		        nameof(JsonScan.IndexOfNonPrintableAscii));
	}

	[Test]
	public void SkipWhiteSpace_in_a_string()
	{
		var random = new Random(4);
		const string whiteSpace = " \t\n\r";
		const string other = "a{\"  \u000b\u000c a";
		for (int length = 0; length <= MaxLength; length++)
		{
			for (int stop = 0; stop <= length; stop++)
			{
				var chars = new char[length];
				for (int i = 0; i < length; i++)
				{
					chars[i] = i == stop || (i > stop && random.Next(2) == 0)
						? other[random.Next(other.Length - 2)]
						: whiteSpace[random.Next(whiteSpace.Length)];
				}

				string input = new string(chars);
				for (int start = 0; start <= Math.Min(MaxStart, length); start++)
				{
					int expected = Reference(input, start, c => c != ' ' && c != '\t' && c != '\n' && c != '\r');
					Assert.That(JsonScan.SkipWhiteSpace(input, start, length), Is.EqualTo(expected), Describe(input));
				}
			}
		}
	}

	[Test]
	public void IndexOfQuoteOrBackslash_in_bytes_and_whether_they_are_ascii()
	{
		var random = new Random(8);
		byte[] probes = { (byte)'"', (byte)'\\', 0x80, 0xC3, 0xFF, 0x21, 0x23, 0x5B, 0x5D, 0x00, 0x7F };
		for (int length = 0; length <= MaxLength; length++)
		{
			for (int round = 0; round < 40; round++)
			{
				var bytes = new byte[length];
				for (int i = 0; i < length; i++)
				{
					bytes[i] = random.Next(12) == 0 ? probes[random.Next(probes.Length)] : (byte)Filler[random.Next(Filler.Length)];
				}

				for (int start = 0; start <= Math.Min(MaxStart, length); start++)
				{
					int expected = length;
					bool expectedAscii = true;
					for (int pos = start; pos < length; pos++)
					{
						if (bytes[pos] == (byte)'"' || bytes[pos] == (byte)'\\')
						{
							expected = pos;
							break;
						}

						if (bytes[pos] >= 0x80)
						{
							expectedAscii = false;
						}
					}

					bool ascii = true;
					int actual = JsonScan.IndexOfQuoteOrBackslash(bytes, start, length, ref ascii);
					string what = $"from {start} in {BitConverter.ToString(bytes)}";
					Assert.That(actual, Is.EqualTo(expected), what);
					Assert.That(ascii, Is.EqualTo(expectedAscii), what);

					// the flag is never set back to true.
					ascii = false;
					JsonScan.IndexOfQuoteOrBackslash(bytes, start, length, ref ascii);
					Assert.That(ascii, Is.False, what);
				}
			}
		}
	}

	[Test]
	public void Long_strings_survive_a_round_trip()
	{
		var random = new Random(15);
		var text = new StringBuilder();
		for (int i = 0; i < 5000; i++)
		{
			text.Append(random.Next(40) == 0 ? Probes[random.Next(Probes.Length)] : Filler[random.Next(Filler.Length)]);
		}

		// a lone surrogate half would not survive UTF-8; none of the probes is one.
		string value = text.ToString();
		string json = Json.Serialize(new ArrayDict { { "text", value } }, new StringBuilder());
		Assert.That(((ArrayDict)Json.Deserialize(json))["text"], Is.EqualTo(value));
		Assert.That(((ArrayDict)Json.Deserialize(Encoding.UTF8.GetBytes(json)))["text"], Is.EqualTo(value));

		var writer = new JsonStringWriter();
		writer.BeginObject().Key("text").Value(value).EndObject();
		Assert.That(((ArrayDict)Json.Deserialize(writer.ToString()))["text"], Is.EqualTo(value));
	}
}
