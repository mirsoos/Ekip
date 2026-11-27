# 🏛️ مستندات معماری کاربردی، CQRS و لایه API (Application, Messaging & Tests)
## 🧱 پل `Ekip.Application` ⇄ `Ekip.Persistence`، اسلایس‌های CQRS، کانسومرها و تست‌ها

---

### ۱. پکیج‌ها و تصمیمات لایسنسی قفل‌شده

| پروژه | پکیج / ابزار | نسخه | دلیل فنی و لایسنسی |
| :--- | :--- | :--- | :--- |
| `Ekip.Application` | `MediatR` | `12.5.0` | پین‌شده در آخرین نسخه رایگان Apache 2.0 (پرهیز از لایسنس RPL-1.5/تجاری نسخه‌های ۱۳+ و پرهیز از باگ Open-Generic `static abstract` روی `IResult<TSelf>` در سورس‌ژنراتورها). ایزوله‌شده پشت قراردادهای `ICommand`/`IQuery`. |
| `Ekip.Application` | `FluentValidation.DependencyInjectionExtensions` | `12.2.0` | اعتبارسنجی ورودی‌ها تحت Apache 2.0؛ برای `Mappings/` از مپینگ دستی استفاده می‌شود (بدون `AutoMapper`). |
| `Ekip.Application` | `Microsoft.Extensions.Logging.Abstractions` | `10.0.15` | ثبت لاگ ساختاریافته در Pipeline Behaviorها. |
| `Ekip.Persistence` | `Dapper` | `2.1.89` | اجرای کوئری‌های پرسرعت سمت Read. |
| `Ekip.Persistence` | `MassTransit.EntityFrameworkCore` | `8.5.12` | دانگریدشده از `9.2.6` به آخرین سری رایگان Apache 2.0 برای Transactional Outbox. |
| `Ekip.Api` | `Grpc.AspNetCore` | `2.85.0` | سرویس‌های gRPC و Interceptor خطاها. |
| `Ekip.ArchitectureTests` | `xunit.v3` + `TngTech.ArchUnitNET.xUnitV3` | `3.2.2` / `0.13.5` | تست‌های معماری (`<OutputType>Exe</OutputType>`). |

---

### ۲. جداسازی مسیر Write و Read (CQRS Data Access)

* **سمت Write (EF Core + Repositoryهای اختصاصی):**
  * قراردادهای Repository صرفاً روی موجودیت‌های `IAggregateRoot` در `Ekip.Application/Interfaces/Repositories/` تعریف و در `Ekip.Persistence/Repositories/` پیاده‌سازی می‌شوند.
  * لایه `Ekip.Application` هیچ وابستگی به `Microsoft.EntityFrameworkCore` یا SQL خام ندارد؛ عملیات حساس (`FOR UPDATE` روی `UserWallet`، `FOR UPDATE SKIP LOCKED` روی `PaymentTransaction`، آپدیت اتمیک `ExecuteUpdateAsync` روی `PromoCode`/`Ekip` و `Include` گراف فرزندها) درون `Ekip.Persistence` کپسوله می‌ماند.
* **سمت Read (Dapper + `NpgsqlDataSource` مشترک):**
  * `ISqlConnectionFactory` (در `Ekip.Application/Interfaces/`) با خروجی `ValueTask<DbConnection>` (پشتیبانی از `OpenAsync` و `await using`) در `SqlConnectionFactory` پیاده‌سازی شده و `DefaultTypeMap.MatchNamesWithUnderscores = true` را ست می‌کند.
  * یک **`NpgsqlDataSource` Singleton مشترک** (مجهز به `UseLoggerFactory`، `UseVector()` و `UseNetTopologySuite()`) بین `AddDbContextPool<EkipDbContext>` و `SqlConnectionFactory` به اشتراک گذاشته شده است تا Pool و Telemetry در Aspire یکپارچه بماند.

---

### ۳. قرارداد صفحه‌بندی (`CursorPagedResult<T>` و `CursorCodec`)

