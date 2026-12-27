namespace Ekip.Application.Caching;

public static class RedisSchemaKey
{
    private const string IdempotencyPrefix = "ekip:idempotency:";
    private const string LockPrefix = "ekip:lock:";
    private const string UserProfilePrefix = "ekip:user:profile:";
    private const string OtpRegisterPrefix = "ekip:otp:register:";
    private const string OtpTwoFactorPrefix = "ekip:otp:2fa:";
    private const string OtpResetPasswordPrefix = "ekip:otp:reset_pw:";
    private const string OnlinePresencePrefix = "ekip:presence:online:";
    private const string AiDailyQuotaPrefix = "ekip:quota:ai_daily:";
    private const string UsedRefreshTokenPrefix = "ekip:auth:used_rt:";
    private const string GeoPrefix = "ekip:geo:";
    private const string AdminUsedRefreshTokenPrefix = "ekip:admin:used_rt:";
    private const string ConfigPrefix = "ekip:config:";
    private const string TrendPrefix = "ekip:trend:";
    private const string MediaPrefix = "ekip:media:";
    private const string OAuthRegistrationPrefix = "ekip:auth:oauth_reg:";
    private const string OtpLoginPrefix = "ekip:otp:login:";
    private const string OtpCooldownPrefix = "ekip:otp:cooldown:";
    private const string OtpRegVerifiedPrefix = "ekip:otp:reg_verified:";
    private const string RateLimitPrefix = "ekip:rl:";
    private const string FaceVerifyPrefix = "ekip:face_verify:";


    public static string FaceVerificationCooldown(Guid userId)
        => $"{FaceVerifyPrefix}cooldown:{userId:N}";

    public static string SubmitFaceVerificationLock(Guid userId)
        => $"{LockPrefix}face_verify:{userId:N}";

    public static string RateLimit(string policyName, string subjectKey)
        => $"{RateLimitPrefix}{policyName.Trim().ToLowerInvariant()}:{subjectKey.Trim()}";

    public static string OtpLogin(string phoneOrEmail)
        => $"{OtpLoginPrefix}{phoneOrEmail.Trim().ToLowerInvariant()}";

    public static string OtpCooldown(string otpStorageKey)
        => $"{OtpCooldownPrefix}{otpStorageKey}";

    public static string OtpLock(string otpStorageKey)
        => $"{LockPrefix}otp:{otpStorageKey}";

    public static string RegisterOtpVerificationToken(string tokenHash)
        => $"{OtpRegVerifiedPrefix}{tokenHash}";

    public static string OAuthRegistrationToken(string tokenHash)
        => $"{OAuthRegistrationPrefix}{tokenHash}";

    public static string OAuthLoginLock(string provider, string providerUserId)
        => $"{LockPrefix}oauth_login:{provider.Trim().ToLowerInvariant()}:{providerUserId.Trim()}";

    public static string CompleteOAuthRegisterLock(string tokenHash)
        => $"{LockPrefix}oauth_register:{tokenHash}";

    public static string OAuthLinkLock(Guid userId)
        => $"{LockPrefix}oauth_link:{userId:N}";
    public static string MediaUploadTicket(Guid mediaAssetId)
        => $"{MediaPrefix}upload_ticket:{mediaAssetId:N}";

    public static string CompleteMediaUploadIdempotency(Guid userId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}complete_media:{userId:N}:{idempotencyKey:N}";

    public static string CompleteMediaUploadLock(Guid mediaAssetId)
        => $"{LockPrefix}complete_media:{mediaAssetId:N}";

    public static string ModerateMediaLock(Guid mediaAssetId)
        => $"{LockPrefix}moderate_media:{mediaAssetId:N}";

    public static string CityTrends(Guid cityId)
        => $"{TrendPrefix}city:{cityId:N}";

    public static string CityPopularSearches(Guid cityId)
        => $"{TrendPrefix}popular_search:{cityId:N}";

    public static string SearchQueryBuffer(Guid cityId, DateOnly utcDate)
        => $"{TrendPrefix}search_buf:{cityId:N}:{utcDate:yyyyMMdd}";

