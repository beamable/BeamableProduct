using System;
using System.Diagnostics;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// Where the library reports problems that it does not throw for, such as a field in the JSON
	/// whose type does not match the field it is read into.
	///
	/// The library has no logger of its own. Set the handlers to send the messages to yours.
	/// A handler that is not set drops the message, except in the Unity editor, where the message
	/// goes to the Unity console.
	///
	/// <c>Beamable.Common</c> sets the handlers to its own <c>BeamableLogProvider</c>, unless they were
	/// set before.
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public static class JsonLog
	{
		/// <summary>
		/// Receives warnings. Reading continues after a warning.
		/// </summary>
		public static Action<string> WarningHandler { get; set; }

		/// <summary>
		/// Receives errors. The value that caused the error is skipped.
		/// </summary>
		public static Action<string> ErrorHandler { get; set; }

		/// <summary>
		/// Receives errors that are reported as an exception, such as a failed <see cref="Assert"/>.
		/// When it is not set, the exception goes to <see cref="ErrorHandler"/> as text.
		/// </summary>
		public static Action<Exception> ExceptionHandler { get; set; }

		/// <summary>
		/// Receives the messages of <see cref="Verbose"/>.
		/// </summary>
		public static Action<string> VerboseHandler { get; set; }

		/// <summary>
		/// Report a warning.
		/// </summary>
		/// <param name="message">the text of the warning</param>
		public static void Warning(string message)
		{
			var handler = WarningHandler;
			if (handler != null)
			{
				handler(message);
				return;
			}
#if UNITY_EDITOR
			UnityEngine.Debug.LogWarning(message);
#endif
		}

		/// <summary>
		/// Report an error.
		/// </summary>
		/// <param name="message">the text of the error</param>
		public static void Error(string message)
		{
			var handler = ErrorHandler;
			if (handler != null)
			{
				handler(message);
				return;
			}
#if UNITY_EDITOR
			UnityEngine.Debug.LogError(message);
#endif
		}

		/// <summary>
		/// Report an error as an exception. The exception is not thrown.
		/// </summary>
		/// <param name="exception">the exception to report</param>
		public static void Error(Exception exception)
		{
			var handler = ExceptionHandler;
			if (handler != null)
			{
				handler(exception);
				return;
			}

			var textHandler = ErrorHandler;
			if (textHandler != null)
			{
				textHandler(exception?.ToString());
				return;
			}
#if UNITY_EDITOR
			UnityEngine.Debug.LogException(exception);
#endif
		}

		/// <summary>
		/// Report an error when the condition is false. Nothing is thrown.
		/// </summary>
		/// <param name="condition">what is expected to be true</param>
		public static void Assert(bool condition)
		{
			if (!condition)
			{
				Error(new Exception("Assertion failed"));
			}
		}

		/// <summary>
		/// Report a detail that is only of interest when following network messages. A call to this
		/// method is compiled only when the calling code defines <c>SPEW_ALL</c> or <c>SPEW_NETMSG</c>.
		/// </summary>
		/// <param name="format">a format string, as for <see cref="string.Format(string, object[])"/></param>
		/// <param name="args">the values for the format string</param>
		[Conditional("SPEW_ALL"), Conditional("SPEW_NETMSG")]
		public static void Verbose(string format, params object[] args)
		{
			var message = string.Format(format, args);
			var handler = VerboseHandler;
			if (handler != null)
			{
				handler(message);
				return;
			}
#if UNITY_EDITOR
			UnityEngine.Debug.Log(message);
#endif
		}
	}
}