* **الگوی `pageSize + 1`:** کوئری‌های Read با `LIMIT @PageSize + 1` اجرا می‌شوند تا بدون نیاز به کوئری `COUNT(*)` وضعیت `HasMore` مشخص شود.
* **قرارداد واحد `string? Cursor` / `string? NextCursor` (الگوی هیبرید):**
  * در لیست‌های تک‌کلیدی مبتنی بر UUIDv7 (چت، نوتیفیکیشن، لجرها، بوکمارک‌ها): رشته استاندارد `"D"` خود `Guid` بدون Base64 (`CursorCodec.EncodeId` / `TryDecodeId` با `Guid.TryParseExact(..., "D")`).
  * در فیدهای چندستونی (فاصله مکانی PostGIS، تاریخ رویداد، جستجوی شهرها، نشست‌های فعال): ساختار `struct` با `System.Buffers.Text.Base64Url` و `stackalloc` همراه با سقف طول `512` کاراکتر (`CursorCodec.EncodeComposite<T>` / `TryDecodeComposite<T>`).

---

### ۴. قراردادهای CQRS، Behaviorها و `IUnitOfWork`

* **قراردادها (`Ekip.Application/Contracts/`):** `ICommand`, `ICommand<TValue>`, `IQuery<TValue>` به همراه مارکرهای `IBaseCommand` و `IBaseQuery` همگی به خروجی `Result` / `Result<TValue>` مقید هستند.
* **پایپ‌لاین (`Ekip.Application/Behaviors/`):**
  1. **`LoggingBehavior` (خارجی‌ترین لایه):** سنجش زمان با `Stopwatch.GetTimestamp()`، عدم لاگ کردن بدنه `request` جهت حفظ امنیت PII/توکن‌ها، تفکیک `ErrorType.Failure` (`LogError`) از ردشدن‌های عادی بیزینس (`LogInformation`)، هشدار کندی بالای `500ms` (`LogWarning`)، و مستثنی کردن `OperationCanceledException` ناشی از کنسل شدن کلاینت (`LogDebug`).
  2. **`ValidationBehavior`:** مقید به `where TResponse : struct, IResult<TResponse>` (فراخوانی `TResponse.Failure(...)` بدون Reflection/Boxing)، پیمایش ترتیبی `foreach` روی Validatorها (ایمن در برابر همزمانی `DbContext`)، استخراج `field` در `Metadata` و محافظت از فرمت `MODULE.ERROR_CODE` (فالبک به `GENERAL.VALIDATION_ERROR` در صورت فراموشی `.WithErrorCode()`).
* **`IUnitOfWork` (مسیر Outbox-First):**
  * `SaveChangesAsync`: پیش از `DbContext.SaveChangesAsync()`، رویدادهای `GetDomainEvents()` را به `IPublishEndpoint?` تحویل می‌دهد و پس از ذخیره موفق `ClearDomainEvents()` را فراخوانی می‌کند (`o.UseBusOutbox()` در MassTransit فعال است).
  * `ExecuteInTransactionAsync`: اجرای کل چرخه Load/Mutate/Save تراکنش‌های قفل‌دار (`FOR UPDATE` / `ExecuteUpdateAsync`) درون `CreateExecutionStrategy().ExecuteAsync(...)`؛ با `ChangeTracker.Clear()` خودکار در Retry و Rollback خودکار در صورت بازگشت `IResult { IsFailure: true }`.

---

### ۵. اسلایس‌های CQRS و DTOها در `Ekip.Application`

لایه کاربردی شامل **۱۶ ماژول** در `Ekip.Application/Features/` است:

