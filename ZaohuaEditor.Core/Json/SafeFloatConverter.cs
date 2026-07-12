using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZaohuaEditor.Core.Json;

/// <summary>
/// 容错 float 转换器，将 Infinity / -Infinity / NaN 等非标准 JSON 值映射为 float 极值。
/// </summary>
public class SafeFloatConverter : JsonConverter<float>
{
    public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Number => ReadNumber(ref reader),
            JsonTokenType.String => ReadString(ref reader),
            JsonTokenType.Null => 0f,
            JsonTokenType.True => 1f,
            JsonTokenType.False => 0f,
            _ => 0f
        };
    }

    private static float ReadNumber(ref Utf8JsonReader reader)
    {
        if (reader.TryGetSingle(out var f))
            return f;
        if (reader.TryGetDouble(out var d))
            return (float)d;
        return 0f;
    }

    private static float ReadString(ref Utf8JsonReader reader)
    {
        var s = reader.GetString() ?? "";
        if (s.Equals("Infinity", StringComparison.OrdinalIgnoreCase))
            return float.PositiveInfinity;
        if (s.Equals("-Infinity", StringComparison.OrdinalIgnoreCase))
            return float.NegativeInfinity;
        if (s.Equals("NaN", StringComparison.OrdinalIgnoreCase))
            return float.NaN;
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
            return f;
        return 0f;
    }

    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
    {
        if (float.IsPositiveInfinity(value))
            writer.WriteRawValue("Infinity", skipInputValidation: true);
        else if (float.IsNegativeInfinity(value))
            writer.WriteRawValue("-Infinity", skipInputValidation: true);
        else if (float.IsNaN(value))
            writer.WriteRawValue("NaN", skipInputValidation: true);
        else
            writer.WriteNumberValue(value);
    }
}
