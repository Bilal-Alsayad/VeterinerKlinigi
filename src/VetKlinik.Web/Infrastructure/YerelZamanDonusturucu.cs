using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VetKlinik.Web.Infrastructure;

// API'de randevu saatleri "yyyy-MM-ddTHH:mm" yazılır (saat dilimi yok, klinikteki yerel saat).
public class YerelZamanDonusturucu : JsonConverter<DateTime>
{
    private const string Bicim = "yyyy-MM-ddTHH:mm";

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var metin = reader.GetString();
        if (DateTime.TryParseExact(metin, Bicim, CultureInfo.InvariantCulture, DateTimeStyles.None, out var zaman))
        {
            return zaman;
        }

        throw new JsonException("Tarih 'yyyy-MM-ddTHH:mm' biçiminde olmalı (örn. 2026-12-14T10:00).");
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(Bicim, CultureInfo.InvariantCulture));
}