| ماژول | Commandها | Queryها | DTOهای کلیدی (`Ekip.Application/DTOs/`) |
| :--- | :--- | :--- | :--- |
| **`User`** | `RegisterUser`, `LoginWithPassword`, `RefreshToken`, `Logout`, `RevokeSession`, `GetUserActiveSessions`, `SetMoodWidget`, `UpdateUserSocialLinks`, `UpdateUserInterests`, `UpdateUserProfileDetails`, `SendFriendRequest`, `RespondFriendRequest`, `UnfollowUser`, `BlockUser`, `UnblockUser` | `GetUserProfile` | `AuthTokensDto`, `UserDeviceSessionDto`, `UserSessionCursor`, `UserProfileDtos` |
| **`Location`** (فاز ۴) | `CreateCountry`, `UpdateCountry`, `CreateProvince`, `UpdateProvince`, `CreateCity`, `UpdateCity` | `GetActiveCountries`, `GetCountryByIsoCode`, `GetProvincesByCountry`, `GetCitiesByProvince`, `SearchCities`, `FindNearestCity` | `CountryDto`, `ProvinceDto`, `CityDto`, `CitySearchItemDto`, `CitySearchCursor`, `ResolvedLocationDto` |
| **`Billing`** (فاز ۴) | `CreateWallet`, `UpdateWalletSettings`, `DeactivateWallet`, `ActivateWallet`, `InitiatePayment`, `VerifyPayment`, `AdminAdjustWallet`, `RefundPayment` | `GetUserWallets`, `GetWalletLedger`, `GetUserPaymentHistory` | `UserWalletDto`, `WalletLedgerItemDto`, `PaymentTransactionDto`, `InitiatePaymentResultDto`, `VerifyPaymentResultDto` |
| **`Admin`** (فاز ۵) | `AdminLogin`, `AdminRefreshToken`, `AdminLogout`, `SetupAdminTwoFactor`, `ActivateAdminTwoFactor`, `ChangeUserAccountStatus`, `CreateAdminAccount`, `UpdateAdminAccess`, `DeactivateAdminAccount`, `RevokeAllAdminSessions` | `GetCurrentAdminProfile`, `GetAdminAuditLogs` | `AdminAuthTokensDto`, `AdminAccountDto`, `AdminTwoFactorSetupDto`, `AdminAuditLogItemDto` |
| **`Configuration`** (فاز ۵) | `UpsertSystemSetting`, `DeleteSystemSetting` | `GetPublicSettings`, `GetPublicSettingByKey`, `GetAllSettings` | `PublicSettingDto`, `SystemSettingDto` |
| **`Trend`** (فاز ۵) | `LogSearchQuery`, `RefreshCityTrends` | `GetCityTrends`, `GetPopularSearchQueries` | `CityTrendItemDto`, `PopularSearchQueryDto` |
| **`Ekip`** | `CreateEkip`, `CheckInEkipMember`, `SaveEkip`, `UnsaveEkip` (فاز ۵) | `GetEkipDetails`, `GetEkipFeed`, `GetMySavedEkips` (فاز ۵) | `EkipDetailsDto`, `EkipFeedItemDto`, `EkipJoinCriteriaDto`, `EkipCityFeedCursor`, `EkipSpatialFeedCursor`, `SavedEkipDto` |
| **`EkipApplication`** | `ApplyToEkip`, `ApproveEkipApplication`, `RejectEkipApplication` | — | — |
| **`Messaging`** | `StartDirectConversation`, `SendMessage`, `MarkAsRead`, `EditChatMessage`, `DeleteChatMessage` | `GetConversations`, `GetConversationMessages` | `ConversationListItemDto`, `ConversationListCursor`, `ChatMessageItemDto`, `ChatAttachmentDto` |
| **`AI`** | `StartAiConversation`, `RenameAiConversation`, `DeleteAiConversation`, `SendAiMessage` | `GetUserAiConversations`, `GetAiConversationMessages`, `GetAiQuotaStatus` | `AiConversationSummaryDto`, `AiMessageDto`, `SendAiMessageResultDto`, `AiQuotaStatusDto`, `AiCandidateEkipDto` و... |
| **`Notification`** | `MarkNotificationAsRead`, `MarkAllNotificationsAsRead` | `GetUserNotifications`, `GetUnreadNotificationsCount` | `NotificationItemDto` |
| **`Support`** | `CreateTicket`, `ReplyToTicketByUser`, `ReplyToTicketByAdmin`, `CloseTicket` | `GetUserTickets`, `GetTicketDetails` | `TicketSummaryDto`, `TicketDetailsDto`, `TicketMessageDto` |
| **`Moderation`** | `SubmitAbuseReport`, `ResolveAbuseReport` | — | — |
| **`Discount`** | `CreatePromoCode`, `ConsumePromoCode` | `ValidatePromoCode` | `PromoCodePreviewDto`, `PromoCodeConsumptionDto`, `PromoCodeSnapshotDto` |
| **`Gamification`** | — | `GetReputationHistory` | `ReputationLedgerItemDto` |
| **`Review`** | `SubmitProfileReview` | — | — |

---

### ۶. کانسومرهای MassTransit (`Ekip.Application/Consumers/`)

