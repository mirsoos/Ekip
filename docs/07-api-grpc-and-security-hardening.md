# 📡 مستندات کامل قراردادهای gRPC، پرداخت REST و امنیت لایه API (مرجع توسعه فرانت‌اند)

این مستند بر اساس ۱۹ فایل `.proto` و سرویس‌های پیاده‌سازی‌شده در `Ekip.Api` تدوین شده و مرجع مستقیم تیم فرانت‌اند (موبایل و پنل وب ادمین) برای اتصال به بک‌اند است.

---

### ۱. قراردادهای پایه کلاینت و امنیت (`Ekip.Api`)

#### الف) احراز هویت دوگانه (Dual JWT Schemes) و Policyها
* کلاینت باید توکن را در Metadata هدر `authorization` به صورت `Bearer <access_token>` ارسال کند (`ClockSkew = TimeSpan.Zero`).
* **کاربران عادی (`Bearer`):** صادرشده توسط `JwtTokenService` (انقضای پیش‌فرض Access: **۱۵ دقیقه**، Refresh: **۳۰ روز**).
* **پنل مدیریت (`AdminBearer`):** ایزوله با کلید و Issuer/Audience مجزا، صادرشده توسط `AdminJwtTokenService` (انقضای پیش‌فرض Access: **۱۰ دقیقه**، Refresh: **۲۴ ساعت**) و شامل ۶ Policy در `AdminAuthConstants`:
  * `AdminBasic`: نیازمند `actor_type == "admin"` (برای `AdminRefreshToken`, `AdminLogout`, `SetupAdminTwoFactor`, `ActivateAdminTwoFactor`).
  * `AdminMfa`: `AdminBasic` + `mfa_verified == "true"`.
  * `SuperAdminMfa`: `AdminMfa` + نقش `SuperAdmin`.
  * `ModeratorOrAbove`: `AdminMfa` + نقش `SuperAdmin` یا `Moderator`.
  * `SupportOrAbove`: `AdminMfa` + نقش `SuperAdmin` یا `SupportAgent`.
  * `CommercialOrAbove`: `AdminMfa` + نقش `SuperAdmin` یا `CommercialAgent`.
* **قانون Anti-Spoofing:** در هیچ‌یک از Requestهای `.proto` نیازی به ارسال `user_id`، `creator_id`، `sender_id` یا `admin_id` نیست؛ سرور شناسه واقعی و `session_id` را مستقیماً از JWT Claims (`sub`, `sid`) استخراج می‌کند.

#### ب) مدیریت خطاهای gRPC در فرانت‌اند (`GrpcResultExtensions` & `GrpcExceptionInterceptor`)
در صورت بروز خطا، سرور `RpcException` را با `StatusCode` استاندارد و Metadata در `Trailers` (با سریالایزر `JsonSerializerDefaults.Web`) برمی‌گرداند:

| `ErrorType` دامنه | `StatusCode` در gRPC | توضیح |
| :--- | :--- | :--- |
| `Validation` | `InvalidArgument` | خطای اعتبارسنجی ورودی‌ها |
| `NotFound` | `NotFound` | رکورد موردنظر یافت نشد |
| `Conflict` | `FailedPrecondition` | نقض قانون بیزینس یا تداخل وضعیت |
| `Unauthorized` | `Unauthenticated` | توکن نامعتبر، منقضی یا نشست ابطال‌شده |
| `Forbidden` | `PermissionDenied` | عدم دسترسی یا قفل/مسدود بودن حساب |
| `Failure` / Unhandled | `Internal` | خطای داخلی سرور (`GENERAL.UNHANDLED_ERROR`) |
| `TooManyRequests` | `ResourceExhausted` | عبور از محدودیت نرخ (Rate Limiting توزیع‌شده یا محدودیت cooldown) با ترِیلر `x-retry-after-seconds` |

* **کلیدهای `Trailers` برای خواندن در کلاینت:**
  * `x-error-code`: کد خطای یکتا با فرمت `MODULE.ERROR_CODE` (مثلاً `AUTH.INVALID_CREDENTIALS` یا `BILLING.PAYMENT_EXPIRED`).
  * `x-error-metadata`: (در صورت وجود) آبجکت JSON متادیتای خطا.
  * `x-errors-json`: (در خطاهای چندگانه `ValidationError`) آرایه JSON شامل `{ code, message, metadata }`.

#### ج) قراردادهای رایج ورودی و خروجی
* **شناسه یکتای جلوگیری از تکرار (`idempotency_key`):** در عملیات حساس (ثبت‌نام، ساخت اکیپ، ارسال پیام، پرداخت، تیکت و...) کلاینت باید یک **UUID** معتبر (`string`) ارسال کند.
* **فرمت تاریخ‌ها:**
  * خروجی‌های زمان‌دار از نوع `google.protobuf.Timestamp` (UTC) هستند.
  * ورودی `birth_date` در ثبت‌نام با فرمت `"yyyy-MM-dd"` ارسال می‌شود.
  * ورودی‌های رشته‌ای زمان مثل `event_date_time_utc`, `join_deadline_utc`, `expires_at_utc` با فرمت استاندارد ISO-8601 UTC ارسال می‌شوند.
* **صفحه‌بندی (Cursor Pagination):** در لیست‌های صفحه‌بندی‌شده، در صفحه اول `cursor` را خالی بگذارید؛ برای صفحه بعد در صورت `has_more == true`، مقدار `next_cursor` را به عنوان `cursor` ارسال کنید.

---

### ۲. سرویس‌های کاربران و روابط اجتماعی

