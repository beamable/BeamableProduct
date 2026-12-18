using Beamable.Common.Content;

namespace Beamable.Serialization
{
	public class OptionalJsonString : Optional<JsonString>
	{
		public OptionalJsonString()
		{
			
		}

		public OptionalJsonString(JsonString value)
		{
			Value = value;
			HasValue = true;
		}
	}
}
