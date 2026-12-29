using Ekip.Api.Grpc.User;
using Ekip.Application.DTOs.User;
using Ekip.Application.Features.User.Commands.ChangePassword;
using Ekip.Application.Features.User.Commands.ChangeUsername;
using Ekip.Application.Features.User.Commands.CompleteOAuthRegistration;
using Ekip.Application.Features.User.Commands.CompleteOnboarding;
using Ekip.Application.Features.User.Commands.CompleteOnboardingTour;
using Ekip.Application.Features.User.Commands.CompleteTwoFactorLogin;
using Ekip.Application.Features.User.Commands.LinkOAuthProvider;
using Ekip.Application.Features.User.Commands.LoginWithOAuth;
using Ekip.Application.Features.User.Commands.LoginWithOtp;
using Ekip.Application.Features.User.Commands.LoginWithPassword;
using Ekip.Application.Features.User.Commands.Logout;
using Ekip.Application.Features.User.Commands.RefreshToken;
using Ekip.Application.Features.User.Commands.RegisterUser;
using Ekip.Application.Features.User.Commands.RequestOtp;
using Ekip.Application.Features.User.Commands.RequestTwoFactorOtp;
using Ekip.Application.Features.User.Commands.ResetPasswordWithOtp;
using Ekip.Application.Features.User.Commands.RevokeSession;
using Ekip.Application.Features.User.Commands.SetMoodWidget;
using Ekip.Application.Features.User.Commands.SetTwoFactorWithOtp;
using Ekip.Application.Features.User.Commands.SubmitFaceVerification;
using Ekip.Application.Features.User.Commands.UnlinkOAuthProvider;
using Ekip.Application.Features.User.Commands.UpdateDevicePushToken;
using Ekip.Application.Features.User.Commands.UpdateProfileDetails;
using Ekip.Application.Features.User.Commands.UpdateProfileMedia;
using Ekip.Application.Features.User.Commands.UpdateProfilePrivacy;
using Ekip.Application.Features.User.Commands.UpdateUserInterests;
using Ekip.Application.Features.User.Commands.UpdateUserSocialLinks;
using Ekip.Application.Features.User.Commands.VerifyRegisterOtp;
using Ekip.Application.Features.User.Queries.CheckUsernameAvailability;
using Ekip.Application.Features.User.Queries.GetLinkedOAuthProviders;
using Ekip.Application.Features.User.Queries.GetMyAccountOverview;
using Ekip.Application.Features.User.Queries.GetMyFaceVerificationStatus;
using Ekip.Application.Features.User.Queries.GetMyProfile;
using Ekip.Application.Features.User.Queries.GetSecuritySettings;
using Ekip.Application.Features.User.Queries.GetUserActiveSessions;
using Ekip.Application.Features.User.Queries.GetUserProfile;
using Ekip.Application.Features.User.Queries.SearchUsers;
using Ekip.Domain.Enums.User;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using System.Globalization;

namespace Ekip.Api.gRPC.Services;

public sealed class UserGrpcService(ISender sender) : UserGrpc.UserGrpcBase
{
    public override async Task<RegisterUserGrpcResponse> RegisterUser(
        RegisterUserGrpcRequest request,
        ServerCallContext context)
    {
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var birthDate = DateOnly.TryParseExact(
            request.BirthDate,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedDate)
            ? parsedDate
            : default;

        Guid? cityId = null;
        if (request.HasCityId && !string.IsNullOrWhiteSpace(request.CityId))
        {
            cityId = Guid.TryParse(request.CityId, out var parsedCityId)
                ? parsedCityId
                : Guid.Empty;
        }

        var command = new RegisterUserCommand(
            IdempotencyKey: idempotencyKey,
            Username: request.Username,
            Password: request.Password,
            FirstName: request.FirstName,
            LastName: request.LastName,
            UserGender: (Gender)request.UserGender,
            BirthDate: birthDate,
            Email: request.HasEmail ? request.Email : null,
            PhoneNumber: request.HasPhoneNumber ? request.PhoneNumber : null,
            CityId: cityId,
            ReferralCode: request.HasReferralCode ? request.ReferralCode : null,
            EmailVerificationToken: request.HasEmailVerificationToken ? request.EmailVerificationToken : null,
            PhoneVerificationToken: request.HasPhoneVerificationToken ? request.PhoneVerificationToken : null);

        var result = await sender.Send(command, context.CancellationToken);
        var userId = result.GetValueOrThrowRpc();

        return new RegisterUserGrpcResponse
        {
            UserId = userId.ToString("D")
        };
    }

