using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Beamable.Server;
using NUnit.Framework;

namespace microserviceTests.microservice;

/// <summary>
/// The context of a message is built from the text of the message, and only the envelope is read. These tests
/// hold it to what a fully parsed document gives.
/// </summary>
[TestFixture]
public class RequestContextEnvelopeTests
{
    private static readonly TestArgs Args = new TestArgs();

    private static MicroserviceRequestContext Build(string message)
    {
        Assert.That(RequestContextExtensions.TryBuildRequestContext(Encoding.UTF8.GetBytes(message), Args, out var context), Is.True);
        return context;
    }

    [TestCase("{\"id\":-3,\"status\":200,\"body\":{\"a\":[1,2,{\"b\":\"x\\\"y\"}],\"c\":null}}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\": { \"spaced\" : [ 1 , 2 ] } }")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":[1,2,3]}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":[]}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":\"a \\\"quoted\\\" \\u00e9 text\"}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":\"\"}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":12.50}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":true}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":false}")]
    [TestCase("{\"id\":4,\"status\":200,\"body\":null}")]
    [TestCase("{\"id\":4,\"status\":204}")]
    [TestCase("{\"body\":{\"żółw\":\"🐢\"},\"status\":200,\"id\":4}")]
    [TestCase("{\"id\":4,\"body\":{\"first\":1},\"status\":200,\"body\":{\"second\":2}}")]
    [TestCase("{\"id\":7,\"method\":\"post\",\"path\":\"micro_x/Do\",\"from\":1790312345678901,\"scopes\":[\"*\",\"a.b\"]," +
              "\"headers\":{\"traceparent\":\"00-aa-bb-01\",\"X-KS-GAME-VERSION\":\"1.4.2\"},\"body\":{\"payload\":\"[1,\\\"two\\\"]\"},\"extra\":{\"x\":[1]}}")]
    [TestCase("{\"id\":7,\"method\":null,\"path\":null,\"from\":\"nobody\",\"scopes\":\"*\",\"headers\":[],\"body\":{}}")]
    [TestCase("{\"id\":7,\"from\":1.5,\"scopes\":[null],\"\\u0062ody\":{\"escaped\":\"name\"}}")]
    public void MatchesAFullyParsedDocument(string message)
    {
        var context = Build(message);

        using var document = JsonDocument.Parse(message);
        var root = document.RootElement;
        JsonElement body = root.TryGetProperty("body", out var b) ? b : default;

        Assert.That(context.Id, Is.EqualTo(root.GetProperty("id").GetInt32()));
        Assert.That(context.Status, Is.EqualTo(root.TryGetProperty("status", out var s) ? s.GetInt32() : 0));
        Assert.That(context.Path, Is.EqualTo(root.TryGetProperty("path", out var p) ? p.GetString() : ""));
        Assert.That(context.Method, Is.EqualTo(root.TryGetProperty("method", out var m) ? m.GetString() : ""));
        long from = 0;
        if (root.TryGetProperty("from", out var f) && f.ValueKind == JsonValueKind.Number && !f.TryGetInt64(out from)) from = 0;
        Assert.That(context.UserId, Is.EqualTo(from));
        var scopes = root.TryGetProperty("scopes", out var sc) && sc.ValueKind == JsonValueKind.Array
            ? sc.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrEmpty(x)).ToArray()
            : Array.Empty<string>();
        Assert.That(context.Scopes, Is.EquivalentTo(scopes));

        Assert.That(context.Body, Is.EqualTo(body.ToString()));
        Assert.That(context.BodyElement.ValueKind, Is.EqualTo(body.ValueKind));
        if (body.ValueKind != JsonValueKind.Undefined)
        {
            Assert.That(context.BodyElement.GetRawText(), Is.EqualTo(body.GetRawText()));
        }

        if (root.TryGetProperty("headers", out var h) && h.ValueKind == JsonValueKind.Object)
        {
            Assert.That(context.HeaderElement.GetRawText(), Is.EqualTo(h.GetRawText()));
            foreach (var header in h.EnumerateObject())
            {
                Assert.That(context.Headers[header.Name], Is.EqualTo(header.Value.GetString()));
            }
        }
        else
        {
            Assert.That(context.HeaderElement.ValueKind, Is.EqualTo(JsonValueKind.Undefined));
            Assert.That(context.Headers, Is.Empty);
        }

        // the overload that takes a document gives the same context.
        Assert.That(document.TryBuildRequestContext(Args, out var fromDocument), Is.True);
        Assert.That(fromDocument.Body, Is.EqualTo(context.Body));
        Assert.That(fromDocument.Id, Is.EqualTo(context.Id));
    }

    [Test]
    public void BodyElementCanBeReadBeforeAndAfterBody()
    {
        const string message = "{\"id\":1,\"body\":{\"payload\":[1,\"two\"],\"n\":5}}";

        var elementFirst = Build(message);
        Assert.That(elementFirst.BodyElement.GetProperty("n").GetInt32(), Is.EqualTo(5));
        Assert.That(elementFirst.Body, Is.EqualTo("{\"payload\":[1,\"two\"],\"n\":5}"));

        var textFirst = Build(message);
        Assert.That(textFirst.Body, Is.EqualTo("{\"payload\":[1,\"two\"],\"n\":5}"));
        Assert.That(textFirst.BodyElement.GetProperty("payload").GetArrayLength(), Is.EqualTo(2));
    }

    [Test]
    public void SettingBodyElementReplacesTheReceivedBody()
    {
        var context = Build("{\"id\":1,\"body\":{\"old\":true}}");
        context.BodyElement = JsonElement.Parse("{\"new\":1}");

        Assert.That(context.BodyElement.GetProperty("new").GetInt32(), Is.EqualTo(1));
        Assert.That(context.Body, Is.EqualTo("{\"new\":1}"));
    }

    [Test]
    public void BodyElementOutlivesTheDocumentOfTheMessage()
    {
        MicroserviceRequestContext context;
        using (var document = JsonDocument.Parse("{\"id\":1,\"body\":{\"kept\":\"yes\"}}"))
        {
            document.TryBuildRequestContext(Args, out context);
        }

        Assert.That(context.BodyElement.GetProperty("kept").GetString(), Is.EqualTo("yes"));
        Assert.That(context.Body, Is.EqualTo("{\"kept\":\"yes\"}"));
    }

    [Test]
    public void NoMessage_GivesNoContext()
    {
        Assert.That(RequestContextExtensions.TryBuildRequestContext(ReadOnlyMemory<byte>.Empty, Args, out var context), Is.False);
        Assert.That(context, Is.Null);
        Assert.That(((JsonDocument)null).TryBuildRequestContext(Args, out context), Is.False);
    }

    [TestCase("{\"id\":1,\"body\":{\"open\":[1,2}")]
    [TestCase("{\"id\":1,\"body\":{\"a\":1}} trailing")]
    [TestCase("{\"id\":1,\"body\":{\"a\":tru}}")]
    [TestCase("{\"id\":1,\"body\":")]
    [TestCase("not json")]
    public void InvalidJson_Throws(string message)
    {
        Assert.That(() => Build(message), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void MissingId_Throws()
    {
        Assert.That(() => Build("{\"status\":200,\"body\":{}}"), Throws.InstanceOf<KeyNotFoundException>());
    }

    [TestCase("[1,2]")]
    [TestCase("{\"id\":\"one\"}")]
    [TestCase("{\"id\":1,\"status\":\"ok\"}")]
    [TestCase("{\"id\":1,\"path\":5}")]
    [TestCase("{\"id\":1,\"scopes\":[1]}")]
    public void WrongShape_Throws(string message)
    {
        Assert.That(() => Build(message), Throws.InstanceOf<InvalidOperationException>());
    }
}
