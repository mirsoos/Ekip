using Ekip.Application.Contracts;

namespace Ekip.Application.DTOs.Ekip;
public sealed record EkipMembersResultDto(
    bool IsDetailsPrivate,
    bool CanViewMembers,
    int ApprovedMembersCount,
    int? MaxMembers,
    CursorPagedResult<EkipMemberItemDto> Members);