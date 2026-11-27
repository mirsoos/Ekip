# 🛡️ مستندات لایه API، سرویس‌های gRPC، پرداخت REST و سخت‌سازی امنیتی (`Ekip.Api`)

---

### ۱. معماری احراز هویت دوگانه و Security Hardening

#### الف) دو Scheme ایزوله احراز هویت (`Program.cs`)
در `Ekip.Api/Program.cs` دو Scheme کاملاً مجزا با کلید امضا، `Issuer` و `Audience` متفاوت پیکربندی شده‌اند (`ClockSkew = TimeSpan.Zero` و `MapInboundClaims = false`):
1. **`Bearer` (پیش‌فرض کاربران - `JwtBearerDefaults.AuthenticationScheme`):** متصل به `JwtOptions` (بخش `Jwt`)؛ `NameClaimType = sub`.
2. **`AdminBearer` (پنل ادمین Zero-Trust - `AdminAuthConstants.AuthenticationScheme`):** متصل به `AdminJwtOptions` (بخش `AdminJwt`)؛ `NameClaimType = sub` و `RoleClaimType = "role"`.

#### ب) Policyهای مجوزدهی (`AdminAuthConstants`)
تمام Policyهای ادمین به Scheme `AdminBearer` مقید هستند و Claim `actor_type = "admin"` را الزامی می‌کنند:

| نام Policy (کد / رشته) | شروط دسترسی | کاربرد |
| :--- | :--- | :--- |
| `AdminBasicPolicy` (`"AdminBasic"`) | `AdminBearer` + `actor_type == "admin"` | ورود اولیه ادمین پیش از تکمیل 2FA (`SetupAdminTwoFactor`, `ActivateAdminTwoFactor`, `AdminLogout`, `AdminRefreshToken`). |
| `AdminMfaPolicy` (`"AdminMfa"`) | `AdminBasic` + `mfa_verified == "true"` | عملیات نیازمند احراز هویت دو مرحله‌ای (`GetCurrentAdminProfile`, `GetAllSettings`). |
| `SuperAdminMfaPolicy` (`"SuperAdminMfa"`) | `AdminMfa` + `Role == SuperAdmin` | مدیریت حساب‌های ادمین (`CreateAdminAccount`, `UpdateAdminAccess`, `DeactivateAdminAccount`, `RevokeAllAdminSessions`) و تغییر/حذف تنظیمات (`UpsertSystemSetting`, `DeleteSystemSetting`). |
| `ModeratorOrAbovePolicy` (`"ModeratorOrAbove"`) | `AdminMfa` + `SuperAdmin` یا `Moderator` | مدیریت وضعیت کاربران (`ChangeUserAccountStatus`)، بررسی گزارش تخلف (`ResolveAbuseReport`)، مشاهده لاگ ادمین‌ها (`GetAdminAuditLogs`) و بازمحاسبه ترندها (`RefreshCityTrends`). |
| `SupportOrAbovePolicy` (`"SupportOrAbove"`) | `AdminMfa` + `SuperAdmin` یا `SupportAgent` | پاسخ ادمین به تیکت‌ها، بستن و مشاهده تیکت با دسترسی ادمین (`SupportGrpcService`). |
| `CommercialOrAbovePolicy` (`"CommercialOrAbove"`) | `AdminMfa` + `SuperAdmin` یا `CommercialAgent` | تنظیم دستی کیف پول و عودت وجه (`AdminAdjustWallet`, `RefundPayment`)، مدیریت کد تخفیف (`CreatePromoCode`) و مدیریت کشور/استان/شهر (`LocationGrpcService`). |