    [Authorize]
    public override async Task<MyProfileGrpcResponse> GetMyProfile(GetMyProfileGrpcRequest request, ServerCallContext context)
    {
        var id = context.GetAuthenticatedUserId();
        var details = (await sender.Send(new GetMyProfileQuery(id), context.CancellationToken)).GetValueOrThrowRpc();
        var result = new MyProfileGrpcResponse
        {
            Profile = await GetUserProfile(new GetUserProfileGrpcRequest { UserId = id.ToString("D") }, context),
            HasCompletedTour = details.Completed
        };
        if (details.Email is not null) result.Email = details.Email;
        if (details.Phone is not null) result.PhoneNumber = details.Phone;
        if (details.ActivePlan is not null) result.ActivePlanCode = details.ActivePlan;
        return result;
    }

    [Authorize]
    public override async Task<CompleteOnboardingGrpcResponse> CompleteOnboarding(
        CompleteOnboardingGrpcRequest request, ServerCallContext context)
    {
        var result = await sender.Send(new CompleteOnboardingCommand(context.GetAuthenticatedUserId()), context.CancellationToken);
        result.EnsureSuccess();
        return new CompleteOnboardingGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<UserProfileGrpcResponse> GetUserProfile(
        GetUserProfileGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();
        var targetUserId = Guid.TryParse(request.UserId, out var parsedUserId)
            ? parsedUserId
            : Guid.Empty;

        var result = await sender.Send(new GetUserProfileQuery(viewerUserId, targetUserId), context.CancellationToken);
        var profileWithRelation = result.GetValueOrThrowRpc();
        var dto = profileWithRelation.Profile;

        var response = new UserProfileGrpcResponse
        {
            UserId = dto.UserId.ToString("D"),
            Username = dto.Username,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            UserGender = (int)dto.UserGender,
            BirthDate = profileWithRelation.RelationStatus == ViewerRelationStatus.Self
                ? dto.BirthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : string.Empty,
            IsFaceVerified = dto.IsFaceVerified,
            IsNationalIdVerified = dto.IsNationalIdVerified,
            IsSearchable = dto.IsSearchable,
            ShowContacts = dto.ShowContacts,
            ShowLastSeen = dto.ShowLastSeen,
            TotalXp = dto.TotalXp,
            CurrentLevel = dto.CurrentLevel,
            NextLevelXp = dto.NextLevelXp,
            PublicScore = (double)dto.PublicScore,
            RatingsCount = dto.RatingsCount,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.CreatedAtUtc, DateTimeKind.Utc)),
            ViewerRelationStatus = (ViewerRelationStatusGrpc)(int)profileWithRelation.RelationStatus
        };

        if (dto.CityName is not null) response.CityName = dto.CityName;
        if (dto.CityId.HasValue)
            response.CityId = dto.CityId.Value.ToString("D");

        if (dto.AvatarAssetId.HasValue)
            response.AvatarAssetId = dto.AvatarAssetId.Value.ToString("D");

        if (dto.BannerAssetId.HasValue)
            response.BannerAssetId = dto.BannerAssetId.Value.ToString("D");

        if (dto.Bio is not null)
            response.Bio = dto.Bio;

        if (dto.JobTitle is not null)
            response.JobTitle = dto.JobTitle;

        if (dto.MbtiTypes.HasValue)
            response.MbtiTypes = (int)dto.MbtiTypes.Value;