#### ۲.۱. `UserGrpc` (`ekip.user.v1` — `User.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `RegisterUser` | عمومی | `RegisterUserGrpcRequest` | `RegisterUserGrpcResponse` |
| `Login` | عمومی | `LoginGrpcRequest` | `AuthTokensGrpcResponse` |
| `RefreshToken` | عمومی | `RefreshTokenGrpcRequest` | `AuthTokensGrpcResponse` |
| `Logout` | `[Authorize]` | `LogoutGrpcRequest` (خالی) | `LogoutGrpcResponse` (`bool success`) |
| `RevokeSession` | `[Authorize]` | `RevokeSessionGrpcRequest` (`string session_id`) | `RevokeSessionGrpcResponse` (`bool success`) |
| `GetUserActiveSessions` | `[Authorize]` | `GetUserActiveSessionsGrpcRequest` (`optional string cursor`, `int32 page_size`) | `GetUserActiveSessionsGrpcResponse` |
| `GetUserProfile` | `[Authorize]` | `GetUserProfileGrpcRequest` (`string user_id`) | `UserProfileGrpcResponse` |
| `SetMoodWidget` | `[Authorize]` | `SetMoodWidgetGrpcRequest` | `SetMoodWidgetGrpcResponse` (`bool success`) |
| `UpdateUserSocialLinks` | `[Authorize]` | `UpdateUserSocialLinksGrpcRequest` (`repeated SocialLinkGrpcDto social_links`) | `UpdateUserSocialLinksGrpcResponse` (`bool success`) |
| `UpdateUserInterests` | `[Authorize]` | `UpdateUserInterestsGrpcRequest` (`repeated string interests`) | `UpdateUserInterestsGrpcResponse` (`bool success`) |
| `UpdateProfileDetails` | `[Authorize]` | `UpdateProfileDetailsGrpcRequest` | `UpdateProfileDetailsGrpcResponse` (`bool success`) |
| `UpdateProfileMedia` | `[Authorize]` | `UpdateProfileMediaGrpcRequest` (`optional avatar_asset_id`, `optional banner_asset_id`, `bool clear_avatar`, `bool clear_banner`) | `UpdateProfileMediaGrpcResponse` (`bool success`) |
| `UpdateProfilePrivacy` | `[Authorize]` | `UpdateProfilePrivacyGrpcRequest` (`bool is_searchable`, `bool show_contacts`, `bool show_last_seen`) | `UpdateProfilePrivacyGrpcResponse` (`bool success`) |
| `ChangeUsername` | `[Authorize]` | `ChangeUsernameGrpcRequest` (`string new_username`) | `ChangeUsernameGrpcResponse` (`bool success`, `string username`) |
| `ChangePassword` | `[Authorize]` | `ChangePasswordGrpcRequest` (`string current_password`, `string new_password`) | `ChangePasswordGrpcResponse` (`bool success`, `int32 revoked_other_sessions_count`) |
| `SearchUsers` | `[Authorize]` | `SearchUsersGrpcRequest` (`string query`, `optional string cursor`, `optional int32 page_size`) | `SearchUsersGrpcResponse` (`repeated SearchUserItemGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `SubmitFaceVerification` | `[Authorize]` | `SubmitFaceVerificationGrpcRequest` (`string selfie_media_asset_id`) | `SubmitFaceVerificationGrpcResponse` (`string attempt_id`, `int32 status`) |
| `GetMyFaceVerificationStatus` | `[Authorize]` | `GetMyFaceVerificationStatusGrpcRequest` (خالی) | `GetMyFaceVerificationStatusGrpcResponse` (`bool is_face_verified`, `optional string verified_face_asset_id`, `optional FaceVerificationAttemptGrpcDto latest_attempt`) |
| `LoginWithOAuth` | عمومی | `LoginWithOAuthGrpcRequest` | `LoginWithOAuthGrpcResponse` |
| `CompleteOAuthRegistration` | عمومی | `CompleteOAuthRegistrationGrpcRequest` | `AuthTokensGrpcResponse` |
| `LinkOAuthProvider` | `[Authorize]` | `LinkOAuthProviderGrpcRequest` (`int32 provider`, `string id_token`) | `OAuthActionGrpcResponse` (`bool success`) |
| `UnlinkOAuthProvider` | `[Authorize]` | `UnlinkOAuthProviderGrpcRequest` (`int32 provider`) | `OAuthActionGrpcResponse` (`bool success`) |
| `GetLinkedOAuthProviders` | `[Authorize]` | `GetLinkedOAuthProvidersGrpcRequest` (خالی) | `GetLinkedOAuthProvidersGrpcResponse` |
| `RequestOtp` | عمومی | `RequestOtpGrpcRequest` (`int32 purpose`, `int32 channel`, `string identifier`) | `OtpDispatchGrpcResponse` |
| `VerifyRegisterOtp` | عمومی | `VerifyRegisterOtpGrpcRequest` (`int32 channel`, `string identifier`, `string code`) | `VerifyRegisterOtpGrpcResponse` |
| `LoginWithOtp` | عمومی | `LoginWithOtpGrpcRequest` | `AuthTokensGrpcResponse` |
| `ResetPasswordWithOtp` | عمومی | `ResetPasswordWithOtpGrpcRequest` (`int32 channel`, `string identifier`, `string code`, `string new_password`) | `OtpActionGrpcResponse` (`bool success`) |
| `RequestTwoFactorOtp` | `[Authorize]` | `RequestTwoFactorOtpGrpcRequest` (`int32 channel`) | `OtpDispatchGrpcResponse` |
| `SetTwoFactorWithOtp` | `[Authorize]` | `SetTwoFactorWithOtpGrpcRequest` (`string code`, `bool enable`) | `OtpActionGrpcResponse` (`bool success`) |

* **جزئیات پیام‌های کلیدی `User.proto`:**
  * `RegisterUserGrpcRequest`: `idempotency_key`, `username`, `password`, `first_name`, `last_name`, `int32 user_gender`, `birth_date` (`yyyy-MM-dd`), `optional email`, `optional phone_number`, `optional city_id`, `optional referral_code` ← خروجی: `string user_id`.
  * `LoginGrpcRequest`: `int32 identifier_type` (`1=Username, 2=Email, 3=PhoneNumber`), `identifier`, `password`, `device_id`, `int32 device_type` (`1=Android, 2=Ios, 3=Web, 4=Desktop`), `optional device_name`, `optional app_version`, `optional fcm_push_token`, `optional ip_address`.
  * `RefreshTokenGrpcRequest`: `refresh_token`, `optional ip_address`.
  * `AuthTokensGrpcResponse`: `user_id`, `session_id`, `access_token`, `access_token_expires_at_utc` (`Timestamp`), `refresh_token`, `refresh_token_expires_at_utc` (`Timestamp`), `int32 token_version`.
  * `UserDeviceSessionGrpcDto`: `session_id`, `device_id`, `int32 device_type`, `optional device_name`, `optional app_version`, `optional ip_address`, `last_active_at_utc`, `expires_at_utc`, `created_at_utc` (در `GetUserActiveSessionsGrpcResponse`: `repeated items`, `optional next_cursor`, `bool has_more`).
  * `UserProfileGrpcResponse`: `user_id`, `username`, `first_name`, `last_name`, `int32 user_gender`, `birth_date`, `optional city_id`, `optional avatar_asset_id`, `optional banner_asset_id`, `optional bio`, `optional job_title`, `optional int32 mbti_types`, `optional MoodWidgetGrpcDto mood_widget` (`mood_emoji`, `mood_description`, `mood_color`, `created_at_utc`), `repeated SocialLinkGrpcDto social_links` (`platform`, `url`, `optional linked_at_utc`), `repeated string interests`, `is_face_verified`, `is_national_id_verified`, `is_searchable`, `show_contacts`, `show_last_seen`, `optional last_seen_at_utc`, `int32 total_xp`, `int32 current_level`, `int32 next_level_xp`, `double public_score`, `int32 ratings_count`, `created_at_utc`.
  * `SetMoodWidgetGrpcRequest`: `optional mood_emoji`, `optional mood_description`, `optional mood_color`, `bool clear_mood`.
  * `UpdateProfileDetailsGrpcRequest`: `first_name`, `last_name`, `optional bio`, `optional job_title`, `optional city_id`, `optional int32 mbti_types`.
  * **پیام‌های OAuth (`OAuthProvider`: `1=Google`):**
    * `LoginWithOAuthGrpcRequest`: `int32 provider`, `string id_token`, `string device_id`, `int32 device_type`, `optional device_name`, `optional app_version`, `optional fcm_push_token`, `optional ip_address`.
    * `LoginWithOAuthGrpcResponse`: `bool requires_registration`, `optional AuthTokensGrpcResponse tokens`, `optional string registration_token`, `optional Timestamp registration_token_expires_at_utc`, `optional string prefill_email`, `optional string prefill_first_name`, `optional string prefill_last_name`.
    * `CompleteOAuthRegistrationGrpcRequest`: `registration_token`, `username`, `first_name`, `last_name`, `int32 user_gender`, `birth_date` (`yyyy-MM-dd`), `device_id`, `int32 device_type`, `optional phone_number`, `optional city_id`, `optional referral_code`, `optional device_name`, `optional app_version`, `optional fcm_push_token`, `optional ip_address`.
    * `GetLinkedOAuthProvidersGrpcResponse`: `bool has_password`, `repeated LinkedOAuthProviderGrpcDto providers` (`string provider`, `optional string email`, `Timestamp linked_at_utc`).
  * **پیام‌های OTP (`OtpPurpose`: `1=RegisterVerification, 2=Login, 3=ResetPassword, 4=TwoFactor` | `OtpChannel`: `1=Sms, 2=Email`):**
    * `OtpDispatchGrpcResponse`: `Timestamp expires_at_utc`, `Timestamp resend_available_at_utc`, `int32 retry_after_seconds`.
    * `VerifyRegisterOtpGrpcResponse`: `string verification_token`, `Timestamp expires_at_utc`.
    * `LoginWithOtpGrpcRequest`: `int32 channel`, `identifier`, `code`, `device_id`, `int32 device_type`, `optional device_name`, `optional app_version`, `optional fcm_push_token`, `optional ip_address`.

#### ۲.۲. `UserRelationGrpc` (`ekip.user_relation.v1` — `user_relation.proto`)
تمامی متدها نیازمند `[Authorize]` بوده و `UserRelationActionGrpcResponse { bool success = 1; }` برمی‌گردانند:
* `SendFriendRequest`: `SendFriendRequestGrpcRequest { string target_user_id = 1; }`
* `RespondFriendRequest`: `RespondFriendRequestGrpcRequest { string requester_id = 1; bool accept = 2; }`
* `UnfollowUser`: `UnfollowUserGrpcRequest { string target_user_id = 1; }`
* `BlockUser`: `BlockUserGrpcRequest { string target_user_id = 1; }`
* `UnblockUser`: `UnblockUserGrpcRequest { string target_user_id = 1; }`
* `GetUserFriends`: `GetUserFriendsGrpcRequest` (`target_user_id`, `optional search`, `optional cursor`, `int32 page_size`) <- `GetUserFriendsGrpcResponse` (`repeated FriendListItemGrpcDto items`, `optional next_cursor`).
* `GetPendingFriendRequests`: `GetPendingFriendRequestsGrpcRequest` (`FriendRequestDirection direction`, `optional cursor`, `int32 page_size`) <- `GetPendingFriendRequestsGrpcResponse` (`repeated FriendRequestItemGrpcDto items`, `optional next_cursor`).
  * `FriendRequestDirection`: `Incoming = 1`, `Outgoing = 2`.
  * `ViewerRelationStatus`: `None = 0`, `Self = 1`, `Friends = 2`, `PendingOutgoing = 3`, `PendingIncoming = 4`, `BlockedByMe = 5`, `BlockedByTarget = 6`.

---

### ۳. سرویس‌های اکیپ، درخواست عضویت و بوکمارک

#### ۳.۱. `EkipGrpc` (`ekip.v1` — `ekip.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `CreateEkip` | `[Authorize]` | `CreateEkipGrpcRequest` | `CreateEkipGrpcResponse` (`string ekip_id`) |
| `CheckInMember` | `[Authorize]` | `CheckInMemberGrpcRequest` (`idempotency_key`, `ekip_id`, `double latitude`, `double longitude`) | `CheckInMemberGrpcResponse` (`bool success`) |
| `GetEkipDetails` | عمومی (اختیاری با JWT) | `GetEkipDetailsGrpcRequest` (`string ekip_id`) | `EkipDetailsGrpcResponse` |
| `GetEkipFeed` | عمومی (اختیاری با JWT) | `GetEkipFeedGrpcRequest` | `GetEkipFeedGrpcResponse` |
| `GetUserEkips` | `[Authorize]` | `GetUserEkipsGrpcRequest` (`target_user_id`, `optional int32 role_filter`, `optional int32 lifecycle_status_filter`, `optional cursor`, `optional int32 page_size`) | `GetUserEkipsGrpcResponse` (`repeated UserEkipItemGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `GetEkipMembers` | `[Authorize]` | `GetEkipMembersGrpcRequest` (`ekip_id`, `optional cursor`, `optional int32 page_size`) | `GetEkipMembersGrpcResponse` (`bool is_details_private`, `bool can_view_members`, `int32 approved_members_count`, `optional int32 max_members`, `repeated EkipMemberItemGrpcDto items`, `optional next_cursor`, `bool has_more`) |

* **جزئیات `EkipMemberItemGrpcDto`:** `membership_id`, `user_id`, `username`, `first_name`, `last_name`, `optional avatar_asset_id`, `is_face_verified`, `is_national_id_verified`, `int32 role`, `int32 attendance_status`, `joined_at_utc`.

* **جزئیات `CreateEkipGrpcRequest`:** `idempotency_key`, `title`, `description`, `int32 category`, `sub_category`, `city_id`, `location_name`, `address_detail`, `double latitude`, `double longitude`, `bool is_details_private`, `int32 host_composition`, `int32 min_members`, `optional int32 max_members`, `event_date_time_utc`, `join_deadline_utc`, `repeated int32 allowed_join_types`, `int32 target_gender`, `optional int32 min_age`, `optional int32 max_age`, `optional int32 min_level`, `optional double min_public_score`, `optional int32 min_honor`, `bool premium_only`, `bool is_auto_accept`, `optional double estimated_cost`, `optional string recurring_ekip_id`, `optional string sponsored_place_id`, `repeated string host_companion_user_ids`, `repeated string tags`, `repeated string media_asset_ids`, `double duration_hours`.
* **جزئیات `GetEkipFeedGrpcRequest`:** `string city_id`, `optional int32 category`, `optional double viewer_latitude`, `optional double viewer_longitude`, `optional double radius_meters`, `optional string cursor`, `optional int32 page_size`.
* **جزئیات `EkipDetailsGrpcResponse`:** `id`, `creator_id`, `creator_username`, `creator_first_name`, `creator_last_name`, `optional creator_avatar_asset_id`, `title`, `description`, `int32 category`, `sub_category`, `city_id`, `location_name`, `optional address_detail`, `bool is_details_private`, `bool can_view_exact_location`, `double latitude`, `double longitude`, `int32 host_composition`, `int32 min_members`, `optional int32 max_members`, `int32 approved_members_count`, `double duration_hours`, `optional double estimated_cost`, `event_date_time_utc`, `join_deadline_utc`, `EkipJoinCriteriaGrpcDto join_criteria` (`target_gender`, `repeated allowed_join_types`, `min_age`, `max_age`, `min_level`, `min_public_score`, `min_honor`, `premium_only`, `is_auto_accept`), `int32 views_count`, `int32 lifecycle_status`, `int32 moderation_status`, `int32 quorum_status`, `repeated string tags`, `repeated string media_asset_ids`, `created_at_utc`.
* **جزئیات `EkipFeedItemGrpcDto` (در `GetEkipFeedGrpcResponse`):** `id`, `creator_id`, `creator_username`, `optional creator_avatar_asset_id`, `title`, `int32 category`, `sub_category`, `city_id`, `location_name`, `bool is_details_private`, `double public_latitude`, `double public_longitude`, `optional double distance_meters`, `int32 host_composition`, `int32 min_members`, `optional int32 max_members`, `int32 approved_members_count`, `double duration_hours`, `optional double estimated_cost`, `event_date_time_utc`, `join_deadline_utc`, `int32 lifecycle_status`, `repeated string tags`, `optional cover_media_asset_id`.

#### ۳.۲. `EkipApplicationGrpc` (`ekip.application.v1` — `ekip_application.proto`)
تمامی متدها نیازمند `[Authorize]` هستند:
* `ApplyToEkip`: `ApplyToEkipGrpcRequest` (`idempotency_key`, `ekip_id`, `int32 join_type`, `intro_note`, `repeated string companion_user_ids`) ← `ApplyToEkipGrpcResponse` (`string application_id`).
* `ApproveEkipApplication`: `ApproveEkipApplicationGrpcRequest` (`idempotency_key`, `application_id`) ← `ApproveEkipApplicationGrpcResponse` (`bool success`).
* `RejectEkipApplication`: `RejectEkipApplicationGrpcRequest` (`idempotency_key`, `application_id`, `optional string reason`) ← `RejectEkipApplicationGrpcResponse` (`bool success`).

* `GetEkipApplications` (`[Authorize]`, فقط میزبان): `GetEkipApplicationsGrpcRequest` (`ekip_id`, `optional int32 status_filter`, `optional cursor`, `optional int32 page_size`) <- `GetEkipApplicationsGrpcResponse` (`repeated EkipApplicationItemGrpcDto items`, `optional next_cursor`, `bool has_more`).
* `GetMyEkipApplications` (`[Authorize]`): `GetMyEkipApplicationsGrpcRequest` (`optional int32 status_filter`, `optional cursor`, `optional int32 page_size`) <- `GetMyEkipApplicationsGrpcResponse` (`repeated MyEkipApplicationItemGrpcDto items`, `optional next_cursor`, `bool has_more`).
* `CancelEkipApplication` (`[Authorize]`): `CancelEkipApplicationGrpcRequest` (`string application_id`) <- `CancelEkipApplicationGrpcResponse` (`bool success`).
* `EkipApplicationStatus`: `Draft = 1`, `PendingHostApproval = 2`, `Waitlisted = 3`, `Approved = 4`, `Rejected = 5`, `Canceled = 6`, `InvalidatedByCompanion = 7`.
#### ۳.۳. `BookmarkGrpc` (`ekip.bookmark.v1` — `bookmark.proto`)
تمامی متدها نیازمند `[Authorize]` هستند:
* `SaveEkip`: `SaveEkipGrpcRequest` (`string ekip_id`) ← `SaveEkipGrpcResponse` (`string bookmark_id`).
* `UnsaveEkip`: `UnsaveEkipGrpcRequest` (`string ekip_id`) ← `BookmarkOperationGrpcResponse` (`bool success`).
* `GetMySavedEkips`: `GetMySavedEkipsGrpcRequest` (`optional string cursor`, `int32 page_size`) ← `GetMySavedEkipsGrpcResponse` (`repeated SavedEkipItemGrpcDto items` شامل `bookmark_id`, `saved_at_utc`, `SavedEkipFeedItemGrpcDto ekip` + `optional next_cursor`, `bool has_more`).

---

### ۴. سرویس‌های پیام‌رسانی، هوش مصنوعی، نوتیفیکیشن، گیمیفیکیشن و امتیازدهی

#### ۴.۱. `MessagingGrpc` (`ekip.messaging.v1` — `messaging.proto`)
تمامی متدها نیازمند `[Authorize]` هستند:
* `StartDirectConversation`: `StartDirectConversationGrpcRequest` (`string target_user_id`) ← `StartDirectConversationGrpcResponse` (`string conversation_id`).
* `GetEkipConversation`: `GetEkipConversationGrpcRequest` (`string ekip_id`) <- `ConversationListItemGrpcDto`.
* `SendMessage`: `SendMessageGrpcRequest` (`idempotency_key`, `conversation_id`, `int32 type`, `optional content_text`, `optional ChatAttachmentGrpcInput attachment`, `optional GeoLocationGrpcInput location`, `optional referenced_entity_id`, `optional reply_to_message_id`) ← `SendMessageGrpcResponse` (`string message_id`).
  * `ChatAttachmentGrpcInput`: `asset_id`, `file_name`, `mime_type`, `int64 file_size_bytes`, `optional int32 duration_seconds`, `optional int32 width`, `optional int32 height`.
  * `GeoLocationGrpcInput`: `double latitude`, `double longitude`.
* `MarkAsRead`: `MarkAsReadGrpcRequest` (`conversation_id`, `last_read_message_id`) ← `MessagingActionGrpcResponse` (`bool success`).
* `EditChatMessage`: `EditChatMessageGrpcRequest` (`message_id`, `new_content_text`) ← `MessagingActionGrpcResponse`.
* `DeleteChatMessage`: `DeleteChatMessageGrpcRequest` (`message_id`) ← `MessagingActionGrpcResponse`.
* `GetConversations`: `GetConversationsGrpcRequest` (`optional cursor`, `optional int32 page_size`) ← `GetConversationsGrpcResponse` (`repeated ConversationListItemGrpcDto items`, `optional next_cursor`, `bool has_more`).
  * `ConversationListItemGrpcDto`: `id`, `int32 conversation_type`, `optional ekip_id`, `display_name`, `optional avatar_asset_id`, `optional last_message_preview`, `optional last_message_at_utc`, `last_activity_at_utc`, `int32 unread_count`, `bool is_muted`.
* `GetConversationMessages`: `GetConversationMessagesGrpcRequest` (`conversation_id`, `optional cursor`, `optional int32 page_size`) ← `GetConversationMessagesGrpcResponse` (`repeated ChatMessageItemGrpcDto items`, `optional next_cursor`, `bool has_more`).
  * `ChatMessageItemGrpcDto`: `id`, `conversation_id`, `sender_id`, `sender_username`, `sender_first_name`, `sender_last_name`, `optional sender_avatar_asset_id`, `optional reply_to_message_id`, `int32 type`, `optional content_text`, `optional ChatAttachmentGrpcDto attachment`, `optional double latitude`, `optional double longitude`, `optional referenced_entity_id`, `bool is_edited`, `bool is_pinned`, `bool is_mine`, `created_at_utc`.

#### ۴.۲. `AiGrpc` (`ekip.ai.v1` — `ai.proto`)
تمامی متدها نیازمند `[Authorize]` هستند:
* `StartAiConversation`: `StartAiConversationGrpcRequest` (`int32 context_mode`, `optional string title`) ← `StartAiConversationGrpcResponse` (`string conversation_id`).
* `RenameAiConversation`: `RenameAiConversationGrpcRequest` (`conversation_id`, `title`) ← `AiActionGrpcResponse` (`bool success`).
* `DeleteAiConversation`: `DeleteAiConversationGrpcRequest` (`conversation_id`) ← `AiActionGrpcResponse`.
* `SendAiMessage`: `SendAiMessageGrpcRequest` (`conversation_id`, `idempotency_key`, `content`) ← `SendAiMessageGrpcResponse` (`conversation_id`, `user_message_id`, `assistant_message_id`, `reply_content`, `int32 tokens_used`, `repeated string suggested_ekip_ids`, `int32 remaining_daily_quota`, `created_at_utc`).
* `GetUserAiConversations`: `GetUserAiConversationsGrpcRequest` (`optional cursor`, `optional int32 page_size`) ← `GetUserAiConversationsGrpcResponse` (`repeated AiConversationSummaryGrpcDto items` شامل `id`, `optional title`, `context_mode`, `total_tokens_used`, `last_activity_at_utc`, `created_at_utc` + `next_cursor`, `has_more`).
* `GetAiConversationMessages`: `GetAiConversationMessagesGrpcRequest` (`conversation_id`, `optional cursor`, `optional int32 page_size`) ← `GetAiConversationMessagesGrpcResponse` (`repeated AiMessageGrpcDto items` شامل `id`, `conversation_id`, `bool sent_by_user`, `content`, `tokens_used`, `repeated suggested_ekip_ids`, `created_at_utc` + `next_cursor`, `has_more`).
* `GetAiQuotaStatus`: `GetAiQuotaStatusGrpcRequest` (خالی) ← `GetAiQuotaStatusGrpcResponse` (`int32 used_today`, `int32 daily_limit`, `int32 remaining_today`, `reset_at_utc`).

#### ۴.۳. `NotificationGrpc` (`ekip.notification.v1` — `notification.proto`)
تمامی متدها نیازمند `[Authorize]` هستند:
* `MarkNotificationAsRead`: `MarkNotificationAsReadGrpcRequest` (`string notification_id`) ← `NotificationActionGrpcResponse` (`bool success`).
* `MarkAllNotificationsAsRead`: `MarkAllNotificationsAsReadGrpcRequest` (خالی) ← `MarkAllNotificationsAsReadGrpcResponse` (`int32 marked_count`).
* `GetUserNotifications`: `GetUserNotificationsGrpcRequest` (`bool unread_only`, `optional cursor`, `optional int32 page_size`) ← `GetUserNotificationsGrpcResponse` (`repeated NotificationItemGrpcDto items`, `optional next_cursor`, `bool has_more`).
  * `NotificationItemGrpcDto`: `id`, `recipient_id`, `optional actor_id`, `int32 type` (`1..29`), `title`, `body`, `optional reference_entity_id`, `optional deep_link`, `bool is_read`, `optional read_at_utc`, `created_at_utc`.
* `GetUnreadNotificationsCount`: `GetUnreadNotificationsCountGrpcRequest` (خالی) ← `GetUnreadNotificationsCountGrpcResponse` (`int32 unread_count`).

#### ۴.۴. `GamificationGrpc` (`ekip.gamification.v1` — `Gamification.proto`)
* `GetReputationHistory` (`[Authorize]`): `GetReputationHistoryGrpcRequest` (`optional cursor`, `int32 page_size`) ← `GetReputationHistoryGrpcResponse` (`repeated ReputationLedgerItemGrpcDto items` شامل `id`, `int32 event_type`, `xp_delta`, `xp_balance_after`, `honor_delta`, `honor_balance_after`, `optional description`, `optional reference_entity_type`, `optional reference_entity_id`, `created_at_utc` + `next_cursor`, `has_more`).

#### ۴.۵. `ProfileReviewGrpc` (`ekip.review.v1` — `profile_review.proto`)
* `SubmitProfileReview` (`[Authorize]`): `SubmitProfileReviewGrpcRequest` (`idempotency_key`, `ekip_id`, `target_user_id`, `int32 score`, `optional string comment_text`) ← `SubmitProfileReviewGrpcResponse` (`string review_id`).

---

### ۵. سرویس‌های پشتیبانی، نظارت و تخفیف

#### ۵.۱. `SupportGrpc` (`ekip.support.v1` — `support.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `CreateTicket` | `[Authorize]` | `CreateTicketGrpcRequest` (`idempotency_key`, `subject`, `int32 category`, `int32 priority`, `initial_message_text`, `repeated attachment_asset_ids`) | `CreateTicketGrpcResponse` (`string ticket_id`) |
| `ReplyToTicketByUser` | `[Authorize]` | `ReplyToTicketByUserGrpcRequest` (`ticket_id`, `message_text`, `repeated attachment_asset_ids`) | `ReplyToTicketGrpcResponse` (`string message_id`) |
| `ReplyToTicketByAdmin` | `SupportOrAbove` | `ReplyToTicketByAdminGrpcRequest` (`ticket_id`, `message_text`, `repeated attachment_asset_ids`) | `ReplyToTicketGrpcResponse` (`string message_id`) |
| `CloseTicket` | `[Authorize]` | `CloseTicketGrpcRequest` (`string ticket_id`) | `SupportActionGrpcResponse` (`bool success`) |
| `CloseTicketByAdmin` | `SupportOrAbove` | `CloseTicketGrpcRequest` (`string ticket_id`) | `SupportActionGrpcResponse` (`bool success`) |
| `GetUserTickets` | `[Authorize]` | `GetUserTicketsGrpcRequest` (`optional cursor`, `optional int32 page_size`) | `GetUserTicketsGrpcResponse` (`repeated TicketSummaryGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `GetTicketDetails` | `[Authorize]` | `GetTicketDetailsGrpcRequest` (`string ticket_id`) | `GetTicketDetailsGrpcResponse` |
| `GetTicketDetailsByAdmin` | `SupportOrAbove` | `GetTicketDetailsGrpcRequest` (`string ticket_id`) | `GetTicketDetailsGrpcResponse` |

* `TicketSummaryGrpcDto`: `id`, `user_id`, `subject`, `int32 category`, `int32 priority`, `int32 status`, `optional assigned_admin_id`, `created_at_utc`, `optional updated_at_utc`, `optional closed_at_utc`.
* `GetTicketDetailsGrpcResponse`: شامل همان فیلدهای خلاصه تیکت + `repeated TicketMessageGrpcDto messages` (`id`, `ticket_id`, `sender_id`, `bool is_from_admin`, `message_text`, `repeated attachment_asset_ids`, `created_at_utc`).

#### ۵.۲. `ModerationGrpc` (`ekip.moderation.v1` — `moderation.proto`)
* `SubmitAbuseReport` (`[Authorize]`): `SubmitAbuseReportGrpcRequest` (`idempotency_key`, `target_id`, `int32 target_type`, `int32 reason`, `optional description`, `repeated string evidence_media_asset_ids`) ← `SubmitAbuseReportGrpcResponse` (`string report_id`).
* `ResolveAbuseReport` (`ModeratorOrAbove`): `ResolveAbuseReportGrpcRequest` (`report_id`, `bool penalize_target`, `string admin_note`) ← `ModerationActionGrpcResponse` (`bool success`).

#### ۵.۳. `PromoCodeGrpc` (`ekip.discount.v1` — `promo_code.proto`)
* `ValidatePromoCode` (`[Authorize]`): `ValidatePromoCodeGrpcRequest` (`string code`, `double original_price`) ← `ValidatePromoCodeGrpcResponse` (`promo_code_id`, `code`, `int32 discount_percent`, `optional double max_discount_amount`, `double original_price`, `double discount_amount`, `double final_payable_price`, `expires_at_utc`).
* `ConsumePromoCode` (`[Authorize]`): `ConsumePromoCodeGrpcRequest` (`string code`, `double original_price`) ← `ConsumePromoCodeGrpcResponse` (`promo_code_id`, `code`, `int32 discount_percent`, `double original_price`, `double discount_amount`, `double final_payable_price`).
* `CreatePromoCode` (`CommercialOrAbove`): `CreatePromoCodeGrpcRequest` (`code`, `int32 discount_percent`, `int32 max_uses`, `string expires_at_utc`, `optional double max_discount_amount`, `optional string target_user_id`) ← `CreatePromoCodeGrpcResponse` (`string promo_code_id`).

---

### ۶. سرویس‌های جغرافیا، کیف پول و پرداخت هیبرید (+ REST Callback)

#### ۶.۱. `LocationGrpc` (`ekip.location.v1` — `location.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `GetActiveCountries` | عمومی | `GetActiveCountriesGrpcRequest` (خالی) | `GetActiveCountriesGrpcResponse` (`repeated CountryGrpcDto items`) |
| `GetCountryByIsoCode` | عمومی | `GetCountryByIsoCodeGrpcRequest` (`string iso_code`) | `CountryGrpcDto` |
| `GetProvincesByCountry` | عمومی | `GetProvincesByCountryGrpcRequest` (`string country_id`) | `GetProvincesByCountryGrpcResponse` (`repeated ProvinceGrpcDto items`) |
| `GetCitiesByProvince` | عمومی | `GetCitiesByProvinceGrpcRequest` (`string province_id`) | `GetCitiesByProvinceGrpcResponse` (`repeated CityGrpcDto items`) |
| `SearchCities` | عمومی | `SearchCitiesGrpcRequest` (`country_id`, `optional search_term`, `optional cursor`, `int32 page_size`) | `SearchCitiesGrpcResponse` (`repeated CitySearchItemGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `FindNearestCity` | عمومی | `FindNearestCityGrpcRequest` (`double latitude`, `double longitude`, `optional double max_distance_km`) | `ResolvedLocationGrpcResponse` (`country`, `province`, `city`, `double distance_meters`) |
| `CreateCountry` / `UpdateCountry` | `CommercialOrAbove` | `CreateCountryGrpcRequest` / `UpdateCountryGrpcRequest` | `CreateCountryGrpcResponse` (`country_id`) / `UpdateLocationGrpcResponse` (`success`) |
| `CreateProvince` / `UpdateProvince` | `CommercialOrAbove` | `CreateProvinceGrpcRequest` / `UpdateProvinceGrpcRequest` | `CreateProvinceGrpcResponse` (`province_id`) / `UpdateLocationGrpcResponse` (`success`) |
| `CreateCity` / `UpdateCity` | `CommercialOrAbove` | `CreateCityGrpcRequest` / `UpdateCityGrpcRequest` | `CreateCityGrpcResponse` (`city_id`) / `UpdateLocationGrpcResponse` (`success`) |

* `CountryGrpcDto`: `id`, `native_name`, `english_name`, `iso_code`, `phone_prefix`, `currency_code`, `default_time_zone_id`, `int32 display_order`.
* `ProvinceGrpcDto`: `id`, `country_id`, `native_name`, `english_name`, `int32 display_order`.
* `CityGrpcDto`: `id`, `country_id`, `province_id`, `native_name`, `english_name`, `double latitude`, `double longitude`, `double default_zoom_level`, `int32 display_order`.
* `CitySearchItemGrpcDto`: تمام فیلدهای شهر به همراه `province_native_name` و `province_english_name`.

#### ۶.۲. `BillingGrpc` (`ekip.billing.v1` — `billing.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `GetSubscriptionPlans` | `[Authorize]` | `GetSubscriptionPlansGrpcRequest` (خالی) | `GetSubscriptionPlansGrpcResponse` (`repeated SubscriptionPlanGrpcDto items`) |
| `GetMySubscription` | `[Authorize]` | `GetMySubscriptionGrpcRequest` (خالی) | `GetMySubscriptionGrpcResponse` |
| `CreateWallet` | `[Authorize]` | `CreateWalletGrpcRequest` (`currency`, `optional label`, `bool is_default`) | `CreateWalletGrpcResponse` (`string wallet_id`) |
| `UpdateWalletSettings` | `[Authorize]` | `UpdateWalletSettingsGrpcRequest` (`wallet_id`, `optional label`, `bool is_default`) | `BillingOperationGrpcResponse` (`bool success`) |
| `DeactivateWallet` / `ActivateWallet` | `[Authorize]` | `WalletIdGrpcRequest` (`string wallet_id`) | `BillingOperationGrpcResponse` (`bool success`) |
| `GetMyWallets` | `[Authorize]` | `GetMyWalletsGrpcRequest` (`bool include_inactive`) | `GetMyWalletsGrpcResponse` (`repeated UserWalletGrpcDto items`) |
| `GetWalletLedger` | `[Authorize]` | `GetWalletLedgerGrpcRequest` (`wallet_id`, `optional cursor`, `int32 page_size`) | `GetWalletLedgerGrpcResponse` (`repeated WalletLedgerItemGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `InitiatePayment` | `[Authorize]` | `InitiatePaymentGrpcRequest` | `InitiatePaymentGrpcResponse` |
| `VerifyPayment` | `[Authorize]` | `VerifyPaymentGrpcRequest` (`authority_or_token`, `bool is_gateway_status_ok`) | `VerifyPaymentGrpcResponse` |
| `GetMyPaymentHistory` | `[Authorize]` | `GetMyPaymentHistoryGrpcRequest` (`optional int32 status`, `optional cursor`, `int32 page_size`) | `GetMyPaymentHistoryGrpcResponse` (`repeated PaymentTransactionGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `AdminAdjustWallet` | `CommercialOrAbove` | `AdminAdjustWalletGrpcRequest` (`idempotency_key`, `wallet_id`, `double amount_delta`, `description`) | `AdminAdjustWalletGrpcResponse` (`double balance_after`) |
| `RefundPayment` | `CommercialOrAbove` | `RefundPaymentGrpcRequest` (`idempotency_key`, `payment_id`, `optional description`) | `RefundPaymentGrpcResponse` (`double refunded_amount`) |

* **جزئیات پیام‌های پرداخت و کیف پول:**
  * `UserWalletGrpcDto`: `wallet_id`, `user_id`, `currency`, `optional label`, `bool is_default`, `bool is_active`, `double balance`, `double locked_balance`, `double available_balance`, `created_at_utc`, `optional updated_at_utc`.
  * `WalletLedgerItemGrpcDto`: `id`, `wallet_id`, `int32 type`, `double amount_delta`, `double balance_after`, `currency`, `optional reference_entity_id`, `optional description`, `created_at_utc`.
  * `InitiatePaymentGrpcRequest`: `idempotency_key`, `int32 purpose`, `reference_entity_id`, `int32 gateway`, `optional wallet_id`, `optional double top_up_amount`, `optional promo_code`, `bool use_wallet_balance`, `optional double requested_wallet_amount`.
  * `InitiatePaymentGrpcResponse`: `payment_id`, `int32 status` (`1=Pending, 2=Succeeded, 3=Failed, 4=Refunded, 5=Expired`), `int32 gateway`, `double base_amount`, `double discount_amount`, `double wallet_amount_used`, `double gateway_payable_amount`, `currency`, `optional authority_or_token`, `optional payment_url`, `optional expires_at_utc`.
  * `VerifyPaymentGrpcResponse`: `payment_id`, `int32 status`, `optional reference_id`, `optional failure_reason`, `optional paid_at_utc`.
  * `PaymentTransactionGrpcDto`: `payment_id`, `user_id`, `optional wallet_id`, `int32 purpose`, `reference_entity_id`, `optional promo_code_id`, `double base_amount`, `double discount_amount`, `double wallet_amount_used`, `double gateway_payable_amount`, `currency`, `int32 gateway`, `optional authority_or_token`, `optional reference_id`, `int32 status`, `optional failure_reason`, `optional expires_at_utc`, `optional paid_at_utc`, `optional refunded_at_utc`, `created_at_utc`.

#### ۶.۳. کنترلر REST بازگشت درگاه پرداخت (`PaymentCallbackController`)
* **مسیر:** `GET /api/payments/callback/{gateway}`
* **Query ورودی از درگاه:** `authority` (`string?`)، `status` (`string?`، پیش‌فرض `"OK"`).
* **رفتار:** پس از اجرای `VerifyPaymentCommand`، کلاینت را به `BillingOptions.CallbackRedirectUri` (تضمین‌شده با `IsSafeDeepLink()`) با QueryString زیر Redirect می‌کند:
  * در موفقیت/تایید: `?gateway=...&paymentId=...&status=...&referenceId=...`
  * در خطا: `?gateway=...&status=failed&errorCode=...`

---

### ۷. سرویس‌های پنل مدیریت (Zero-Trust)، تنظیمات پویا و ترندها

#### ۷.۱. `AdminGrpc` (`ekip.admin.v1` — `admin.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `AdminLogin` | عمومی | `AdminLoginGrpcRequest` (`user_name`, `password`, `optional totp_code`, `optional ip_address`, `optional user_agent`) | `AdminAuthTokensGrpcResponse` |
| `AdminRefreshToken` | عمومی | `AdminRefreshTokenGrpcRequest` (`refresh_token`, `optional ip_address`) | `AdminAuthTokensGrpcResponse` |
| `AdminLogout` | `AdminBasic` | `AdminLogoutGrpcRequest` (خالی) | `AdminOperationGrpcResponse` (`bool success`) |
| `SetupAdminTwoFactor` | `AdminBasic` | `SetupAdminTwoFactorGrpcRequest` (خالی) | `SetupAdminTwoFactorGrpcResponse` (`totp_secret`, `otp_auth_uri`) |
| `ActivateAdminTwoFactor` | `AdminBasic` | `ActivateAdminTwoFactorGrpcRequest` (`string totp_code`) | `AdminOperationGrpcResponse` (`bool success`) |
| `GetCurrentAdminProfile` | `AdminMfa` | `GetCurrentAdminProfileGrpcRequest` (خالی) | `AdminAccountGrpcDto` |
| `ChangeUserAccountStatus` | `ModeratorOrAbove` | `ChangeUserAccountStatusGrpcRequest` (`target_user_id`, `int32 new_status`, `optional reason`, `optional ip_address`) | `AdminOperationGrpcResponse` (`bool success`) |
| `GetAdminAuditLogs` | `ModeratorOrAbove` | `GetAdminAuditLogsGrpcRequest` (`optional admin_id`, `optional int32 action_type`, `optional target_entity`, `optional cursor`, `int32 page_size`) | `GetAdminAuditLogsGrpcResponse` (`repeated AdminAuditLogItemGrpcDto items`, `optional next_cursor`, `bool has_more`) |
| `CreateAdminAccount` | `SuperAdminMfa` | `CreateAdminAccountGrpcRequest` (`user_name`, `email`, `first_name`, `last_name`, `password`, `int32 role`, `repeated allowed_ips`, `repeated permissions`, `optional ip_address`) | `CreateAdminAccountGrpcResponse` (`string admin_id`) |
| `UpdateAdminAccess` | `SuperAdminMfa` | `UpdateAdminAccessGrpcRequest` (`target_admin_id`, `int32 role`, `repeated allowed_ips`, `repeated permissions`, `bool is_active`, `optional reason`, `optional ip_address`) | `AdminOperationGrpcResponse` (`bool success`) |
| `DeactivateAdminAccount` | `SuperAdminMfa` | `DeactivateAdminAccountGrpcRequest` (`target_admin_id`, `optional reason`, `optional ip_address`) | `AdminOperationGrpcResponse` (`bool success`) |
| `RevokeAllAdminSessions` | `SuperAdminMfa` | `RevokeAllAdminSessionsGrpcRequest` (`target_admin_id`, `optional reason`, `optional ip_address`) | `RevokeAllAdminSessionsGrpcResponse` (`int32 revoked_count`) |

* **نکته جریان ورود ادمین (2FA):** اگر `AdminAuthTokensGrpcResponse.requires_two_factor_setup == true` باشد، فرانت‌اند باید با همان `access_token` (تحت `AdminBasic`) متدهای `SetupAdminTwoFactor` و سپس `ActivateAdminTwoFactor` را صدا بزند.
* `AdminAccountGrpcDto`: `admin_id`, `user_name`, `email`, `first_name`, `last_name`, `int32 role` (`1=SuperAdmin, 2=Moderator, 3=SupportAgent, 4=CommercialAgent`), `bool is_two_factor_activated`, `bool is_active`, `optional last_login_at_utc`, `repeated string allowed_ips`, `repeated string permissions`, `created_at_utc`.
* `AdminAuditLogItemGrpcDto`: `id`, `admin_id`, `admin_user_name`, `int32 action_type` (`1..13`), `target_entity`, `target_id`, `optional old_value_json`, `new_value_json`, `optional reason`, `admin_ip_address`, `created_at_utc`.

#### ۷.۲. `ConfigurationGrpc` (`ekip.configuration.v1` — `Configuration.proto`)
* `GetPublicSettings` (عمومی): `GetPublicSettingsGrpcRequest` (خالی) ← `GetPublicSettingsGrpcResponse` (`repeated PublicSettingGrpcDto items` شامل `key`, `value_json`, `optional updated_at_utc`, `created_at_utc`).
* `GetPublicSettingByKey` (عمومی): `GetPublicSettingByKeyGrpcRequest` (`string key`) ← `PublicSettingGrpcDto`.
* `GetAllSettings` (`AdminMfa`): `GetAllSettingsGrpcRequest` (`optional key_prefix`, `optional bool is_public`, `optional cursor`, `int32 page_size`) ← `GetAllSettingsGrpcResponse` (`repeated SystemSettingGrpcDto items`, `optional next_cursor`, `bool has_more`).
  * `SystemSettingGrpcDto`: `id`, `key`, `value_json`, `description`, `bool is_public`, `created_by_admin_id`, `optional updated_by_admin_id`, `created_at_utc`, `optional updated_at_utc`.
* `UpsertSystemSetting` (`SuperAdminMfa`): `UpsertSystemSettingGrpcRequest` (`key`, `value_json`, `description`, `bool is_public`, `optional ip_address`) ← `UpsertSystemSettingGrpcResponse` (`string setting_id`).
* `DeleteSystemSetting` (`SuperAdminMfa`): `DeleteSystemSettingGrpcRequest` (`key`, `optional reason`, `optional ip_address`) ← `ConfigurationOperationGrpcResponse` (`bool success`).

#### ۷.۳. `TrendGrpc` (`ekip.trend.v1` — `trend.proto`)
* `GetCityTrends` (عمومی): `GetCityTrendsGrpcRequest` (`string city_id`, `optional int32 type`, `int32 limit`) ← `GetCityTrendsGrpcResponse` (`repeated CityTrendItemGrpcDto items` شامل `id`, `city_id`, `int32 type`, `keyword`, `double trend_score`, `int32 active_ekips_count`, `int32 rank`, `calculated_at_utc`).
* `GetPopularSearchQueries` (عمومی): `GetPopularSearchQueriesGrpcRequest` (`string city_id`, `int32 limit`) ← `GetPopularSearchQueriesGrpcResponse` (`repeated PopularSearchQueryGrpcDto items` شامل `query`, `int64 search_count`).
* `LogSearchQuery` (عمومی، اختیاری با JWT): `LogSearchQueryGrpcRequest` (`string city_id`, `string query`, `int32 results_count`) ← `LogSearchQueryGrpcResponse` (`bool success`).
* `RefreshCityTrends` (`ModeratorOrAbove`): `RefreshCityTrendsGrpcRequest` (`string city_id`) ← `RefreshCityTrendsGrpcResponse` (`int32 generated_count`).

---

### ۸. سرویس مدیریت رسانه و آپلود فایل (`MediaGrpc`)

#### ۸.۱. `MediaGrpc` (`ekip.media.v1` — `media.proto`)

| متد RPC | دسترسی | Request | Response |
| :--- | :--- | :--- | :--- |
| `RequestMediaUpload` | `[Authorize]` | `RequestMediaUploadGrpcRequest` | `RequestMediaUploadGrpcResponse` |
| `CompleteMediaUpload` | `[Authorize]` | `CompleteMediaUploadGrpcRequest` (`idempotency_key`, `media_asset_id`) | `MediaAssetGrpcDto` |
| `GetMyMediaAssets` | `[Authorize]` | `GetMyMediaAssetsGrpcRequest` (`optional int32 usage_context`, `optional int32 moderation_status`, `optional cursor`, `optional int32 page_size`) | `GetMediaAssetsPagedGrpcResponse` |
| `GetMediaAsset` | عمومی (اختیاری با JWT) | `GetMediaAssetGrpcRequest` (`string media_asset_id`) | `MediaAssetGrpcDto` |
| `GetMediaReadUrl` | عمومی (اختیاری با JWT) | `GetMediaReadUrlGrpcRequest` (`string media_asset_id`) | `MediaReadUrlGrpcResponse` |
| `GetPendingModerationMedia` | `ModeratorOrAbove` | `GetPendingModerationMediaGrpcRequest` (`optional int32 moderation_status`, `optional cursor`, `optional int32 page_size`) | `GetMediaAssetsPagedGrpcResponse` |
| `GetMediaAssetByAdmin` | `ModeratorOrAbove` | `GetMediaAssetGrpcRequest` (`string media_asset_id`) | `MediaAssetGrpcDto` |
| `GetMediaReadUrlByAdmin` | `ModeratorOrAbove` | `GetMediaReadUrlGrpcRequest` (`string media_asset_id`) | `MediaReadUrlGrpcResponse` |
| `ModerateMediaByAdmin` | `ModeratorOrAbove` | `ModerateMediaByAdminGrpcRequest` (`media_asset_id`, `bool approve`, `optional reason`, `optional ip_address`) | `MediaActionGrpcResponse` (`bool success`) |

* **Enumهای کلیدی رسانه:**
  * `MediaUsageContext`: `1=EkipCover`, `2=UserAvatar`, `3=UserBanner`, `4=ChatAttachment`, `5=ChatTheme`, `6=AbuseReportEvidence`, `7=FaceVerificationSelfie` (ذخیره خصوصی در `ekip-private`، بدون انتظار اسکن NSFW).
  * `MediaModerationStatus`: `1=Pending`, `2=Approved`, `3=Rejected`, `4=EscalatedToAdmin`.
* **جزئیات پیام‌های `media.proto`:**
  * `RequestMediaUploadGrpcRequest`: `int32 usage_context`, `string content_type`, `int64 file_size_bytes`, `optional string file_name`.
  * `RequestMediaUploadGrpcResponse`: `string media_asset_id`, `string storage_key`, `string upload_url`, `Timestamp expires_at_utc`, `map<string, string> required_headers` (هدرهای الزامی هنگام آپلود مستقیم فایل به `upload_url`).
  * `MediaReadUrlGrpcResponse`: `string media_asset_id`, `string read_url`, `bool is_public_url`, `optional Timestamp expires_at_utc`.
  * `MediaAssetGrpcDto`: `id`, `uploader_id`, `int32 usage_context`, `storage_key`, `int32 moderation_status`, `optional double nsfw_probability`, `optional string error`, `optional Timestamp scanned_at_utc`, `Timestamp created_at_utc`, `optional Timestamp updated_at_utc`, `optional string public_url`.
  * `GetMediaAssetsPagedGrpcResponse`: `repeated MediaAssetGrpcDto items`, `optional string next_cursor`, `bool has_more`.

---

### ۹. لایه API، gRPC-Web، CORS و Distributed Rate Limiting

* **ترتیب واقعی Middlewareها در `Program.cs`:**
  1. `app.MapDefaultEndpoints()`
  2. `app.UseExceptionHandler()`
  3. `app.MapOpenApi()`
  4. `app.UseRouting()`
  5. `app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true })`
  6. `app.UseCors(CorsOptions.PolicyName)`
  7. `app.UseAuthentication()` و `app.UseAuthorization()`
  8. ثبت سرویس‌ها با `app.MapGrpcService<...>().RequireCors(CorsOptions.PolicyName)` برای هر ۱۹ سرویس gRPC (به‌علاوه `MapControllers()`)
  9. `GrpcRateLimitInterceptor` به‌صورت Interceptor روی gRPC (`options.Interceptors.Add<GrpcRateLimitInterceptor>()`).

* **`CorsOptions` (بخش `Cors`):**
  * `PolicyName = "EkipCors"`، `AllowedOrigins`، `AllowedHeaders`، `AllowedMethods` و `ExposedHeaders` شامل `x-retry-after-seconds` و `x-rate-limit-policy`؛ `PreflightMaxAgeMinutes`؛ `AllowCredentials`.
  * سرویس `AddCors` با `.WithOrigins(...).WithHeaders(...).WithExposedHeaders(...).SetPreflightMaxAge(...)` و در صورت `AllowCredentials` افزودن `.AllowCredentials()`.
  * `MapInboundClaims = false` در گزینه‌های JWT (تا Claimهای `sub`/`sid` تغییر نام ندهند).

* **`GrpcRateLimitInterceptor` (`Ekip.Api/gRPC/GrpcRateLimitInterceptor.cs`):**
  * انتخاب Policy از `RateLimitOptions` و ارزیابی سهمیه از طریق `IRateLimiterService` (`RedisGcraRateLimiter`).
  * **استراتژی کلیدها (`KeyStrategy`):** `Ip`، `UserId` (از JWT Claim `sub`) و `UserOrIp` (اولویت UserId، در نبود آن IP).
  * **رفتار خطا:** در صورت خطای Redis بر اساس `FailOpen` یا `FailClosed` تصمیم می‌گیرد.
  * در صورت عبور از سهمیه: `StatusCode.ResourceExhausted` با ترِیلرهای `x-retry-after-seconds` و `x-rate-limit-policy` و کد خطای محدودیت نرخ برگردانده می‌شود.

* **`RateLimitOptions` / `RateLimitOptionsValidator` (بخش `RateLimiting`):** شامل `Enabled`, `FailOpenOnRedisError`, `KeyPrefix` و لیست Policyها (`Name`, `PermitLimit`, `WindowSeconds`, ...).

