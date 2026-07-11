using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZaohuaEditor.Core.Json;

/// <summary>
/// 用于 int 类型的 JSON 转换器，通过返回 0 来优雅处理空字符串、null 标记和非数字值。
/// </summary>
public class SafeIntConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Number => ReadNumber(ref reader),
            JsonTokenType.String => int.TryParse(reader.GetString(), out var n) ? n : 0,
            JsonTokenType.Null => 0,
            JsonTokenType.True => 1,
            JsonTokenType.False => 0,
            _ => 0
        };
    }

    private static int ReadNumber(ref Utf8JsonReader reader)
    {
        if (reader.TryGetInt32(out var n))
            return n;

        // Handle floating-point or out-of-range numbers
        if (reader.TryGetDouble(out var d))
            return (int)Math.Round(d);

        return 0;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value);
    }
}