#### ج) حذف شناسه‌های قابل جعل عامل (Anti-Spoofing) و `ServerCallContextExtensions`
* در تمام قراردادهای `.proto`، شناسه‌های قابل جعل عامل (`user_id`, `creator_id`, `sender_id`, `admin_id`, `reporter_id`, `author_id` و...) از Requestها حذف شده‌اند و سرور شناسه واقعی را مستقیماً از JWT Claims استخراج می‌کند:
  * `GetAuthenticatedUserId()`: استخراج اجباری `sub` به صورت `Guid` (در صورت نبود یا نامعتبر بودن `StatusCode.Unauthenticated`).
  * `TryGetAuthenticatedUserId()`: استخراج اختیاری `sub` برای متدهای عمومی/نیمه‌عمومی (مثلاً `GetEkipDetails`, `GetEkipFeed`, `LogSearchQuery`)؛ در صورت احراز هویت با توکن ادمین (`actor_type == "admin"`) مقدار `null` برمی‌گرداند.
  * `GetAuthenticatedSessionId()`: استخراج `sid` از JWT جهت مدیریت نشست فعلی (مانند `Logout` و `RevokeSession`).
  * `ResolveClientIpAddress(requestedIpAddress)`: استفاده از IP ارسالی یا IP اتصال `HttpContext.Connection.RemoteIpAddress`.
* **تفکیک متدهای کاربر و ادمین در `SupportGrpcService`:** برای جلوگیری از تداخل سطح دسترسی، متدهای ادمین به صورت مجزا با Policy `SupportOrAbovePolicy` تعریف شده‌اند (`ReplyToTicketByAdmin`, `CloseTicketByAdmin`, `GetTicketDetailsByAdmin`) و متدهای کاربر با `[Authorize]` و `IsAdmin = false` اجرا می‌شوند (`ReplyToTicketByUser`, `CloseTicket`, `GetTicketDetails`, `CreateTicket`, `GetUserTickets`).

---

### ۲. فهرست کامل ۱۸ سرویس gRPC و فایل‌های `.proto`

