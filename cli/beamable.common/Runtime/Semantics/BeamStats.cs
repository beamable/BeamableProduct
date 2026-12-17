using System;
using Beamable.Common.Api.Stats;
using Beamable.Common.BeamCli;

namespace Beamable.Common.Semantics
{
    [CliContractType, Serializable]
    public struct BeamStats : IBeamSemanticType<string>, IEquatable<string>, IEquatable<BeamStats>
    {
        private string _value;

        public string SemanticName => "StatsType";
        
        public string AsString
        {
	        get => _value ?? string.Empty;
            set => _value = value;
        }

        public BeamStats(StatsDomainType domainType, StatsAccessType accessType, long userId)
        {
            _value = StatsApiHelper.GeneratePrefix(domainType, accessType, userId);
        }

        public BeamStats(string value)
        {
            _value = value;
        }
        
        public static implicit operator string(BeamStats stats) => stats.AsString;

        public static implicit operator BeamStats((StatsDomainType, StatsAccessType, long) tuple)
        {
            return new BeamStats(StatsApiHelper.GeneratePrefix(tuple.Item1, tuple.Item2, tuple.Item3));
        }
        
        public static implicit operator BeamStats(string value) => new BeamStats(value);

        public string ToJson()
        {
	        // the value is escaped, so that a quote or a backslash in it still gives JSON.
	        return "\"" + Beamable.Serialization.SmallerJSON.Json.EscapeString(AsString, false) + "\"";
        }

        public bool Equals(string other)
        {
	        return other == AsString;
        }

        public bool Equals(BeamStats other)
        {
	        return other.AsString == AsString;
        }

        public override string ToString()
        {
	        return AsString;
        }
    }
}