    public static string SearchQueryActiveCities(DateOnly utcDate)
        => $"{TrendPrefix}search_cities:{utcDate:yyyyMMdd}";

    public static string PublicSystemSettings()
        => $"{ConfigPrefix}public:all";

    public static string PublicSystemSetting(string key)
        => $"{ConfigPrefix}public:key:{key.Trim().ToLowerInvariant()}";

    public static string UpsertSystemSettingLock(string key)
        => $"{LockPrefix}upsert_setting:{key.Trim().ToLowerInvariant()}";

    public static string AdminUsedRefreshToken(string refreshTokenHash)
        => $"{AdminUsedRefreshTokenPrefix}{refreshTokenHash}";

    public static string AdminRefreshTokenLock(string refreshTokenHash)
        => $"{LockPrefix}admin_refresh_rt:{refreshTokenHash}";

    public static string InitiatePaymentIdempotency(Guid userId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}init_payment:{userId:N}:{idempotencyKey:N}";

    public static string InitiatePaymentLock(Guid userId, Guid idempotencyKey)
        => $"{LockPrefix}init_payment:{userId:N}:{idempotencyKey:N}";

    public static string CreateWalletLock(Guid userId, string currency)
        => $"{LockPrefix}create_wallet:{userId:N}:{currency.Trim().ToUpperInvariant()}";

    public static string VerifyPaymentLock(string authorityOrToken)
        => $"{LockPrefix}verify_payment:{authorityOrToken.Trim()}";

    public static string ActiveCountries()
        => $"{GeoPrefix}countries:active";

    public static string CountryByIsoCode(string isoCode)
        => $"{GeoPrefix}country:iso:{isoCode.Trim().ToUpperInvariant()}";

    public static string ActiveProvincesByCountry(Guid countryId)
        => $"{GeoPrefix}provinces:{countryId:N}";

    public static string ActiveCitiesByProvince(Guid provinceId)
        => $"{GeoPrefix}cities:{provinceId:N}";
    public static string UsedRefreshToken(string refreshTokenHash)
        => $"{UsedRefreshTokenPrefix}{refreshTokenHash}";

    public static string LoginDeviceLock(Guid userId, string deviceId)
        => $"{LockPrefix}login_device:{userId:N}:{deviceId.Trim()}";

    public static string RefreshTokenLock(string refreshTokenHash)
        => $"{LockPrefix}refresh_rt:{refreshTokenHash}";

    public static string SendAiMessageIdempotency(Guid userId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}ai_msg:{userId:N}:{idempotencyKey:N}";

    public static string AiConversationLock(Guid conversationId)
        => $"{LockPrefix}ai_conv:{conversationId:N}";

    public static string SubmitAbuseReportIdempotency(Guid reporterId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}abuse_report:{reporterId:N}:{idempotencyKey:N}";

    public static string SubmitAbuseReportLock(Guid reporterId, Guid idempotencyKey)
        => $"{LockPrefix}abuse_report:{reporterId:N}:{idempotencyKey:N}";

    public static string CreateTicketIdempotency(Guid userId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}create_ticket:{userId:N}:{idempotencyKey:N}";

    public static string CreateTicketLock(Guid userId, Guid idempotencyKey)
        => $"{LockPrefix}create_ticket:{userId:N}:{idempotencyKey:N}";

    public static string TicketActionLock(Guid ticketId)
        => $"{LockPrefix}ticket_action:{ticketId:N}";

    public static string DirectConversationLock(Guid user1Id, Guid user2Id)
    {
        var first = user1Id.CompareTo(user2Id) < 0 ? user1Id : user2Id;
        var second = user1Id.CompareTo(user2Id) < 0 ? user2Id : user1Id;
        return $"{LockPrefix}conv_direct:{first:N}:{second:N}";
    }

    public static string GroupConversationLock(Guid ekipId)
        => $"{LockPrefix}conv_group:{ekipId:N}";

    public static string SendMessageIdempotency(Guid senderId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}send_msg:{senderId:N}:{idempotencyKey:N}";