        if (dto.MoodWidget is not null)
        {
            var mood = new MoodWidgetGrpcDto
            {
                CreatedAtUtc = Timestamp.FromDateTime(
                    DateTime.SpecifyKind(dto.MoodWidget.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (dto.MoodWidget.MoodEmoji is not null)
                mood.MoodEmoji = dto.MoodWidget.MoodEmoji;

            if (dto.MoodWidget.MoodDescription is not null)
                mood.MoodDescription = dto.MoodWidget.MoodDescription;

            if (dto.MoodWidget.MoodColor is not null)
                mood.MoodColor = dto.MoodWidget.MoodColor;

            response.MoodWidget = mood;
        }

        if (dto.LastSeenAtUtc.HasValue)
        {
            response.LastSeenAtUtc = Timestamp.FromDateTime(
                DateTime.SpecifyKind(dto.LastSeenAtUtc.Value, DateTimeKind.Utc));
        }

        foreach (var link in dto.SocialLinks)
        {
            response.SocialLinks.Add(new SocialLinkGrpcDto
            {
                Platform = link.Platform,
                Url = link.Url,
                LinkedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(link.LinkedAtUtc, DateTimeKind.Utc))
            });
        }

        response.Interests.AddRange(dto.Interests);

        return response;
    }

    [Authorize]
    public override async Task<SetMoodWidgetGrpcResponse> SetMoodWidget(
        SetMoodWidgetGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new SetMoodWidgetCommand(
            UserId: userId,
            MoodEmoji: request.HasMoodEmoji ? request.MoodEmoji : null,
            MoodDescription: request.HasMoodDescription ? request.MoodDescription : null,
            MoodColor: request.HasMoodColor ? request.MoodColor : null,
            ClearMood: request.ClearMood);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new SetMoodWidgetGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<UpdateUserSocialLinksGrpcResponse> UpdateUserSocialLinks(
        UpdateUserSocialLinksGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var links = request.SocialLinks
            .Select(s => new SocialLinkInput(s.Platform, s.Url))
            .ToList()
            .AsReadOnly();

        var command = new UpdateUserSocialLinksCommand(userId, links);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateUserSocialLinksGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<UpdateUserInterestsGrpcResponse> UpdateUserInterests(
        UpdateUserInterestsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var interests = request.Interests.ToList().AsReadOnly();

        var command = new UpdateUserInterestsCommand(userId, interests);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateUserInterestsGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<UpdateProfileDetailsGrpcResponse> UpdateProfileDetails(
        UpdateProfileDetailsGrpcRequest request,
        ServerCallContext context)
    {
        var patch = request.Patch ?? throw PatchMask.Invalid("Missing patch.");
        var mask = new PatchMask(request.UpdateMask,
            "first_name", "last_name", "bio", "job_title", "city_id", "mbti_types", "user_gender", "birth_date");
        DateOnly.TryParseExact(patch.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var birth);
        if (request.UpdateMask.Paths.Contains("mbti_types") && patch.HasMbtiTypes &&
            !System.Enum.IsDefined((PersonalMbtiTypes)patch.MbtiTypes)) throw PatchMask.Invalid("Invalid MBTI.");
        var command = new UpdateProfileDetailsCommand(
            UserId: context.GetAuthenticatedUserId(),
            BirthDate: mask.Read("birth_date", patch.HasBirthDate, birth),
            UserGender: mask.Read("user_gender", patch.HasUserGender, (Gender)patch.UserGender),
            FirstName: mask.Read<string>("first_name", patch.HasFirstName, patch.FirstName),
            LastName: mask.Read<string>("last_name", patch.HasLastName, patch.LastName),
            Bio: mask.Read<string?>("bio", patch.HasBio, patch.Bio, nullable: true),
            JobTitle: mask.Read<string?>("job_title", patch.HasJobTitle, patch.JobTitle, nullable: true),
            CityId: mask.Read<Guid?>("city_id", patch.HasCityId, Guid.TryParse(patch.CityId, out var city) ? city : Guid.Empty, nullable: true),
            MbtiTypes: mask.Read<PersonalMbtiTypes?>("mbti_types", patch.HasMbtiTypes, (PersonalMbtiTypes)patch.MbtiTypes, nullable: true));
        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateProfileDetailsGrpcResponse { Success = true };
    }

    public override async Task<AuthTokensGrpcResponse> Login(
        LoginGrpcRequest request,
        ServerCallContext context)
    {
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null);

        var command = new LoginWithPasswordCommand(
            IdentifierType: (LoginIdentifierType)request.IdentifierType,
            Identifier: request.Identifier,
            Password: request.Password,
            DeviceId: request.DeviceId,
            DeviceType: (DeviceType)request.DeviceType,
            DeviceName: request.HasDeviceName ? request.DeviceName : null,
            AppVersion: request.HasAppVersion ? request.AppVersion : null,
            FcmPushToken: request.HasFcmPushToken ? request.FcmPushToken : null,
            IpAddress: ipAddress);

        var result = await sender.Send(command, context.CancellationToken);
        var login = result.GetValueOrThrowRpc();
        return login.Challenge is { } challenge
            ? new AuthTokensGrpcResponse { TwoFactorChallenge = MapChallenge(challenge) }
            : MapAuthTokens(login.Tokens!);
    }

    private static TwoFactorChallengeGrpc MapChallenge(TwoFactorChallengeDto challenge) => new()
    {
        ChallengeToken = challenge.Token,
        Channel = (int)challenge.Channel,
        ExpiresAtUtc = Timestamp.FromDateTime(challenge.Dispatch.ExpiresAtUtc),
        ResendAvailableAtUtc = Timestamp.FromDateTime(challenge.Dispatch.ResendAvailableAtUtc)
    };

    public override async Task<AuthTokensGrpcResponse> CompleteTwoFactorLogin(
        CompleteTwoFactorLoginGrpcRequest request, ServerCallContext context)
    {
        var result = await sender.Send(new CompleteTwoFactorLoginCommand(
            request.ChallengeToken, request.Code, request.DeviceId), context.CancellationToken);
        return MapAuthTokens(result.GetValueOrThrowRpc());
    }

    public override async Task<CheckUsernameAvailabilityGrpcResponse> CheckUsernameAvailability(
        CheckUsernameAvailabilityGrpcRequest request, ServerCallContext context)
    {
        var result = await sender.Send(new CheckUsernameAvailabilityQuery(request.Username), context.CancellationToken);
        return new CheckUsernameAvailabilityGrpcResponse { Available = result.GetValueOrThrowRpc() };
    }

    [Authorize]
    public override async Task<SecuritySettingsGrpcResponse> GetSecuritySettings(
        GetSecuritySettingsGrpcRequest request, ServerCallContext context)
    {
        var result = await sender.Send(new GetSecuritySettingsQuery(context.GetAuthenticatedUserId()), context.CancellationToken);
        var settings = result.GetValueOrThrowRpc();
        return new SecuritySettingsGrpcResponse
        {
            TwoFactorEnabled = settings.TwoFactorEnabled,
            HasPhone = settings.HasPhone,
            HasEmail = settings.HasEmail
        };
    }

    public override async Task<AuthTokensGrpcResponse> RefreshToken(
        RefreshTokenGrpcRequest request,
        ServerCallContext context)
    {
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null);

        var command = new RefreshTokenCommand(
            RefreshToken: request.RefreshToken,
            IpAddress: ipAddress);

        var result = await sender.Send(command, context.CancellationToken);
        var tokens = result.GetValueOrThrowRpc();

        return MapAuthTokens(tokens);
    }

    [Authorize]
    public override async Task<LogoutGrpcResponse> Logout(
        LogoutGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var sessionId = context.GetAuthenticatedSessionId();

        var result = await sender.Send(new LogoutCommand(userId, sessionId), context.CancellationToken);
        result.EnsureSuccess();

        return new LogoutGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<RevokeSessionGrpcResponse> RevokeSession(
        RevokeSessionGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var sessionId = Guid.TryParse(request.SessionId, out var parsedSessionId)
            ? parsedSessionId
            : Guid.Empty;

        var result = await sender.Send(new RevokeSessionCommand(userId, sessionId), context.CancellationToken);
        result.EnsureSuccess();

        return new RevokeSessionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<GetUserActiveSessionsGrpcResponse> GetUserActiveSessions(
        GetUserActiveSessionsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetUserActiveSessionsQuery(
            UserId: userId,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetUserActiveSessionsGrpcResponse
        {
            HasMore = page.HasMore
        };

        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var dto = new UserDeviceSessionGrpcDto
            {
                SessionId = item.SessionId.ToString("D"),
                DeviceId = item.DeviceId,
                DeviceType = (int)item.DeviceType,
                LastActiveAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.LastActiveAtUtc, DateTimeKind.Utc)),
                ExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.ExpiresAtUtc, DateTimeKind.Utc)),
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.DeviceName is not null)
                dto.DeviceName = item.DeviceName;

            if (item.AppVersion is not null)
                dto.AppVersion = item.AppVersion;

            if (item.IpAddress is not null)
                dto.IpAddress = item.IpAddress;

            response.Items.Add(dto);
        }

        return response;
    }

