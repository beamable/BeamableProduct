using Beamable.Api;
using Beamable.Api.Stats;
using Beamable.Common;
using Beamable.Common.Api;
using Beamable.Common.Api.Stats;
using Beamable.Common.Content;
using Beamable.Common.Dependencies;
using Beamable.Common.Player;
using Beamable.Coroutines;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Beamable.Player
{
	/// <summary>
	/// A <see cref="PlayerStat"/> is a named value associated with a player.
	/// </summary>
	[Serializable]
	public class PlayerStat
	{

		/// <summary>
		/// The unique stat key. The stat key is only unique per stat domain.
		/// While it is possible for multiple stat domains to have the same key, it is not recommended.
		/// For example, there can be a stat domain for "client.public" stats, and a stat domain for "client.private", and each domain can
		/// have a stat key called "Alias". 
		/// </summary>
		public string Key { get; }

		/// <summary>
		/// The <see cref="PlayerStats"/> that this stat was created from.
		/// </summary>
		public PlayerStats Group { get; }

		/// <summary>
		/// The value of the stat
		/// </summary>
		public string Value { get; }
		
		/// <summary>
		/// The AccessType of the Stat, can be Public or Private 
		/// </summary>
		public StatsAccessType AccessType { get; }
		
		/// <summary>
		/// The DomainType of the Stat, can be Client or Game
		/// </summary>
		public StatsDomainType DomainType { get; }

		public PlayerStat(string key, string value, PlayerStats group, StatsAccessType accessType, StatsDomainType domainType)
		{
			Key = key;
			Value = value;
			Group = group;
			AccessType = accessType;
			DomainType = domainType;
		}

		public static implicit operator string(PlayerStat self) => self.Value;

		/// <summary>
		/// Set the value of the stat for the current player.
		/// If multiple calls to this method are issued per frame, all set operations will be baked into one network operation.
		/// </summary>
		/// <param name="nextValue">
		/// The desired stat value. This will override the existing value.
		/// </param>
		/// <returns>
		/// A <see cref="Promise"/> that succeeds after the write and the following refresh succeed.
		/// If the refresh fails, the promise fails even though the server may have applied the write.
		/// If the network update fails, the promise fails with the exception from the request, such as a <see cref="NoConnectivityException"/>.
		/// </returns>
		public Promise Set(string nextValue) => Group.Set(Key, nextValue);

		public override string ToString() => Value;

		#region auto generated equality members

		protected bool Equals(PlayerStat other)
		{
			return Key == other.Key && Value == other.Value;
		}

		public override bool Equals(object obj)
		{
			if (ReferenceEquals(null, obj))
			{
				return false;
			}

			if (ReferenceEquals(this, obj))
			{
				return true;
			}

			if (obj.GetType() != this.GetType())
			{
				return false;
			}

			return Equals((PlayerStat)obj);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				return ((Key != null ? Key.GetHashCode() : 0) * 397) ^ (Value != null ? Value.GetHashCode() : 0);
			}
		}
		#endregion

	}

	[Serializable]
	public class SerializableDictionaryStringToPlayerStat : SerializableDictionaryStringToSomething<PlayerStat> { }


	[Serializable]
	public class PlayerStats : AbsObservableReadonlyDictionary<PlayerStat, SerializableDictionaryStringToPlayerStat>, IBeamableDisposable
	{
		private readonly IPlatformService _platform;
		private readonly IUserContext _userContext;
		private readonly StatsService _statService;
		private readonly ISdkEventService _eventService;
		private readonly CoroutineService _coroutineService;

		private readonly SdkEventConsumer _consumer;
		private readonly Coroutine _updateRoutine;

		// Initialized before event registration and replaced with a fresh promise at the start of each commit.
		private Promise _commitSync = new Promise();
		private Dictionary<string, string> _pendingUpdates = new Dictionary<string, string>();

		public Promise OnReady { get; private set; }

		public PlayerStats(IPlatformService platform, IUserContext userContext, StatsService statService, ISdkEventService eventService, CoroutineService coroutineService)
		{
			_platform = platform;
			_userContext = userContext;
			_statService = statService;
			_eventService = eventService;
			_coroutineService = coroutineService;

			_updateRoutine = _coroutineService.StartNew("playerStatLoop", Update());
			_consumer = _eventService.Register(nameof(PlayerStats), HandleEvent);

			OnReady = Refresh(); // automatically start.
			IsInitialized = true;
		}

		private IEnumerator Update()
		{
			while (true)
			{
				yield return null;
				if (_pendingUpdates.Count > 0)
				{
					_eventService.Add(new SdkEvent(nameof(PlayerStats), "commit"));
				}
			}
		}

		private async Promise HandleEvent(SdkEvent evt)
		{
			switch (evt.Event)
			{
				case "set":
					_pendingUpdates[evt.Args[0]] = evt.Args[1];
					await _commitSync;
					break;

				case "commit":
					if (_pendingUpdates.Count == 0) return;

					// take ownership of the current batch before any await, so that "set" events
					// that arrive while the network call is in flight land in the next batch.
					var updates = _pendingUpdates;
					var commitSync = _commitSync;
					_pendingUpdates = new Dictionary<string, string>();
					_commitSync = new Promise();

					try
					{
						await _statService.SetStats("public", updates);
						await Refresh();
						commitSync.CompleteSuccess();
					}
					catch (Exception ex)
					{
						// deliver the failure to every Set() that is awaiting this batch, instead of
						// leaving their promises uncompleted forever.
						commitSync.CompleteError(ex);
					}

					break;
			}
		}

		protected override async Promise PerformRefresh()
		{
			await _platform.OnReady;
			// Ensure cache is clear so we force to get stat data from server
			_statService.ClearCaches();

			var publicStats =
				await _statService.GetStats(StatsDomainType.Client, StatsAccessType.Public, _userContext.UserId);
			
			var privateStats =
				await _statService.GetStats(StatsDomainType.Client, StatsAccessType.Private, _userContext.UserId);
			
			var nextData = new SerializableDictionaryStringToPlayerStat();
			foreach (var publicStat in publicStats)
			{
				nextData.Add(publicStat.Key,
				             new PlayerStat(publicStat.Key, publicStat.Value, this, StatsAccessType.Public,
				                            StatsDomainType.Client));
			}

			foreach (var privateStat in privateStats)
			{
				nextData.Add(privateStat.Key,
				             new PlayerStat(privateStat.Key, privateStat.Value, this, StatsAccessType.Private,
				                            StatsDomainType.Client));
			}

			SetData(nextData);
		}

		/// <summary>
		/// Set the value of a <see cref="PlayerStat"/>.
		/// If multiple calls to this method are issued per frame, all set operations will be baked into one network operation.
		/// </summary>
		/// <param name="key">The stat key</param>
		/// <param name="value">The desired stat value. This will override the existing value.</param>
		/// <returns>
		/// A <see cref="Promise"/> that succeeds after the write and the following refresh succeed.
		/// If the refresh fails, the promise fails even though the server may have applied the write.
		/// If the network update fails, the promise fails with the exception from the request, such as a <see cref="NoConnectivityException"/>.
		/// </returns>
		public async Promise Set(string key, string value)
		{
			await OnReady;
			await _eventService.Add(new SdkEvent(nameof(PlayerStats), "set", key, value));
		}

		public Promise OnDispose()
		{
			_coroutineService.StopCoroutine(_updateRoutine);
			_eventService.Unregister(_consumer);
			return Promise.Success;
		}
	}
}
