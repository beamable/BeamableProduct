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
        AssertSameContext(context, fromDocument);
    }

    private static void AssertSameContext(MicroserviceRequestContext fromText, MicroserviceRequestContext fromDocument)
    {
        Assert.That(fromText.Id, Is.EqualTo(fromDocument.Id), "id");
        Assert.That(fromText.Status, Is.EqualTo(fromDocument.Status), "status");
        Assert.That(fromText.Path, Is.EqualTo(fromDocument.Path), "path");
        Assert.That(fromText.Method, Is.EqualTo(fromDocument.Method), "method");
        Assert.That(fromText.UserId, Is.EqualTo(fromDocument.UserId), "from");
        Assert.That(fromText.Scopes, Is.EquivalentTo(fromDocument.Scopes), "scopes");
        Assert.That(fromText.Body, Is.EqualTo(fromDocument.Body), "body");
        Assert.That(fromText.BodyElement.ValueKind, Is.EqualTo(fromDocument.BodyElement.ValueKind), "kind of the body");
        Assert.That(fromText.HeaderElement.ValueKind, Is.EqualTo(fromDocument.HeaderElement.ValueKind), "kind of the headers");
        if (fromDocument.HeaderElement.ValueKind == JsonValueKind.Object)
        {
            Assert.That(fromText.HeaderElement.GetRawText(), Is.EqualTo(fromDocument.HeaderElement.GetRawText()), "headers");
        }

        Assert.That(fromText.Headers, Is.EquivalentTo(fromDocument.Headers), "headers");
    }

    // a field that is there twice: the last one counts, and what an earlier one holds does not matter. That is
    // what JsonElement.TryGetProperty does, which the overload that takes a document reads with.
    [TestCase("{\"id\":\"one\",\"id\":5}")]
    [TestCase("{\"id\":5,\"id\":\"one\"}")]
    [TestCase("{\"id\":1.5,\"id\":2}")]
    [TestCase("{\"id\":1,\"status\":\"bad\",\"status\":200}")]
    [TestCase("{\"id\":1,\"status\":200,\"status\":\"bad\"}")]
    [TestCase("{\"id\":1,\"path\":5,\"path\":\"micro_x/Do\"}")]
    [TestCase("{\"id\":1,\"path\":\"micro_x/Do\",\"path\":5}")]
    [TestCase("{\"id\":1,\"path\":\"first\",\"path\":null}")]
    [TestCase("{\"id\":1,\"method\":[],\"method\":\"post\"}")]
    [TestCase("{\"id\":1,\"method\":\"post\",\"method\":{}}")]
    [TestCase("{\"id\":1,\"from\":12,\"from\":\"nobody\"}")]
    [TestCase("{\"id\":1,\"from\":\"nobody\",\"from\":12}")]
    [TestCase("{\"id\":1,\"from\":12,\"from\":1.5}")]
    [TestCase("{\"id\":1,\"from\":12,\"from\":null}")]
    [TestCase("{\"id\":1,\"scopes\":[\"a\",\"b\"],\"scopes\":\"*\"}")]
    [TestCase("{\"id\":1,\"scopes\":\"*\",\"scopes\":[\"a\",\"b\"]}")]
    [TestCase("{\"id\":1,\"scopes\":[\"a\"],\"scopes\":[]}")]
    [TestCase("{\"id\":1,\"scopes\":[1],\"scopes\":[\"ok\"]}")]
    [TestCase("{\"id\":1,\"scopes\":[\"ok\"],\"scopes\":[1]}")]
    [TestCase("{\"id\":1,\"scopes\":[\"ok\"],\"scopes\":[[\"nested\"]]}")]
    [TestCase("{\"id\":1,\"headers\":{\"a\":\"b\"},\"headers\":[]}")]
    [TestCase("{\"id\":1,\"headers\":[],\"headers\":{\"a\":\"b\"}}")]
    [TestCase("{\"id\":1,\"headers\":{\"a\":\"b\"},\"headers\":{\"c\":\"d\"}}")]
    [TestCase("{\"id\":1,\"body\":{\"a\":1},\"body\":\"text\"}")]
    [TestCase("{\"id\":1,\"body\":\"text\",\"body\":{\"a\":1}}")]
    [TestCase("{\"id\":1,\"body\":{\"a\":1},\"body\":null}")]
    [TestCase("{\"status\":200}")]
    [TestCase("[1,2]")]
    [TestCase("\"text\"")]
    [TestCase("{\"id\":3000000000}")]
    [TestCase("{\"id\":1,\"from\":99999999999999999999}")]
    public void GivesWhatTheDocumentOverloadGives(string message)
    {
        MicroserviceRequestContext fromDocument = null;
        Exception documentFailure = null;
        using (var document = JsonDocument.Parse(message))
        {
            try
            {
                document.TryBuildRequestContext(Args, out fromDocument);
            }
            catch (Exception e)
            {
                documentFailure = e;
            }
        }

        if (documentFailure != null)
        {
            Assert.That(() => Build(message), Throws.TypeOf(documentFailure.GetType()), documentFailure.Message);
            return;
        }

        AssertSameContext(Build(message), fromDocument);
    }

    [Test]
    public void ADocumentThatWasParsedWithOptionsOfItsOwnIsReadAsItIs()
    {
        const string message = "{ /* who */ \"id\": 7, \"from\": 12, \"scopes\": [\"a\", \"b\",], \"body\": {\"n\": [1, 2,],}, }";
        var options = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

        using var document = JsonDocument.Parse(message, options);
        Assert.That(document.TryBuildRequestContext(Args, out var context), Is.True);

        Assert.That(context.Id, Is.EqualTo(7));
        Assert.That(context.UserId, Is.EqualTo(12));
        Assert.That(context.Scopes, Is.EquivalentTo(new[] { "a", "b" }));
        Assert.That(context.BodyElement.GetProperty("n").GetArrayLength(), Is.EqualTo(2));
    }

    /// <summary>
    /// A connection that only knows documents, as one written before OnRawMessage existed.
    /// </summary>
    private sealed class DocumentConnection : IConnection
    {
        private Action<IConnection, JsonDocument, long, System.Diagnostics.Stopwatch> _onMessage;

        public void Receive(JsonDocument document) => _onMessage(this, document, 1, null);

        public IConnection OnMessage(Action<IConnection, JsonDocument, long, System.Diagnostics.Stopwatch> onMessage)
        {
            _onMessage = onMessage;
            return this;
        }

        public IConnection OnMessage(Action<IConnection, JsonDocument, long> onMessage) =>
            OnMessage((connection, document, number, _) => onMessage(connection, document, number));

        public IConnection Connect() => this;
        public System.Threading.Tasks.Task Close() => System.Threading.Tasks.Task.CompletedTask;
        public System.Threading.Tasks.Task SendMessage(string message, System.Diagnostics.Stopwatch sw = null) => System.Threading.Tasks.Task.CompletedTask;
        public System.Threading.Tasks.Task SendBinaryMessage(byte[] data, System.Diagnostics.Stopwatch sw = null) => System.Threading.Tasks.Task.CompletedTask;
        public IConnection OnConnect(Action<IConnection> onConnect) => this;
        public IConnection OnDisconnect(Action<IConnection, bool> onDisconnect) => this;
        public System.Net.WebSockets.WebSocketState State => System.Net.WebSockets.WebSocketState.Open;
    }

    [Test]
    public void AConnectionThatOnlyKnowsDocumentsHandsOverTheTextItReceived()
    {
        const string message = "{\"id\":7,\"body\":{\"text\":\"a \\u00e9 \\/ \\\"q\\\"\",\"n\":1.50}}";
        IConnection connection = new DocumentConnection();
        byte[] received = null;
        connection.OnRawMessage((_, text, _, _) => received = text.ToArray());

        using (var document = JsonDocument.Parse(message))
        {
            ((DocumentConnection)connection).Receive(document);
        }

        // the text itself: the body reads exactly as it was sent.
        Assert.That(Encoding.UTF8.GetString(received), Is.EqualTo(message));
    }

    [Test]
    public void AConnectionThatParsesWithOptionsOfItsOwnStillGivesAMessageThatCanBeRead()
    {
        const string message = "{ // a comment\n \"id\": 7, \"from\": 12, \"body\": {\"n\": [1, 2,], \"name\": \"\u017c\u00f3\u0142w\"}, }";
        var options = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
        IConnection connection = new DocumentConnection();
        MicroserviceRequestContext fromText = null;
        connection.OnRawMessage((_, text, _, _) => RequestContextExtensions.TryBuildRequestContext(text, Args, out fromText));

        using var document = JsonDocument.Parse(message, options);
        ((DocumentConnection)connection).Receive(document);
        document.TryBuildRequestContext(Args, out var fromDocument);

        Assert.That(fromText, Is.Not.Null);
        Assert.That(fromText.Id, Is.EqualTo(7));
        Assert.That(fromText.UserId, Is.EqualTo(12));
        Assert.That(fromText.BodyElement.GetProperty("n").GetArrayLength(), Is.EqualTo(2));
        Assert.That(fromText.BodyElement.GetProperty("name").GetString(), Is.EqualTo("\u017c\u00f3\u0142w"));
        Assert.That(fromText.BodyElement.GetProperty("name").GetString(), Is.EqualTo(fromDocument.BodyElement.GetProperty("name").GetString()));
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

    // The reviewer's cases on beamable/BeamableProduct#5030: a root that is not an object, in text that is not
    // JSON. It is the text that is wrong, so the connection ends, as it did when every message was parsed first.
    [TestCase("[")]
    [TestCase("[1,")]
    [TestCase("true extra")]
    [TestCase("[1,2] [3]")]
    [TestCase("\"open")]
    [TestCase("1 2")]
    [TestCase("nul")]
    [TestCase("[1,2]}")]
    [TestCase("   ")]
    [TestCase("\n\t")]
    public void TextThatIsNotJson_IsNotJson_WhateverItsRootIs(string message)
    {
        Assert.That(() => JsonDocument.Parse(message), Throws.InstanceOf<JsonException>());
        Assert.That(() => Build(message), Throws.InstanceOf<JsonException>());
    }

    // JSON of another shape is not a reason to end the connection: it is refused and logged, as before.
    [TestCase("[1,2]")]
    [TestCase(" [ ] ")]
    [TestCase("[[[{\"id\":1}]]]")]
    [TestCase("true")]
    [TestCase("null")]
    [TestCase("\"x\"")]
    [TestCase("1")]
    [TestCase("-1.5e3 ")]
    public void JsonThatIsNotAnObject_IsTheWrongShape_AndNotInvalid(string message)
    {
        using (var document = JsonDocument.Parse(message))
        {
            Assert.That(() => document.TryBuildRequestContext(Args, out _), Throws.TypeOf<InvalidOperationException>());
        }

        Assert.That(() => Build(message), Throws.TypeOf<InvalidOperationException>());
    }

    private static bool DocumentParserRefuses(byte[] message)
    {
        try
        {
            using var document = JsonDocument.Parse(message);
            return false;
        }
        catch (JsonException)
        {
            return true;
        }
    }

    private static bool EnvelopeReaderRefuses(byte[] message)
    {
        try
        {
            RequestContextExtensions.TryBuildRequestContext(message, Args, out _);
            return false;
        }
        catch (JsonException)
        {
            return true;
        }
        catch (Exception)
        {
            // the wrong shape, no id, an id that is not a number: JSON, and not a reason to end the connection.
            return false;
        }
    }

    private static readonly string[] WholeMessages =
    {
        "{\"id\":7,\"method\":\"post\",\"path\":\"micro_x/Do\",\"from\":1790312345678901,\"scopes\":[\"*\",\"a.b\"]," +
        "\"headers\":{\"traceparent\":\"00-aa-bb-01\"},\"body\":{\"payload\":\"[1,\\\"two\\\"]\",\"n\":[1,-2.5e3,true,false,null,{}]},\"extra\":{\"x\":[1]}}",
        " { \"id\" : 4 , \"status\" : 200 , \"body\" : \"a \\u00e9 \\ud83d\\ude00 \\n text\" } ",
        "{\"body\":{\"\u017c\u00f3\u0142w\":\"\ud83d\udc22\"},\"status\":200,\"id\":4}",
        "[{\"id\":1},[2,3],\"four\",5.0e-1,null]",
        "\"just a \\\"string\\\" \\u0041\"",
        "-12.5e+3",
        "true",
        "null",
    };

    /// <summary>
    /// The connection ends on text that is not JSON, and only on that. What is JSON was decided by
    /// <see cref="JsonDocument.Parse(ReadOnlyMemory{byte}, JsonDocumentOptions)"/> before; every message that is
    /// cut short anywhere, and every message with one byte changed, is decided the same way now.
    /// </summary>
    [Test]
    public void TheEnvelopeReaderRefusesExactlyWhatTheDocumentParserRefuses()
    {
        int checkedCount = 0;
        void Check(byte[] message, string what)
        {
            if (message.Length == 0)
            {
                // the connection does not hand over an empty message.
                return;
            }

            checkedCount++;
            Assert.That(EnvelopeReaderRefuses(message), Is.EqualTo(DocumentParserRefuses(message)),
                what + ": " + Encoding.UTF8.GetString(message) + " [" + BitConverter.ToString(message) + "]");
        }

        byte[] replacements = Encoding.ASCII.GetBytes("{}[]\",:\\ 0-.eEtn/x\u0001");
        foreach (var whole in WholeMessages)
        {
            var bytes = Encoding.UTF8.GetBytes(whole);
            for (int length = 0; length <= bytes.Length; length++)
            {
                Check(bytes.AsSpan(0, length).ToArray(), "cut at " + length);
            }

            for (int at = 0; at < bytes.Length; at++)
            {
                foreach (byte replacement in replacements.Concat(new byte[] { 0x80, 0xFF }))
                {
                    var changed = (byte[])bytes.Clone();
                    changed[at] = replacement;
                    Check(changed, "byte " + at + " changed");
                }

                var without = bytes.Take(at).Concat(bytes.Skip(at + 1)).ToArray();
                Check(without, "byte " + at + " removed");
            }

            Check(bytes.Concat(Encoding.ASCII.GetBytes(" x")).ToArray(), "text after");
            Check(bytes.Concat(bytes).ToArray(), "twice");
            Check(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(bytes).ToArray(), "byte order mark");
        }

        Assert.That(checkedCount, Is.GreaterThan(9000));
    }

    private static IEnumerable<TestCaseData> OddText()
    {
        string Nested(int depth, string open, string close, string inner) =>
            string.Concat(Enumerable.Repeat(open, depth)) + inner + string.Concat(Enumerable.Repeat(close, depth));

        TestCaseData Named(string name, byte[] bytes) => new TestCaseData(bytes).SetName("OddText(" + name + ")");
        TestCaseData Text(string name, string text) => Named(name, Encoding.UTF8.GetBytes(text));

        // the deepest JSON a parser with default options takes is 64 levels, counted from the root.
        yield return Text("body 63 deep", "{\"id\":1,\"body\":" + Nested(62, "[", "]", "1") + "}");
        yield return Text("body 64 deep", "{\"id\":1,\"body\":" + Nested(63, "[", "]", "1") + "}");
        yield return Text("body 65 deep", "{\"id\":1,\"body\":" + Nested(64, "[", "]", "1") + "}");
        yield return Text("body 300 deep", "{\"id\":1,\"body\":" + Nested(300, "[", "]", "1") + "}");
        yield return Text("objects 64 deep", "{\"id\":1,\"body\":" + Nested(63, "{\"a\":", "}", "1") + "}");
        yield return Text("objects 65 deep", "{\"id\":1,\"body\":" + Nested(64, "{\"a\":", "}", "1") + "}");
        yield return Text("array 64 deep", Nested(64, "[", "]", "1"));
        yield return Text("array 65 deep", Nested(65, "[", "]", "1"));
        yield return Text("unknown field 65 deep", "{\"id\":1,\"other\":" + Nested(64, "[", "]", "1") + "}");
        yield return Text("headers 65 deep", "{\"id\":1,\"headers\":" + Nested(64, "{\"a\":", "}", "1") + "}");

        yield return Text("line comment", "{\"id\":1 // one\n}");
        yield return Text("block comment", "{/* who */\"id\":1}");
        yield return Text("comment before", "/* who */{\"id\":1}");
        yield return Text("comment after", "{\"id\":1}// done");
        yield return Text("trailing comma in object", "{\"id\":1,}");
        yield return Text("trailing comma in array", "{\"id\":1,\"body\":[1,]}");
        yield return Text("trailing comma in root array", "[1,]");
        yield return Text("single quotes", "{'id':1}");
        yield return Text("name without quotes", "{id:1}");
        yield return Text("NaN", "{\"id\":1,\"body\":NaN}");
        yield return Text("Infinity", "{\"id\":1,\"body\":-Infinity}");
        yield return Text("leading zero", "{\"id\":01}");
        yield return Text("plus sign", "{\"id\":+1}");
        yield return Text("hex", "{\"id\":0x10}");
        yield return Text("point without digits", "{\"id\":1.}");
        yield return Text("exponent without digits", "{\"id\":1e}");
        yield return Text("huge number", "{\"id\":1,\"body\":1e999999}");
        yield return Text("long number", "{\"id\":1,\"body\":" + new string('9', 5000) + "}");
        yield return Text("tab in string", "{\"id\":1,\"body\":\"a\tb\"}");
        yield return Text("newline in string", "{\"id\":1,\"body\":\"a\nb\"}");
        yield return Text("bad escape", "{\"id\":1,\"body\":\"\\q\"}");
        yield return Text("short unicode escape", "{\"id\":1,\"body\":\"\\u12\"}");
        yield return Text("lone high surrogate escape", "{\"id\":1,\"body\":\"\\ud83d\"}");
        yield return Text("lone low surrogate escape", "{\"id\":1,\"body\":\"\\ude00\"}");
        yield return Text("lone surrogate escape in path", "{\"id\":1,\"path\":\"\\ud83d\"}");
        yield return Text("lone surrogate escape in a name", "{\"id\":1,\"\\ud83d\":1}");
        yield return Text("null character escape", "{\"id\":1,\"body\":\"\\u0000\"}");
        yield return Text("two objects", "{\"id\":1}{\"id\":2}");
        yield return Text("two objects on two lines", "{\"id\":1}\n{\"id\":2}");
        yield return Text("missing colon", "{\"id\" 1}");
        yield return Text("missing comma", "{\"id\":1 \"status\":2}");
        yield return Text("name only", "{\"id\"}");
        yield return Text("number as name", "{1:1}");
        yield return Text("empty name", "{\"\":1,\"id\":1}");
        yield return Text("null character after", "{\"id\":1}\0");
        yield return Text("form feed between", "{\f\"id\":1}");
        yield return Text("no-break space between", "{\u00a0\"id\":1}");
        yield return Text("only a minus", "-");
        yield return Text("True", "True");
        yield return Text("empty object", "{}");
        yield return Text("empty string", "\"\"");

        yield return Named("byte order mark", new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("{\"id\":1}")).ToArray());
        yield return Named("utf-16 text", Encoding.Unicode.GetBytes("{\"id\":1}"));
        yield return Named("invalid utf-8 in body", new byte[] { (byte)'{', (byte)'"', (byte)'i', (byte)'d', (byte)'"', (byte)':', (byte)'1', (byte)',', (byte)'"', (byte)'b', (byte)'o', (byte)'d', (byte)'y', (byte)'"', (byte)':', (byte)'"', 0xFF, 0xFE, (byte)'"', (byte)'}' });
        yield return Named("invalid utf-8 in path", new byte[] { (byte)'{', (byte)'"', (byte)'i', (byte)'d', (byte)'"', (byte)':', (byte)'1', (byte)',', (byte)'"', (byte)'p', (byte)'a', (byte)'t', (byte)'h', (byte)'"', (byte)':', (byte)'"', 0xC3, 0x28, (byte)'"', (byte)'}' });
        yield return Named("invalid utf-8 in a name", new byte[] { (byte)'{', (byte)'"', 0xC3, 0x28, (byte)'"', (byte)':', (byte)'1', (byte)',', (byte)'"', (byte)'i', (byte)'d', (byte)'"', (byte)':', (byte)'1', (byte)'}' });
        yield return Named("cut utf-8 sequence", new byte[] { (byte)'{', (byte)'"', (byte)'i', (byte)'d', (byte)'"', (byte)':', (byte)'1', (byte)',', (byte)'"', (byte)'b', (byte)'"', (byte)':', (byte)'"', 0xE2, 0x82, (byte)'"', (byte)'}' });
        yield return Named("invalid utf-8 outside a string", new byte[] { (byte)'{', 0xFF, (byte)'"', (byte)'i', (byte)'d', (byte)'"', (byte)':', (byte)'1', (byte)'}' });
    }

    [TestCaseSource(nameof(OddText))]
    public void OddText_IsRefusedWhenTheDocumentParserRefusesIt(byte[] message)
    {
        Assert.That(EnvelopeReaderRefuses(message), Is.EqualTo(DocumentParserRefuses(message)));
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
