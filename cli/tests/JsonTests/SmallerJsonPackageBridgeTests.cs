using Beamable.Common;
using Beamable.Common.Pooling;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace tests.JsonTests;

/// <summary>
/// The JSON code lives in the Beamable.SmallerJSON package. These tests cover the two things
/// Beamable.Common still does for it: forward the types that moved, and receive its log messages.
/// </summary>
public class SmallerJsonPackageBridgeTests
{
	private class RecordingProvider : BeamableLogProvider
	{
		public readonly List<string> messages = new List<string>();

		public override void Info(string message) => messages.Add("info: " + message);
		public override void Info(string message, params object[] args) => messages.Add("info: " + string.Format(message, args));
		public override void Warning(string message) => messages.Add("warning: " + message);
		public override void Warning(string message, params object[] args) => messages.Add("warning: " + string.Format(message, args));
		public override void Error(Exception ex) => messages.Add("exception: " + ex.Message);
		public override void Error(string error) => messages.Add("error: " + error);
		public override void Error(string error, params object[] args) => messages.Add("error: " + string.Format(error, args));
	}

	private class NotAnObject : JsonSerializable.ISerializable
	{
		public void Serialize(JsonSerializable.IStreamSerializer s) { }
	}

	[Test]
	public void The_moved_types_live_in_the_package_and_common_forwards_them()
	{
		var common = typeof(BeamableLogProvider).Assembly;
		var forwarded = common.GetForwardedTypes().Select(type => type.FullName).ToList();

		var moved = new[]
		{
			typeof(Json),
			typeof(ArrayDict),
			typeof(JsonSerializable),
			typeof(ISerializableExtension),
			typeof(JsonString),
			typeof(ClassPool<>),
			typeof(StringBuilderPool)
		};

		foreach (var type in moved)
		{
			Assert.That(type.Assembly.GetName().Name, Is.EqualTo("Beamable.SmallerJSON"), type.FullName);
			Assert.That(forwarded, Does.Contain(type.FullName), $"Beamable.Common has no type forward for {type.FullName}");
		}

		// this one depends on Optional, so it did not move.
		Assert.That(typeof(OptionalJsonString).Assembly, Is.SameAs(common));
	}

	[Test]
	public void What_the_package_reports_goes_to_the_current_log_provider()
	{
		var before = BeamableLogProvider.Provider;
		var provider = new RecordingProvider();
		try
		{
			BeamableLogProvider.Provider = provider;

			JsonLog.Warning("careful");
			JsonLog.Error("broken");
			JsonLog.Assert(false);

			Assert.That(provider.messages, Is.EqualTo(new[]
			{
				"warning: careful",
				"error: broken",
				"exception: Assertion failed"
			}));
		}
		finally
		{
			BeamableLogProvider.Provider = before;
		}
	}

	[Test]
	public void A_document_that_does_not_fit_is_reported_to_the_log_provider()
	{
		var before = BeamableLogProvider.Provider;
		var provider = new RecordingProvider();
		try
		{
			BeamableLogProvider.Provider = provider;

			var result = JsonSerializable.FromJson<NotAnObject>("[1,2]");

			Assert.That(result, Is.Null);
			Assert.That(provider.messages, Has.Count.EqualTo(1));
			Assert.That(provider.messages[0], Does.StartWith("error: Could not deserialize json into type"));
		}
		finally
		{
			BeamableLogProvider.Provider = before;
		}
	}
}
