using System;
using System.Threading;
using Beamable.Common;

namespace Beamable.Server.Api.Leases
{
	/// <summary>
	/// %Microservice entry point for the Leases feature: named leases, so that only one instance at a time runs a
	/// piece of work.
	///
	/// <para>
	/// Leases are scoped to the scope the service runs in: the realm (<c>cid.pid</c>) of a
	/// <see cref="Microservice"/>, the zone (<c>cid.zid</c>) of a <see cref="ZoneMicroservice"/>. All services in
	/// that realm or zone share the same names; put the service's name in front for a private lease, such as
	/// <c>ExportService:nightly</c>. To take a realm's lease from a zone service, use <c>AssumeRealm(pid)</c> and
	/// its <c>Services.Leases</c>.
	/// </para>
	/// </summary>
	// Deliberately carries neither [RealmScoped] nor [ZoneScoped], like IMicroserviceSecretsApi.
	public interface IMicroserviceLeasesApi
	{
		/// <summary>
		/// Takes the lease if it is free. It does not wait for a holder to finish.
		/// <code>
		/// await using var lease = await Services.Leases.TryAcquire("ExportService:nightly");
		/// if (lease == null) return; // another instance is on it
		/// await Export(lease.Token);
		/// </code>
		/// </summary>
		/// <param name="id">
		/// The lease's name: 1 to 128 letters, digits, <c>.</c>, <c>_</c>, <c>:</c> or <c>-</c>, starting with a
		/// letter or digit.
		/// </param>
		/// <param name="options">The durations, or null for the defaults.</param>
		/// <returns>The lease, or null when it is held. Any other failure throws.</returns>
		Promise<ILease> TryAcquire(string id, LeaseOptions options = null);
	}

	/// <summary>
	/// A held lease. It renews itself, also after the request that took it, until it is disposed, which releases it.
	/// </summary>
	public interface ILease : IAsyncDisposable
	{
		string Id { get; }

		/// <summary>
		/// Larger than that of any earlier hold of this lease. A store that keeps the highest version it has seen can
		/// refuse a write from a holder that lost the lease.
		/// </summary>
		long Version { get; }

		/// <summary>
		/// Cancelled when the lease is no longer held, or the service is shutting down. It does not stop the work:
		/// pass it on, and check it before each write. On shutdown the lease goes on renewing until it is disposed, so
		/// the work can finish what it is doing.
		/// </summary>
		CancellationToken Token { get; }
	}

	/// <summary>
	/// How long a lease is held. Both are whole seconds.
	/// </summary>
	public class LeaseOptions
	{
		/// <summary>
		/// How long the lease survives a holder that stopped renewing it, such as one that crashed: 10 to 300 seconds,
		/// 30 by default.
		/// </summary>
		public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(30);

		/// <summary>
		/// The hard end of the lease, renewed or not: from <see cref="Duration"/> to 24 hours. There is none by
		/// default, so work that hangs, or a lease that is never disposed, keeps it until the process stops. Set it
		/// for work with a known upper bound.
		/// </summary>
		public TimeSpan? MaxDuration { get; set; }
	}
}