    private static AuthTokensGrpcResponse MapAuthTokens(AuthTokensDto tokens) => new()
    {
        UserId = tokens.UserId.ToString("D"),
        SessionId = tokens.SessionId.ToString("D"),
        AccessToken = tokens.AccessToken,
        AccessTokenExpiresAtUtc = Timestamp.FromDateTime(
            DateTime.SpecifyKind(tokens.AccessTokenExpiresAtUtc, DateTimeKind.Utc)),
        RefreshToken = tokens.RefreshToken,
        RefreshTokenExpiresAtUtc = Timestamp.FromDateTime(
            DateTime.SpecifyKind(tokens.RefreshTokenExpiresAtUtc, DateTimeKind.Utc)),
        TokenVersion = tokens.TokenVersion
    };

    public override async Task<LoginWithOAuthGrpcResponse> LoginWithOAuth(
        LoginWithOAuthGrpcRequest request,
        ServerCallContext context)
    {
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null);

        var command = new LoginWithOAuthCommand(
            Provider: (OAuthProvider)request.Provider,
            IdToken: request.IdToken,
            DeviceId: request.DeviceId,
            DeviceType: (DeviceType)request.DeviceType,
            DeviceName: request.HasDeviceName ? request.DeviceName : null,
            AppVersion: request.HasAppVersion ? request.AppVersion : null,
            FcmPushToken: request.HasFcmPushToken ? request.FcmPushToken : null,
            IpAddress: ipAddress);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new LoginWithOAuthGrpcResponse
        {
            RequiresRegistration = dto.RequiresRegistration
        };