۲۳ کانسومر رویدادهای دامنه در ۶ زیرپوشه:
* **`Billing/`:** `PaymentSucceededSubscriptionConsumer` (فعال‌سازی یا ارتقای `UserSubscription` هنگام موفقیت پرداخت از نوع `PaymentPurpose.SubscriptionPurchase`).
* **`Notification/`:**
  * امنیتی و مالی (فاز ۴): `NewDeviceLoginNotificationConsumer` (`NewDeviceLogin = 21`)، `TokenReuseDetectedNotificationConsumer` (`SecurityAlert = 22`)، `PaymentSucceededNotificationConsumer` (`PaymentSucceeded = 23`)، `PaymentRefundedNotificationConsumer` (`PaymentRefunded = 24`).
  * سایر رویدادها: `AbuseReportResolvedNotificationConsumer`، `ApplicationApprovedNotificationConsumer`، `ApplicationRejectedNotificationConsumer`، `PromoCodeCreatedNotificationConsumer`، `TicketAnsweredNotificationConsumer`.
* **`Messaging/`:** `ApplicationApprovedSyncConversationConsumer`، `EkipCanceledSyncConversationConsumer`، `EkipPublishedSyncConversationConsumer`، `MemberKickedSyncConversationConsumer`، `MemberLeftSyncConversationConsumer`.
* **`AI/`:** `AiMemoryExtractionConsumer`، `AiQuotaConsumptionSyncConsumer`.
* **`Ekip/`:** `EkipCompletedConsumer`، `EkipCreatedSemanticVectorConsumer`.
* **`Gamification/` & `User/`:** `ProfileReviewModerationCompletedConsumer`، `ProfileReviewSubmittedConsumer`، `UserRegisteredConsumer`، `UserReputationChangedConsumer`.

---

### ۷. مپینگ خطاها و لایه API

* **REST (`ResultExtensions` + `GlobalExceptionHandler`):** نگاشت `ErrorType` به کدهای HTTP (`400`, `401`, `403`, `404`, `409`, `500`) با فرمت RFC 9457 (`application/problem+json`)، نگاشت `OperationCanceledException` به `499` و عدم افشای Stack Trace در `500`.
* **gRPC (`GrpcResultExtensions` + `GrpcExceptionInterceptor`):** نگاشت `ErrorType` به `StatusCode` و ارسال `x-error-code`, `x-error-metadata`, `x-errors-json` در `Trailers` برای متدهای Unary و Streaming.
* مستندات کامل تمام **۱۸ سرویس gRPC**، کنترلر REST پرداخت و معماری **Security Hardening** در فایل [07-api-grpc-and-security-hardening.md](file:///c:/Users/Mirsoos/source/repos/Ekip/docs/07-api-grpc-and-security-hardening.md) قرار دارد.

---

### ۸. پروژه‌های تست (`ArchitectureTests`, `Domain.UnitTests`, `IntegrationTests`)

* **`Ekip.ArchitectureTests` (۲۶ تست در ۶ کلاس):**
  * `LayerDependencyTests` (۴ تست): صفر بودن وابستگی در `Ekip.Domain` و ایزولاسیون `Ekip.Application`.
  * `DomainRulesTests` (۶ تست): کنترل `IAppendOnlyEntity`، یکتایی و الگوی `MODULE.ERROR_CODE` در `Error`های دامنه.
  * `CqrsRulesTests` (۱۰ تست): `sealed` بودن Handler/Validatorها، ممنوعیت `IUnitOfWork` در `IQueryHandler`، الزام `IBaseCommand`/`IBaseQuery`.
  * `PersistenceRulesTests` (۲ تست)، `ConsumerRulesTests` (۲ تست)، `ApiRulesTests` (۲ تست).
* **`Ekip.Domain.UnitTests`:** ۲۰ فایل تست واحد برای موجودیت‌ها و Value Objectهای تمام فازها (از جمله `UserDeviceSessionTests`, `LocationTests`, `BillingTests`, `AdminTests`, `SystemSettingTests`, `SavedEkipAndTrendTests`).
* **`Ekip.IntegrationTests`:** ۲۳ فایل تست یکپارچه End-to-End روی gRPC و پایگاه داده واقعی (با `IntegrationTestWebAppFactory` و `IntegrationTestCollection`).
  * کمک‌متدهای `IntegrationTestBase`: `CreateGrpcChannel`, `RegisterTestUserAsync`, `EnsureFreeTierSubscriptionPlanExistsAsync`, `GetOrCreateTestCityIdAsync`, `AssertRpcError`, `GetOrCreateTestAdminIdAsync`, `RegisterAndLoginTestUserAsync`, `SeedAndLoginMfaAdminAsync`.
