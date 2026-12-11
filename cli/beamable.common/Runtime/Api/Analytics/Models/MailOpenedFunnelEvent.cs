using System.Collections.Generic;

namespace Beamable.Api.Analytics
{
	/// <summary>
	/// The engagement signal for an in-game mail sent by a journey message rail: the player moved it
	/// from Unread to Read.
	/// <para>Same shape as what the native push SDKs emit — the reserved <c>beam_opened</c> name and
	/// an <c>outreachId</c> param — so the platform's journey consumer attributes it with no ingest
	/// change at all. Push gets this stage from the handset echoing the notification payload; in-game
	/// mail has no handset, so this client report IS the open signal. An unprefixed name here is never
	/// watched and silently counts nothing.</para>
	/// </summary>
	public class MailOpenedFunnelEvent : CoreEvent
	{
		/// <summary>
		/// Low-cardinality producer label. The platform no longer routes on the category — the reserved
		/// stage name is what marks a funnel event — so this is a BI descriptor only.
		/// </summary>
		public const string MailCategory = "mail";

		/// <summary>
		/// The funnel stage, as the platform watches it. Cross-platform wire contract, matched by iOS and
		/// Android <c>FunnelType.Opened</c> and the web SDK's <c>FunnelStage.Opened</c>. Every
		/// platform-emitted name lives under the reserved <c>beam_</c> prefix, which no authored event
		/// may use.
		/// </summary>
		public const string OpenedStage = "beam_opened";

		public MailOpenedFunnelEvent(string outreachId, string trackId, string federationId, long gamerTag,
			string cidPid, long mailId)
			: base(MailCategory, OpenedStage, BuildParams(outreachId, trackId, federationId, gamerTag, cidPid, mailId))
		{
		}

		private static Dictionary<string, object> BuildParams(string outreachId, string trackId,
			string federationId, long gamerTag, string cidPid, long mailId)
		{
			// The built-in beam_opened schema requires every one of these. The fallbacks are its own
			// rule for trackId, and the in-game rail's id for mail stamped before the rail sent its own.
			return new Dictionary<string, object>
			{
				{ "outreachId", outreachId },
				{ "trackId", string.IsNullOrEmpty(trackId) ? outreachId : trackId },
				{ "federationId", string.IsNullOrEmpty(federationId) ? "ingame" : federationId },
				{ "gamerTag", gamerTag },
				{ "cidPid", cidPid },
				{ "funnelType", "ingame" },
				{ "mailId", mailId.ToString() }
			};
		}
	}
}
