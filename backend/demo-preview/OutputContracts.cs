using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Sellevate.Demo.Infrastructure;

namespace Sellevate.Demo;

internal static class OutputContracts
{
    public static readonly JsonSerializerOptions Russian = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic, UnicodeRanges.GeneralPunctuation),
    };

    public static OutputShape Sources { get; } = OutputShape.Of("""
        {"type":"object","additionalProperties":false,"required":["answer","sources"],
         "properties":{"answer":{"type":"string"},"sources":{"type":"array","items":{"type":"string"}}}}
        """);

    public static OutputShape Review { get; } = OutputShape.Of("""
        {"type":"object","additionalProperties":false,"required":["summary","next","criteria"],"properties":{
          "summary":{"type":"string"},"next":{"type":"string"},
          "criteria":{"type":"array","minItems":6,"maxItems":6,"items":{
            "type":"object","additionalProperties":false,"required":["met","turn","reason"],
            "properties":{"met":{"type":"boolean"},"turn":{"type":"integer"},"reason":{"type":"string"}}}}}}
        """);

    public static OutputShape Feedback { get; } = OutputShape.Of("""
        {"type":"object","additionalProperties":false,"required":["passed","advice","alternative"],
         "properties":{"passed":{"type":"boolean"},"advice":{"type":"string"},"alternative":{"type":"string"}}}
        """);
}
