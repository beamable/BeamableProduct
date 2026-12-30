using Beamable.Server;
using cli.Portal;
using cli.Services;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ServiceConstants = Beamable.Common.Constants.Features.Services;

namespace tests.Web;

/// <summary>
///   Every generated client imports its DTO types from the shared <c>beamable/clients/types/index.ts</c>. The
///   portal extension commands used to write only the client files, so the import pointed at a file that was
///   missing (new extensions) or stale (existing ones), and the extension failed type checking.
/// </summary>
public class WebClientTypesTests
{
	private string _dir;

	[SetUp]
	public void SetUp()
	{
		_dir = Path.Combine(Path.GetTempPath(), "beam-webclient-types-" + Path.GetRandomFileName());
		Directory.CreateDirectory(_dir);
	}

	[TearDown]
	public void TearDown()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	/// <summary>A service with one callable. With <paramref name="dtoName"/>, it returns that DTO; otherwise a string.</summary>
	private static OpenApiDocument Doc(string serviceName, string dtoName = null)
	{
		var responseSchema = dtoName == null
			? new OpenApiSchema { Type = "string" }
			: new OpenApiSchema
			{
				Type = "object",
				Reference = new OpenApiReference { Id = dtoName, Type = ReferenceType.Schema },
				Properties = new Dictionary<string, OpenApiSchema> { ["value"] = new() { Type = "string" } },
				Required = new HashSet<string> { "value" }
			};

		var operation = new OpenApiOperation
		{
			Responses = new OpenApiResponses
			{
				["200"] = new OpenApiResponse
				{
					Content = new Dictionary<string, OpenApiMediaType> { ["application/json"] = new() { Schema = responseSchema } }
				}
			}
		};
		operation.Extensions[ServiceConstants.OPERATION_CALLABLE_METHOD_TYPE_KEY] = new OpenApiString("ClientCallableAttribute");

		var pathItem = new OpenApiPathItem();
		pathItem.Operations[OperationType.Post] = operation;

		return new OpenApiDocument
		{
			Info = new OpenApiInfo { Title = serviceName },
			Paths = new OpenApiPaths { ["/Get"] = pathItem }
		};
	}

	private static BeamoLocalManifest Manifest(params (string beamoId, OpenApiDocument doc)[] services)
	{
		var manifest = new BeamoLocalManifest
		{
			ServiceDefinitions = new List<BeamoServiceDefinition>(),
			HttpMicroserviceLocalProtocols = new BeamoLocalProtocolMap<HttpMicroserviceLocalProtocol>()
		};
		foreach (var (beamoId, doc) in services)
		{
			manifest.ServiceDefinitions.Add(new BeamoServiceDefinition { BeamoId = beamoId, Protocol = BeamoProtocolType.HttpMicroservice });
			manifest.HttpMicroserviceLocalProtocols[beamoId] = new HttpMicroserviceLocalProtocol { OpenApiDoc = doc };
		}
		return manifest;
	}

	private string Extension(string name, params string[] dependencies)
	{
		var path = Path.Combine(_dir, name);
		Directory.CreateDirectory(path);
		var deps = string.Join(", ", dependencies.Select(d => $"\"{d}\""));
		File.WriteAllText(Path.Combine(path, "package.json"),
			$"{{ \"name\": \"{name}\", \"beamable\": {{ \"portalExtension\": true, \"microserviceDependencies\": [ {deps} ] }} }}");
		return path;
	}

	private static string Client(string extensionPath, string serviceName) =>
		File.ReadAllText(Path.Combine(extensionPath, "beamable", "clients", $"{serviceName}Client.ts"));

	private static string TypesPath(string extensionPath) =>
		Path.Combine(extensionPath, "beamable", "clients", "types", "index.ts");

	[Test]
	public void AnExtensionGetsTheTypesOfAllItsClients()
	{
		var ext = Extension("ext", "SvcA", "SvcB", "NoDtoSvc");
		var manifest = Manifest(("SvcA", Doc("SvcA", "AResult")), ("SvcB", Doc("SvcB", "BResult")), ("NoDtoSvc", Doc("NoDtoSvc")));

		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, manifest);

		var types = File.ReadAllText(TypesPath(ext));
		StringAssert.Contains("export type AResult", types);
		StringAssert.Contains("export type BResult", types);

