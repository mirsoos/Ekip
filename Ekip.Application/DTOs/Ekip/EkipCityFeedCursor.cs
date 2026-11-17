using System.Text.Json.Serialization;

namespace Ekip.Application.DTOs.Ekip;

public readonly record struct EkipCityFeedCursor(
    [property: JsonRequired] DateTime EventDateTimeUtc,
    [property: JsonRequired] Guid Id);