    public static string SendMessageLock(Guid senderId, Guid idempotencyKey)
        => $"{LockPrefix}send_msg:{senderId:N}:{idempotencyKey:N}";

    public static string MarkAsReadLock(Guid conversationId, Guid userId)
        => $"{LockPrefix}mark_read:{conversationId:N}:{userId:N}";

    public static string SubmitReviewIdempotency(Guid authorId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}submit_review:{authorId:N}:{idempotencyKey:N}";

    public static string SubmitReviewLock(Guid ekipId, Guid authorId, Guid targetId)
        => $"{LockPrefix}submit_review:{ekipId:N}:{authorId:N}:{targetId:N}";

    public static string UserRelationLock(Guid user1Id, Guid user2Id)
    {
        var first = user1Id.CompareTo(user2Id) < 0 ? user1Id : user2Id;
        var second = user1Id.CompareTo(user2Id) < 0 ? user2Id : user1Id;
        return $"{LockPrefix}relation:{first:N}:{second:N}";
    }

    public static string CheckInIdempotency(Guid userId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}check_in:{userId:N}:{idempotencyKey:N}";

    public static string CheckInLock(Guid userId, Guid ekipId)
        => $"{LockPrefix}check_in:{userId:N}:{ekipId:N}";

    public static string ApproveApplicationIdempotency(Guid hostId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}approve_app:{hostId:N}:{idempotencyKey:N}";

    public static string ApproveApplicationLock(Guid applicationId)
        => $"{LockPrefix}approve_app:{applicationId:N}";

    public static string RejectApplicationIdempotency(Guid hostId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}reject_app:{hostId:N}:{idempotencyKey:N}";

    public static string RejectApplicationLock(Guid applicationId)
        => $"{LockPrefix}reject_app:{applicationId:N}";

    public static string CreateEkipIdempotency(Guid creatorId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}create_ekip:{creatorId:N}:{idempotencyKey:N}";

    public static string ApplyEkipIdempotency(Guid applicantId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}apply_ekip:{applicantId:N}:{idempotencyKey:N}";

    public static string ApplyEkipLock(Guid applicantId, Guid ekipId)
        => $"{LockPrefix}apply_ekip:{applicantId:N}:{ekipId:N}";

    public static string CreateEkipLock(Guid creatorId, Guid idempotencyKey)
        => $"{LockPrefix}create_ekip:{creatorId:N}:{idempotencyKey:N}";

    public static string Idempotency(Guid userId, Guid idempotencyKey)
        => $"{IdempotencyPrefix}{userId:N}:{idempotencyKey:N}";

    public static string RegisterIdempotency(Guid idempotencyKey)
        => $"{IdempotencyPrefix}register:{idempotencyKey:N}";

    public static string RegisterLock(Guid idempotencyKey)
        => $"{LockPrefix}register:{idempotencyKey:N}";

    public static string UserProfile(Guid userId)
        => $"{UserProfilePrefix}{userId:N}";

    public static string OtpRegister(string phoneNumber)
        => $"{OtpRegisterPrefix}{phoneNumber.Trim()}";

    public static string LoginChallenge(string hash) => $"ekip:login_challenge:{hash}";
    public static string OtpLoginSecondFactor(Guid userId) => $"ekip:otp:login_2fa:{userId:N}";

    public static string OtpTwoFactor(Guid userId)
        => $"{OtpTwoFactorPrefix}{userId:N}";

    public static string OtpResetPassword(string phoneOrEmail)
        => $"{OtpResetPasswordPrefix}{phoneOrEmail.Trim().ToLowerInvariant()}";

    public static string OnlinePresence(Guid userId)
        => $"{OnlinePresencePrefix}{userId:N}";

    public static string AiDailyQuota(Guid userId, DateOnly utcDate)
        => $"{AiDailyQuotaPrefix}{userId:N}:{utcDate:yyyyMMdd}";

    public static string ClaimMissionRewardLock(Guid userId, Guid missionId)
        => $"{LockPrefix}claim_mission:{userId:N}:{missionId:N}";
}