		StringAssert.Contains("from './types'", Client(ext, "SvcA"));
		StringAssert.Contains("Promise<Types.AResult>", Client(ext, "SvcA"));
		StringAssert.Contains("Promise<Types.BResult>", Client(ext, "SvcB"));

		// Generated after services with DTOs, but has none of its own, so it must not import the types module.
		StringAssert.DoesNotContain("./types", Client(ext, "NoDtoSvc"));
	}

	[Test]
	public void TypesDoNotLeakBetweenExtensions()
	{
		var manifest = Manifest(("SvcA", Doc("SvcA", "AResult")), ("SvcB", Doc("SvcB", "BResult")));
		var extA = Extension("ext-a", "SvcA");
		var extB = Extension("ext-b", "SvcB");

		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(extA, manifest);
		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(extB, manifest);

		var typesB = File.ReadAllText(TypesPath(extB));
		StringAssert.Contains("export type BResult", typesB);
		StringAssert.DoesNotContain("AResult", typesB);
	}

	[Test]
	public void ADuplicatedTypeIsDeclaredOnce()
	{
		var ext = Extension("ext", "SvcA", "SvcB");
		var manifest = Manifest(("SvcA", Doc("SvcA", "Shared")), ("SvcB", Doc("SvcB", "Shared")));

		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, manifest);

		var types = File.ReadAllText(TypesPath(ext));
		Assert.That(types.Split("export type Shared").Length - 1, Is.EqualTo(1));
	}

	/// <summary>
	///   A dictionary property renders inline as <c>Record&lt;string, V&gt;</c>: it is no type of its own, and only an
	///   object value type is declared.
	/// </summary>
	[Test]
	public void ADictionaryIsInline_AndOnlyItsObjectValueTypeIsDeclared()
	{
		var text = new OpenApiSchema
		{
			Type = "object",
			Reference = new OpenApiReference { Id = "Text", Type = ReferenceType.Schema },
			Properties = new Dictionary<string, OpenApiSchema> { ["title"] = new() { Type = "string" } },
			Required = new HashSet<string> { "title" }
		};
		var doc = Doc("SvcA", "AResult");
		var result = doc.Paths["/Get"].Operations[OperationType.Post].Responses["200"].Content["application/json"].Schema;
		result.Properties["labels"] = new OpenApiSchema
		{
			Type = "object", AdditionalPropertiesAllowed = true, AdditionalProperties = new OpenApiSchema { Type = "string" }
		};
		result.Properties["texts"] = new OpenApiSchema
		{
			Type = "object", AdditionalPropertiesAllowed = true, AdditionalProperties = text
		};
		var ext = Extension("ext", "SvcA");

		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, Manifest(("SvcA", doc)));

		var types = File.ReadAllText(TypesPath(ext));
		StringAssert.DoesNotContain("export type Record", types);
		StringAssert.Contains("labels?: Record<string, string>", types);
		StringAssert.Contains("texts?: Record<string, Text>", types);
		StringAssert.Contains("export type Text", types);
	}

	[Test]
	public void ExistingTypesAreKeptWhenADependencyHasNoApiDoc()
	{
		// SvcB's previous client may still import its types, so index.ts must not be rewritten without them.
		var ext = Extension("ext", "SvcA", "SvcB");
		Directory.CreateDirectory(Path.GetDirectoryName(TypesPath(ext))!);
		File.WriteAllText(TypesPath(ext), "export type BResult = { value: string; };");
		var manifest = Manifest(("SvcA", Doc("SvcA", "AResult")), ("SvcB", null));

		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, manifest);

		Assert.That(File.ReadAllText(TypesPath(ext)), Is.EqualTo("export type BResult = { value: string; };"));
		Assert.That(File.Exists(Path.Combine(ext, "beamable", "clients", "SvcAClient.ts")), Is.False);
	}

	[Test]
	public void MissingDependencyOnCleanCheckoutStillGeneratesMatchingTypes()
	{
		var ext = Extension("ext", "SvcA", "SvcB");
		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, Manifest(("SvcA", Doc("SvcA", "AResult")), ("SvcB", null)));
		StringAssert.Contains("Promise<Types.AResult>", Client(ext, "SvcA"));
		StringAssert.Contains("export type AResult", File.ReadAllText(TypesPath(ext)));
	}

	[Test]
	public void ConflictingDeclarationsDoNotReplaceAnExistingSet()
	{
		var ext = Extension("ext", "SvcA", "SvcB");
		var b = Doc("SvcB", "Shared");
		var manifest = Manifest(("SvcA", Doc("SvcA", "Shared")), ("SvcB", b));
		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, manifest);
		var before = Directory.GetFiles(ext, "*.ts", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllBytes);
		var schema = b.Paths["/Get"].Operations[OperationType.Post].Responses["200"].Content["application/json"].Schema;
		schema.Properties["value"].Type = "integer";
		b.Info.Title = "Renamed";
		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, manifest);
		Assert.That(Directory.GetFiles(ext, "*.ts", SearchOption.AllDirectories), Is.EquivalentTo(before.Keys));
		foreach (var pair in before) Assert.That(File.ReadAllBytes(pair.Key), Is.EqualTo(pair.Value));
	}

	private static OpenApiSchema Property(string kind) => kind switch
	{
		"string" => new OpenApiSchema { Type = "string" },
		"int" => new OpenApiSchema { Type = "integer", Format = "int32" },
		"ab" => new OpenApiSchema { Type = "string", Enum = { new OpenApiString("a"), new OpenApiString("b") } },
		"ba" => new OpenApiSchema { Type = "string", Enum = { new OpenApiString("b"), new OpenApiString("a") } },
		_ => throw new ArgumentOutOfRangeException(nameof(kind))
	};

	/// <summary>Order never makes two declarations differ. Names, types and requiredness do.</summary>
	[TestCase("value:string,count:int", "count:int,value:string", true)]
	[TestCase("value!:string,count:int", "count:int,value!:string", true)]
	[TestCase("value:ab", "value:ba", true)]
	[TestCase("value:string,count:int", "value:int,count:string", false)]
	[TestCase("value!:string,count:int", "count!:int,value:string", false)]
	[TestCase("value:string,count:int", "value:string,total:int", false)]
	[TestCase("value:string,count:int", "value:string", false)]
	public void SharedTypesAreComparedWithoutTheirOrder(string first, string second, bool same)
	{
		OpenApiDocument Declare(string service, string properties)
		{
			var doc = Doc(service, "Shared");
			var schema = doc.Paths["/Get"].Operations[OperationType.Post].Responses["200"].Content["application/json"].Schema;
			schema.Properties.Clear();
			schema.Required.Clear();
			foreach (var property in properties.Split(','))
			{
				var parts = property.Split(':');
				var name = parts[0].TrimEnd('!');
				schema.Properties[name] = Property(parts[1]);
				if (parts[0].EndsWith('!')) schema.Required.Add(name);
			}
			return doc;
		}

		var ext = Extension("ext", "SvcA", "SvcB");
		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext,
			Manifest(("SvcA", Declare("SvcA", first)), ("SvcB", Declare("SvcB", second))));
		foreach (var name in new[] { "SvcAClient.ts", "SvcBClient.ts", Path.Combine("types", "index.ts") })
			Assert.That(File.Exists(Path.Combine(ext, "beamable", "clients", name)), Is.EqualTo(same), name);
	}

	[Test]
	public void UnwritableLastClientLeavesTheWholeSetIntact()
	{
		var ext = Extension("ext", "SvcA", "SvcB");
		PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, Manifest(("SvcA", Doc("SvcA", "Old"))));
		var index = File.ReadAllBytes(TypesPath(ext));
		var client = Client(ext, "SvcA");
		Directory.CreateDirectory(Path.Combine(ext, "beamable", "clients", "SvcBClient.ts"));
		var manifest = Manifest(("SvcA", Doc("SvcA", "New")), ("SvcB", Doc("SvcB", "BResult")));
		Assert.Throws<IOException>(() => PortalExtensionAddDependencyCommand.GenerateDependenciesClients(ext, manifest));
		Assert.That(File.ReadAllBytes(TypesPath(ext)), Is.EqualTo(index));
		Assert.That(Client(ext, "SvcA"), Is.EqualTo(client));
		Assert.That(Directory.GetFiles(ext, "*.tmp", SearchOption.AllDirectories), Is.Empty);
	}
}
