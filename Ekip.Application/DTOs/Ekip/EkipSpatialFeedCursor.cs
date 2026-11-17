using System.Text.Json.Serialization;

namespace Ekip.Application.DTOs.Ekip;

public readonly record struct EkipSpatialFeedCursor(
    [property: JsonRequired] double DistanceMeters,
    [property: JsonRequired] Guid Id);