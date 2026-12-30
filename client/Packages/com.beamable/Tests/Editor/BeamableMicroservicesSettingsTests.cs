using Beamable.Common;
using Beamable.Editor.BeamCli.Commands;
using Beamable.Editor.Microservice.UI2.Configs;
using Beamable.Server.Editor.Usam;
using NUnit.Framework;
using System.Collections.Generic;
using System.Linq;
using UnityEditorInternal;
using UnityEngine;

namespace Beamable.Editor.Tests
{
	public class BeamableMicroservicesSettingsTests
	{
		[Test]
		public void GetSerializedSettings_RebuildsFederationIdsInPlaceForEachService()
		{
			var original = BeamableMicroservicesSettings.availableFederationIds;
			var ids = new List<string>();
			var expected = UsamService.CompiledFederationIds.Select(id => id.GetUniqueName()).ToList();
			var assemblies = new Dictionary<string, AssemblyDefinitionAsset>();
			try
			{
				BeamableMicroservicesSettings.availableFederationIds = ids;
				foreach (var name in new[] { "service-a", "service-b" })
				{
					// Exercise stale entries even in projects without any compiled federations.
					ids.Add("stale-id");
					var service = new BeamManifestServiceEntry
					{
						beamoId = name,
						unityReferences = new List<BeamUnityAssemblyReferenceData>(),
						storageDependencies = new List<string>(),
						federations = new List<BeamFederationEntry>()
					};

					using (var settings = BeamableMicroservicesSettings.GetSerializedSettings(service, assemblies))
					{
						Object.DestroyImmediate(settings.targetObject);
					}

					Assert.AreSame(ids, BeamableMicroservicesSettings.availableFederationIds);
					CollectionAssert.AreEqual(expected, ids);
				}
			}
			finally
			{
				BeamableMicroservicesSettings.availableFederationIds = original;
			}
		}
	}
}