        if (dto.Challenge is not null)
            response.TwoFactorChallenge = MapChallenge(dto.Challenge);

        if (dto.Tokens is not null)
            response.Tokens = MapAuthTokens(dto.Tokens);

        if (dto.RegistrationToken is not null)
            response.RegistrationToken = dto.RegistrationToken;

        if (dto.RegistrationTokenExpiresAtUtc.HasValue)
        {
            response.RegistrationTokenExpiresAtUtc = Timestamp.FromDateTime(
                DateTime.SpecifyKind(dto.RegistrationTokenExpiresAtUtc.Value, DateTimeKind.Utc));
        }

        if (dto.PrefillEmail is not null)
            response.PrefillEmail = dto.PrefillEmail;

        if (dto.PrefillFirstName is not null)
            response.PrefillFirstName = dto.PrefillFirstName;

        if (dto.PrefillLastName is not null)
            response.PrefillLastName = dto.PrefillLastName;

        return response;
    }

    public override async Task<AuthTokensGrpcResponse> CompleteOAuthRegistration(
        CompleteOAuthRegistrationGrpcRequest request,
        ServerCallContext context)
    {
        var birthDate = DateOnly.TryParseExact(
            request.BirthDate,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedDate)
            ? parsedDate
            : default;

        Guid? cityId = null;
        if (request.HasCityId && !string.IsNullOrWhiteSpace(request.CityId))
        {
            cityId = Guid.TryParse(request.CityId, out var parsedCityId)
                ? parsedCityId
                : Guid.Empty;
        }

        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null);

        var command = new CompleteOAuthRegistrationCommand(
            RegistrationToken: request.RegistrationToken,
            Username: request.Username,
            FirstName: request.FirstName,
            LastName: request.LastName,
            UserGender: (Gender)request.UserGender,
            BirthDate: birthDate,
            DeviceId: request.DeviceId,
            DeviceType: (DeviceType)request.DeviceType,
            PhoneVerificationToken: request.HasPhoneVerificationToken ? request.PhoneVerificationToken : null,
            PhoneNumber: request.HasPhoneNumber ? request.PhoneNumber : null,
            CityId: cityId,
            ReferralCode: request.HasReferralCode ? request.ReferralCode : null,
            DeviceName: request.HasDeviceName ? request.DeviceName : null,
            AppVersion: request.HasAppVersion ? request.AppVersion : null,
            FcmPushToken: request.HasFcmPushToken ? request.FcmPushToken : null,
            IpAddress: ipAddress);

        var result = await sender.Send(command, context.CancellationToken);
        var tokens = result.GetValueOrThrowRpc();

        return MapAuthTokens(tokens);
    }

    [Authorize]
    public override async Task<OAuthActionGrpcResponse> LinkOAuthProvider(
        LinkOAuthProviderGrpcRequest request,
        ServerCallContext context)
    {
        var command = new LinkOAuthProviderCommand(
            UserId: context.GetAuthenticatedUserId(),
            Provider: (OAuthProvider)request.Provider,
            IdToken: request.IdToken);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new OAuthActionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<OAuthActionGrpcResponse> UnlinkOAuthProvider(
        UnlinkOAuthProviderGrpcRequest request,
        ServerCallContext context)
    {
        var command = new UnlinkOAuthProviderCommand(
            UserId: context.GetAuthenticatedUserId(),
            Provider: (OAuthProvider)request.Provider);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new OAuthActionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<GetLinkedOAuthProvidersGrpcResponse> GetLinkedOAuthProviders(
        GetLinkedOAuthProvidersGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetLinkedOAuthProvidersQuery(context.GetAuthenticatedUserId());

        var result = await sender.Send(query, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new GetLinkedOAuthProvidersGrpcResponse
        {
            HasPassword = dto.HasPassword
        };

        foreach (var provider in dto.Providers)
        {
            var item = new LinkedOAuthProviderGrpcDto
            {
                Provider = provider.Provider,
                LinkedAtUtc = Timestamp.FromDateTime(
                    DateTime.SpecifyKind(provider.LinkedAtUtc, DateTimeKind.Utc))
            };

            if (provider.Email is not null)
                item.Email = provider.Email;

            response.Providers.Add(item);
        }

        return response;
    }
    public override async Task<OtpDispatchGrpcResponse> RequestOtp(
        RequestOtpGrpcRequest request,
        ServerCallContext context)
    {
        var command = new RequestOtpCommand(
            Purpose: (OtpPurpose)request.Purpose,
            Channel: (OtpChannel)request.Channel,
            Identifier: request.Identifier);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapOtpDispatch(dto);
    }

    public override async Task<VerifyRegisterOtpGrpcResponse> VerifyRegisterOtp(
        VerifyRegisterOtpGrpcRequest request,
        ServerCallContext context)
    {
        var command = new VerifyRegisterOtpCommand(
            Channel: (OtpChannel)request.Channel,
            Identifier: request.Identifier,
            Code: request.Code);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return new VerifyRegisterOtpGrpcResponse
        {
            VerificationToken = dto.VerificationToken,
            ExpiresAtUtc = Timestamp.FromDateTime(
                DateTime.SpecifyKind(dto.ExpiresAtUtc, DateTimeKind.Utc))
        };
    }

    public override async Task<AuthTokensGrpcResponse> LoginWithOtp(
        LoginWithOtpGrpcRequest request,
        ServerCallContext context)
    {
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null);

        var command = new LoginWithOtpCommand(
            Channel: (OtpChannel)request.Channel,
            Identifier: request.Identifier,
            Code: request.Code,
            DeviceId: request.DeviceId,
            DeviceType: (DeviceType)request.DeviceType,
            DeviceName: request.HasDeviceName ? request.DeviceName : null,
            AppVersion: request.HasAppVersion ? request.AppVersion : null,
            FcmPushToken: request.HasFcmPushToken ? request.FcmPushToken : null,
            IpAddress: ipAddress);

        var result = await sender.Send(command, context.CancellationToken);
        var tokens = result.GetValueOrThrowRpc();

        return MapAuthTokens(tokens);
    }

    public override async Task<OtpActionGrpcResponse> ResetPasswordWithOtp(
        ResetPasswordWithOtpGrpcRequest request,
        ServerCallContext context)
    {
        var command = new ResetPasswordWithOtpCommand(
            Channel: (OtpChannel)request.Channel,
            Identifier: request.Identifier,
            Code: request.Code,
            NewPassword: request.NewPassword);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new OtpActionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<OtpDispatchGrpcResponse> RequestTwoFactorOtp(
        RequestTwoFactorOtpGrpcRequest request,
        ServerCallContext context)
    {
        var command = new RequestTwoFactorOtpCommand(
            UserId: context.GetAuthenticatedUserId(),
            Channel: (OtpChannel)request.Channel);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapOtpDispatch(dto);
    }

    [Authorize]
    public override async Task<OtpActionGrpcResponse> SetTwoFactorWithOtp(
        SetTwoFactorWithOtpGrpcRequest request,
        ServerCallContext context)
    {
        var command = new SetTwoFactorWithOtpCommand(
            UserId: context.GetAuthenticatedUserId(),
            Code: request.Code,
            Enable: request.Enable);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new OtpActionGrpcResponse { Success = true };
    }

    private static OtpDispatchGrpcResponse MapOtpDispatch(OtpDispatchResultDto dto) => new()
    {
        ExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.ExpiresAtUtc, DateTimeKind.Utc)),
        ResendAvailableAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.ResendAvailableAtUtc, DateTimeKind.Utc)),
        RetryAfterSeconds = dto.RetryAfterSeconds
    };

    [Authorize]
    public override async Task<UpdateProfileMediaGrpcResponse> UpdateProfileMedia(
        UpdateProfileMediaGrpcRequest request,
        ServerCallContext context)
    {
        var command = new UpdateProfileMediaCommand(
            UserId: context.GetAuthenticatedUserId(),
            AvatarAssetId: ParseOptionalGuid(request.HasAvatarAssetId, request.AvatarAssetId),
            BannerAssetId: ParseOptionalGuid(request.HasBannerAssetId, request.BannerAssetId),
            ClearAvatar: request.ClearAvatar,
            ClearBanner: request.ClearBanner);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateProfileMediaGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<UpdateProfilePrivacyGrpcResponse> UpdateProfilePrivacy(
        UpdateProfilePrivacyGrpcRequest request,
        ServerCallContext context)
    {
        var patch = request.Patch ?? throw PatchMask.Invalid("Missing patch.");
        var mask = new PatchMask(request.UpdateMask,
            "is_searchable", "show_contacts", "show_last_seen");
        var command = new UpdateProfilePrivacyCommand(
            UserId: context.GetAuthenticatedUserId(),
            IsSearchable: mask.Read<bool>("is_searchable", patch.HasIsSearchable, patch.IsSearchable),
            ShowContacts: mask.Read<bool>("show_contacts", patch.HasShowContacts, patch.ShowContacts),
            ShowLastSeen: mask.Read<bool>("show_last_seen", patch.HasShowLastSeen, patch.ShowLastSeen));
        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();
        return new UpdateProfilePrivacyGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<ChangeUsernameGrpcResponse> ChangeUsername(
        ChangeUsernameGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new ChangeUsernameCommand(
                UserId: context.GetAuthenticatedUserId(),
                NewUsername: request.NewUsername),
            context.CancellationToken);

        var updatedUsername = result.GetValueOrThrowRpc();
        return new ChangeUsernameGrpcResponse
        {
            Success = true,
            Username = updatedUsername
        };
    }

    [Authorize]
    public override async Task<ChangePasswordGrpcResponse> ChangePassword(
        ChangePasswordGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new ChangePasswordCommand(
                UserId: context.GetAuthenticatedUserId(),
                CurrentSessionId: context.GetAuthenticatedSessionId(),
                CurrentPassword: request.CurrentPassword,
                NewPassword: request.NewPassword),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();
        return new ChangePasswordGrpcResponse
        {
            Success = true,
            RevokedOtherSessionsCount = dto.RevokedOtherSessionsCount
        };
    }

    [Authorize]
    public override async Task<SearchUsersGrpcResponse> SearchUsers(
        SearchUsersGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new SearchUsersQuery(
                ViewerUserId: context.GetAuthenticatedUserId(),
                Query: request.Query,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.HasPageSize ? request.PageSize : 20),
            context.CancellationToken);

        var paged = result.GetValueOrThrowRpc();
        var response = new SearchUsersGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new SearchUserItemGrpcDto
            {
                UserId = item.UserId.ToString("D"),
                Username = item.Username,
                FirstName = item.FirstName,
                LastName = item.LastName,
                IsFaceVerified = item.IsFaceVerified,
                IsNationalIdVerified = item.IsNationalIdVerified,
                CurrentLevel = item.CurrentLevel
            };

            if (item.AvatarAssetId.HasValue)
                grpcItem.AvatarAssetId = item.AvatarAssetId.Value.ToString("D");

            response.Items.Add(grpcItem);
        }

        return response;
    }

    [Authorize]
    public override async Task<SubmitFaceVerificationGrpcResponse> SubmitFaceVerification(
        SubmitFaceVerificationGrpcRequest request,
        ServerCallContext context)
    {
        var selfieId = Guid.TryParse(request.SelfieMediaAssetId, out var parsed) ? parsed : Guid.Empty;
        var result = await sender.Send(
            new SubmitFaceVerificationCommand(context.GetAuthenticatedUserId(), selfieId),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();
        return new SubmitFaceVerificationGrpcResponse
        {
            AttemptId = dto.AttemptId.ToString("D"),
            Status = (int)dto.Status
        };
    }

    [Authorize]
    public override async Task<GetMyFaceVerificationStatusGrpcResponse> GetMyFaceVerificationStatus(
        GetMyFaceVerificationStatusGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new GetMyFaceVerificationStatusQuery(context.GetAuthenticatedUserId()),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();
        var response = new GetMyFaceVerificationStatusGrpcResponse
        {
            IsFaceVerified = dto.IsFaceVerified
        };

        if (dto.VerifiedFaceAssetId.HasValue)
            response.VerifiedFaceAssetId = dto.VerifiedFaceAssetId.Value.ToString("D");

        if (dto.LatestAttempt is { } attempt)
        {
            var attemptDto = new FaceVerificationAttemptGrpcDto
            {
                AttemptId = attempt.AttemptId.ToString("D"),
                AvatarAssetId = attempt.AvatarAssetId.ToString("D"),
                SelfieAssetId = attempt.SelfieAssetId.ToString("D"),
                IsAvatarReVerification = attempt.IsAvatarReVerification,
                Status = (int)attempt.Status,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(attempt.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (attempt.SimilarityScore.HasValue)
                attemptDto.SimilarityScore = (double)attempt.SimilarityScore.Value;

            if (attempt.LivenessScore.HasValue)
                attemptDto.LivenessScore = (double)attempt.LivenessScore.Value;

            if (attempt.FailureReason is not null)
                attemptDto.FailureReason = attempt.FailureReason;

            if (attempt.ProcessedAtUtc.HasValue)
                attemptDto.ProcessedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(attempt.ProcessedAtUtc.Value, DateTimeKind.Utc));

            response.LatestAttempt = attemptDto;
        }

        return response;
    }

    [Authorize]
    public override async Task<GetMyAccountOverviewGrpcResponse> GetMyAccountOverview(
        GetMyAccountOverviewGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new GetMyAccountOverviewQuery(context.GetAuthenticatedUserId()),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();
        var response = new GetMyAccountOverviewGrpcResponse
        {
            UserId = dto.UserId.ToString("D"),
            Username = dto.Username,
            HasPassword = dto.HasPassword,
            TwoFactorEnabled = dto.TwoFactorEnabled,
            IsFaceVerified = dto.IsFaceVerified,
            IsNationalIdVerified = dto.IsNationalIdVerified,
            HasCompletedTour = dto.HasCompletedTour,
            AccountStatus = (int)dto.AccountStatus,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.CreatedAtUtc, DateTimeKind.Utc))
        };

        if (dto.Email is not null)
            response.Email = dto.Email;

        if (dto.PhoneNumber is not null)
            response.PhoneNumber = dto.PhoneNumber;

        return response;
    }

    [Authorize]
    public override async Task<CompleteOnboardingTourGrpcResponse> CompleteOnboardingTour(
        CompleteOnboardingTourGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new CompleteOnboardingTourCommand(context.GetAuthenticatedUserId()),
            context.CancellationToken);

        result.EnsureSuccess();
        return new CompleteOnboardingTourGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<UpdateDevicePushTokenGrpcResponse> UpdateDevicePushToken(
        UpdateDevicePushTokenGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new UpdateDevicePushTokenCommand(
                UserId: context.GetAuthenticatedUserId(),
                SessionId: context.GetAuthenticatedSessionId(),
                FcmPushToken: request.HasFcmPushToken ? request.FcmPushToken : null),
            context.CancellationToken);

        result.EnsureSuccess();
        return new UpdateDevicePushTokenGrpcResponse { Success = true };
    }

    private static Guid? ParseOptionalGuid(bool hasValue, string? raw)
    {
        if (!hasValue || string.IsNullOrWhiteSpace(raw))
            return null;

        return Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;
    }
}