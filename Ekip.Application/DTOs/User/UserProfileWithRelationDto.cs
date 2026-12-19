using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;
public sealed record UserProfileWithRelationDto(
    UserProfileDto Profile,
    ViewerRelationStatus RelationStatus);