| سرویس gRPC | فایل `.proto` | متدهای RPC و سطح دسترسی |
| :--- | :--- | :--- |
| `UserGrpcService` (`UserGrpc`) | `User.proto` | عمومی: `RegisterUser`, `Login`, `RefreshToken` <br> `[Authorize]`: `GetUserProfile`, `SetMoodWidget`, `UpdateUserSocialLinks`, `UpdateUserInterests`, `UpdateProfileDetails`, `Logout`, `RevokeSession`, `GetUserActiveSessions` |
| `UserRelationGrpcService` (`UserRelationGrpc`) | `user_relation.proto` | `[Authorize]`: `SendFriendRequest`, `RespondFriendRequest`, `UnfollowUser`, `BlockUser`, `UnblockUser` |
| `EkipGrpcService` (`EkipGrpc`) | `ekip.proto` | `[Authorize]`: `CreateEkip`, `CheckInMember` <br> عمومی/اختیاری (`TryGetAuthenticatedUserId`): `GetEkipDetails`, `GetEkipFeed` |
| `EkipApplicationGrpcService` (`EkipApplicationGrpc`) | `ekip_application.proto` | `[Authorize]`: `ApplyToEkip`, `ApproveEkipApplication`, `RejectEkipApplication` |
| `BookmarkGrpcService` (`BookmarkGrpc`) | `bookmark.proto` | `[Authorize]`: `SaveEkip`, `UnsaveEkip`, `GetMySavedEkips` |
| `MessagingGrpcService` (`MessagingGrpc`) | `messaging.proto` | `[Authorize]`: `StartDirectConversation`, `SendMessage`, `MarkAsRead`, `EditChatMessage`, `DeleteChatMessage`, `GetConversations`, `GetConversationMessages` |
| `AiGrpcService` (`AiGrpc`) | `ai.proto` | `[Authorize]`: `StartAiConversation`, `RenameAiConversation`, `DeleteAiConversation`, `SendAiMessage`, `GetUserAiConversations`, `GetAiConversationMessages`, `GetAiQuotaStatus` |
| `NotificationGrpcService` (`NotificationGrpc`) | `notification.proto` | `[Authorize]`: `MarkNotificationAsRead`, `MarkAllNotificationsAsRead`, `GetUserNotifications`, `GetUnreadNotificationsCount` |
| `GamificationGrpcService` (`GamificationGrpc`) | `Gamification.proto` | `[Authorize]`: `GetReputationHistory` |
| `ProfileReviewGrpcService` (`ProfileReviewGrpc`) | `profile_review.proto` | `[Authorize]`: `SubmitProfileReview` |
| `ModerationGrpcService` (`ModerationGrpc`) | `moderation.proto` | `[Authorize]`: `SubmitAbuseReport` <br> `ModeratorOrAbove`: `ResolveAbuseReport` |
| `SupportGrpcService` (`SupportGrpc`) | `support.proto` | `[Authorize]`: `CreateTicket`, `ReplyToTicketByUser`, `CloseTicket`, `GetUserTickets`, `GetTicketDetails` <br> `SupportOrAbove`: `ReplyToTicketByAdmin`, `CloseTicketByAdmin`, `GetTicketDetailsByAdmin` |
| `PromoCodeGrpcService` (`PromoCodeGrpc`) | `promo_code.proto` | `[Authorize]`: `ConsumePromoCode`, `ValidatePromoCode` <br> `CommercialOrAbove`: `CreatePromoCode` |
| `LocationGrpcService` (`LocationGrpc`) | `location.proto` | عمومی: `GetActiveCountries`, `GetCountryByIsoCode`, `GetProvincesByCountry`, `GetCitiesByProvince`, `SearchCities`, `FindNearestCity` <br> `CommercialOrAbove`: `CreateCountry`, `UpdateCountry`, `CreateProvince`, `UpdateProvince`, `CreateCity`, `UpdateCity` |
| `BillingGrpcService` (`BillingGrpc`) | `billing.proto` | `[Authorize]`: `CreateWallet`, `UpdateWalletSettings`, `DeactivateWallet`, `ActivateWallet`, `GetMyWallets`, `GetWalletLedger`, `InitiatePayment`, `VerifyPayment`, `GetMyPaymentHistory` <br> `CommercialOrAbove`: `AdminAdjustWallet`, `RefundPayment` |
| `AdminGrpcService` (`AdminGrpc`) | `admin.proto` | عمومی: `AdminLogin` <br> `AdminBasic`: `AdminRefreshToken`, `AdminLogout`, `SetupAdminTwoFactor`, `ActivateAdminTwoFactor` <br> `AdminMfa`: `GetCurrentAdminProfile` <br> `ModeratorOrAbove`: `ChangeUserAccountStatus`, `GetAdminAuditLogs` <br> `SuperAdminMfa`: `CreateAdminAccount`, `UpdateAdminAccess`, `DeactivateAdminAccount`, `RevokeAllAdminSessions` |
| `ConfigurationGrpcService` (`ConfigurationGrpc`) | `Configuration.proto` | عمومی: `GetPublicSettings`, `GetPublicSettingByKey` <br> `AdminMfa`: `GetAllSettings` <br> `SuperAdminMfa`: `UpsertSystemSetting`, `DeleteSystemSetting` |
| `TrendGrpcService` (`TrendGrpc`) | `trend.proto` | عمومی/اختیاری: `GetCityTrends`, `GetPopularSearchQueries`, `LogSearchQuery` <br> `ModeratorOrAbove`: `RefreshCityTrends` |

---

### ۳. کنترلر REST بازگشت درگاه پرداخت و `BillingOptions`

* **`PaymentCallbackController` (`Ekip.Api/Controllers/PaymentCallbackController.cs`):**
  * مسیر: `GET api/payments/callback/{gateway}`
  * اعتبارسنجی نام درگاه (`PaymentGateway` غیر از `InternalWallet`)، اجرای `VerifyPaymentCommand` و ریدایرکت امن کلاینت به `BillingOptions.CallbackRedirectUri` همراه با QueryStringهای `gateway`, `status`, `paymentId`, `referenceId` (یا `errorCode`).
* **`BillingOptions` (`Ekip.Api/Options/BillingOptions.cs`):**
  * خواندن بخش `Billing` و اعتبارسنجی Fail-Fast هنگام استارتاپ با `StringExtensions.IsSafeDeepLink()` (فقط آدرس‌های معتبر `https://` یا دیپ‌لینک `ekip://` و مسیرهای نسبی امن مجاز هستند تا از Open Redirect جلوگیری شود).
