# 🏛️ مستندات معماری داده و دامنه (Enterprise Domain & Data Architecture) - اپلیکیشن Ekip
## 🟠 فاز ۴: جغرافیای بین‌المللی سه لایه، کیف پول چندارزی و پرداخت هیبرید، نشست‌های امنیتی دستگاه‌ها و زیرساخت (`Ekip.Infrastructure`)

---

### بخش اول: معماری جغرافیایی بین‌المللی (`Ekip.Domain.Entities.Location`)

* تمامی موجودیت‌های جغرافیایی (`Country`, `Province`, `City`) از الگوی کارخانه `Result<T> Create(...)` پیروی کرده و دارای متدهای دامنه `Result Update(...)` و `void SetActiveStatus(bool isActive)` هستند.
* نرمال‌سازی ورودی‌های استاندارد توسط اکستنشن‌های `StringExtensions` انجام می‌شود:
  * `TryNormalizeIsoCountryCode`: کد ۲ حرفی حروف بزرگ ASCII (ISO 3166-1).
  * `TryNormalizeCurrencyCode`: کد ۳ حرفی حروف بزرگ ASCII (ISO 4217).
  * `TryNormalizePhonePrefix`: پیش‌شماره با `+` و ۱ تا ۹ رقم ASCII (`Length` بین ۲ تا ۱۰).
* **اکستنشن‌ها و ایندکس‌های دیتابیس (`EkipDbContext` و `CityConfiguration`):**
  * فعال‌سازی اکستنشن `pg_trgm` در کنار `postgis` و `vector` در `EkipDbContext`.
  * ایندکس مکانی `GIST` روی ستون `City.CenterPoint` (`geography(Point, 4326)`).
  * ایندکس‌های جزئی `GIN` با عملگر `gin_trgm_ops` روی `City.NativeName` و `City.EnglishName` با فیلتر `is_active = true` جهت جستجوی فازی سریع نام شهرها.
* **کاتالوگ خطا (`LocationErrors`):** شامل ۲۶ خطای استاندارد دامنه با پیشوند `LOCATION.*` (از جمله `LOCATION.INVALID_LATITUDE`، `LOCATION.INVALID_LONGITUDE`، `LOCATION.INVALID_ISO_CODE`، `LOCATION.INVALID_PHONE_PREFIX`، `LOCATION.INVALID_CURRENCY_CODE`، `LOCATION.INVALID_ZOOM_LEVEL`، `LOCATION.NO_NEARBY_ACTIVE_CITY`، `LOCATION.PROVINCE_COUNTRY_MISMATCH` و خطاهای `NotFound`/`Conflict`).

#### ۱. مدل کشورها و ریجن‌ها (`Country`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity`
* **مسیر:** `Ekip.Domain.Entities.Location`

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین معماری |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای کشور (UUIDv7). |
| `NativeName` | `string` | نام کشور به زبان محلی (حداکثر ۱۰۰ کاراکتر). |
| `EnglishName` | `string` | نام بین‌المللی کشور به انگلیسی (حداکثر ۱۰۰ کاراکتر). |
| `IsoCode` | `string` (Unique) | کد استاندارد دوحرفی ISO 3166-1 (مثلاً `IR`, `TR`, `AE`). |
| `PhonePrefix` | `string` | پیش‌شماره تلفن کشور (مثلاً `+98`). |
| `CurrencyCode` | `string` | واحد پولی استاندارد ISO 4217 کشور (مثلاً `IRR`, `TRY`, `USD`). |
| `DefaultTimeZoneId` | `string` | منطقه زمانی پیش‌فرض کشور (مثلاً `Asia/Tehran`). |
| `DisplayOrder` | `int` | اولویت نمایش در لیست انتخاب ریجن (پیش‌فرض: `0`). |
| `IsActive` | `bool` | وضعیت فعال بودن سرویس در این کشور (پیش‌فرض: `true`). |
| `Provinces` | `IReadOnlyCollection<Province>` | لیست کپسوله‌شده استان‌ها/ایالت‌های کشور (`_provinces`). |
| `CreatedAtUtc` | `DateTime` | زمان ثبت (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین ویرایش (UTC). |

---

#### ۲. مدل استان‌ها و ایالت‌ها (`Province`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity`
* **مسیر:** `Ekip.Domain.Entities.Location`

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین معماری |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای استان (UUIDv7). |
| `CountryId` | `Guid` (FK) | متصل به `Country.Id`. |
| `NativeName` | `string` | نام استان به زبان محلی (حداکثر ۱۰۰ کاراکتر). |
| `EnglishName` | `string` | نام استان به انگلیسی (حداکثر ۱۰۰ کاراکتر). |
| `DisplayOrder` | `int` | اولویت نمایش در لیست استان‌ها (پیش‌فرض: `0`). |
| `IsActive` | `bool` | وضعیت فعال بودن استان (پیش‌فرض: `true`). |
| `Cities` | `IReadOnlyCollection<City>` | لیست کپسوله‌شده شهرهای استان (`_cities`). |
| `CreatedAtUtc` | `DateTime` | زمان ثبت (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین ویرایش (UTC). |

---

#### ۳. مدل شهرها (`City`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity`
* **مسیر:** `Ekip.Domain.Entities.Location`

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین معماری |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای شهر (UUIDv7). |
| `CountryId` | `Guid` (FK) | کلید مستقیم به کشور جهت جستجوی سریع شهر در سطح ریجن. |
| `ProvinceId` | `Guid` (FK) | متصل به `Province.Id`. |
| `NativeName` | `string` | نام شهر به زبان محلی (حداکثر ۱۰۰ کاراکتر؛ دارای Partial `GIN` Index). |
| `EnglishName` | `string` | نام شهر به انگلیسی (حداکثر ۱۰۰ کاراکتر؛ یکتا در سطح استان؛ دارای Partial `GIN` Index). |
| `CenterPoint` | `GeoLocation` | مختصات جغرافیایی مرکز شهر (`geography(Point, 4326)`؛ دارای `GIST` Index). |
| `DefaultZoomLevel` | `double` | سطح زوم پیش‌فرض نقشه بین `1.0` تا `22.0` (پیش‌فرض: `12.0`). |
| `DisplayOrder` | `int` | اولویت نمایش در لیست شهرها (پیش‌فرض: `0`). |
| `IsActive` | `bool` | وضعیت فعال بودن سرویس در شهر (پیش‌فرض: `true`). |
| `CreatedAtUtc` | `DateTime` | زمان ثبت (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین ویرایش (UTC). |

---

### بخش دوم: موتور کیف پول چندارزی، دفتر کل مالی و پرداخت هیبرید (`Ekip.Domain.Entities.Billing`)

#### ۴. مدل کیف پول داخلی کاربر (`UserWallet`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity` *(پشتیبانی کامل از کیف پول چندارزی برای هر کاربر)*
* **مسیر:** `Ekip.Domain.Entities.Billing`
* **ایندکس‌ها (`UserWalletConfiguration`):**
  * ایندکس یکتای ترکیبی `(UserId, Currency)` (حداکثر یک کیف پول به ازای هر ارز برای هر کاربر).
  * ایندکس یکتای جزئی روی `UserId` با فیلتر `is_default = true` (تضمین حداکثر یک کیف پول پیش‌فرض برای هر کاربر در سطح دیتابیس).
  * ایندکس ترکیبی `(UserId, IsActive)`.
* **متدهای دامنه:** `Create`, `UpdateSettings`, `SetDefault`, `Deactivate` (فقط در صورت صفر بودن `Balance` و `LockedBalance`), `Activate`, `Credit`, `DebitDirectly`, `LockFunds`, `CaptureLockedFunds`, `ReleaseLockedFunds`.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین مالی |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای کیف پول (UUIDv7). |
| `UserId` | `Guid` (FK) | شناسه کاربر صاحب کیف پول. |
| `Currency` | `string` | واحد پولی استاندارد ISO 4217 کیف پول (حداکثر ۱۰ کاراکتر در دیتابیس، مانند `IRR`, `USD`). |
| `Label` | `string?` | برچسب اختیاری کیف پول برای نمایش به کاربر (حداکثر ۶۰ کاراکتر). |
| `IsDefault` | `bool` | آیا کیف پول پیش‌فرض کاربر است (پیش‌فرض: `false`). |
| `IsActive` | `bool` | وضعیت فعال بودن کیف پول (پیش‌فرض: `true`). |
| `Balance` | `decimal` | موجودی کل کیف پول (`precision(18, 2)`؛ پیش‌فرض: `0`). |
| `LockedBalance` | `decimal` | موجودی مسدودشده موقت حین هدایت به درگاه بانک در پرداخت هیبرید جهت جلوگیری از Double-Spending (`precision(18, 2)`؛ پیش‌فرض: `0`). |
| `AvailableBalance` | `decimal` (Computed) | موجودی قابل استفاده در لحظه (`Balance - LockedBalance`؛ در EF Ignore شده). |
| `CreatedAtUtc` | `DateTime` | زمان ایجاد کیف پول (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین تراکنش (UTC). |

---

#### ۵. مدل دفتر کل گردش حساب کیف پول (`WalletLedger`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `ICreatedAuditable`, `IAppendOnlyEntity` *(جدول Append-Only و تغییرناپذیر)*
* **مسیر:** `Ekip.Domain.Entities.Billing`
* **ایندکس‌ها:** `IdempotencyKey` (Unique)، `(WalletId, Id DESC)` (برای Keyset Pagination کیف پول)، `(UserId, CreatedAtUtc)`.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین مالی |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه گردش مالی کیف پول (UUIDv7). |
| `IdempotencyKey` | `Guid` (Unique) | کلید یکتا جهت جلوگیری از ثبت مضاعف تراکنش. |
| `WalletId` | `Guid` (FK) | متصل به `UserWallet.Id` (با `DeleteBehavior.Restrict`). |
| `UserId` | `Guid` (FK) | کاربر صاحب کیف پول. |
| `Type` | `WalletTransactionType` | نوع تراکنش (`DirectTopUp`, `ReferralReward`, `PromoGift`, `RefundCredit`, `PurchaseDeduction`, `AdminAdjustment`). |
| `AmountDelta` | `decimal` | مبلغ تغییر (مثبت برای واریز، منفی برای برداشت). |
| `BalanceAfter` | `decimal` | مانده حساب کیف پول بلافاصله پس از اعمال این تراکنش. |
| `Currency` | `string` | واحد پولی. |
| `ReferenceEntityId` | `Guid?` | شناسه رکورد مرجع (`PaymentTransaction`, `Ekip`, `UserAccount`). |
| `Description` | `string?` | شرح تراکنش جهت نمایش در تاریخچه کیف پول کاربر (حداکثر ۵۰۰ کاراکتر). |
| `CreatedAtUtc` | `DateTime` | زمان دقیق ثبت تراکنش (UTC). |

---

#### ۶. مدل تراکنش‌های خرید و درگاه پرداخت (`PaymentTransaction`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity` *(پشتیبانی از پرداخت مستقیم، کیف پول کامل و هیبرید)*
* **مسیر:** `Ekip.Domain.Entities.Billing`
* **ایندکس‌ها (`PaymentTransactionConfiguration`):**
  * `IdempotencyKey` (Unique)، `AuthorityOrToken` (Partial: `authority_or_token IS NOT NULL`)، `ReferenceId` (Unique Partial: `reference_id IS NOT NULL`)، `(UserId, Id DESC)`.
  * **ایندکس جزئی انقضای پرداخت‌ها:** روی `ExpiresAtUtc` با فیلتر `status = 1 AND expires_at_utc IS NOT NULL` جهت اسکن فوق‌سریع تراکنش‌های `Pending` منقضی‌شده.
* **متدهای دامنه:** `CreateInstantSucceeded`, `CreatePendingGateway`, `IsExpiredAt(utcNow)`, `MarkSucceeded`, `MarkFailed`, `MarkExpired`, `MarkRefunded`.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین مالی |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای فاکتور/تراکنش (UUIDv7). |
| `IdempotencyKey` | `Guid` (Unique) | کلید یکتا جهت جلوگیری از کسر وجه یا صدور فاکتور تکراری. |
| `UserId` | `Guid` (FK) | کاربر پرداخت‌کننده. |
| `WalletId` | `Guid?` (FK) | شناسه کیف پول استفاده‌شده در پرداخت یا شارژ (متصل به `UserWallet.Id`). |
| `Purpose` | `PaymentPurpose` | هدف پرداخت (`SubscriptionPurchase`, `WalletTopUp`, `EkipTicket`, `AdCampaignTopUp`). |
| `ReferenceEntityId` | `Guid` | شناسه موجودیت هدف (شناسه پلن اشتراک، اکیپ، یا کیف پول). |
| `PromoCodeId` | `Guid?` (FK) | کد تخفیف اعمال‌شده (اختیاری). |
| `BaseAmount` | `decimal` | مبلغ پایه پیش از تخفیف و کسر کیف پول. |
| `DiscountAmount` | `decimal` | مبلغ کسرشده بابت کد تخفیف (پیش‌فرض: `0`). |
| `WalletAmountUsed` | `decimal` | مبلغ تامین‌شده از محل کیف پول داخلی در پرداخت هیبرید یا کامل (پیش‌فرض: `0`). |
| `GatewayPayableAmount` | `decimal` | مبلغ نهایی ارسالی به درگاه بانک (`BaseAmount - DiscountAmount - WalletAmountUsed`). |
| `Currency` | `string` | واحد پولی تراکنش. |
| `Gateway` | `PaymentGateway` | درگاه پرداخت (`InternalWallet`, `ZarinPal`, `Zibal`, `Stripe`, `CafeBazaar`, `Myket`). |
| `AuthorityOrToken` | `string?` | توکن اولیه درگاه پرداخت (حداکثر ۲۵۶ کاراکتر). |
| `ReferenceId` | `string?` | کد پیگیری نهایی شاپرک/درگاه پس از تایید (`Verify`). |
| `Status` | `PaymentStatus` | وضعیت تراکنش (`Pending = 1`, `Succeeded = 2`, `Failed = 3`, `Refunded = 4`, `Expired = 5`). |
| `FailureReason` | `string?` | علت یا کد خطای برگشتی از درگاه (حداکثر ۱۰۰۰ کاراکتر). |
| `ExpiresAtUtc` | `DateTime?` | مهلت انقضای نشست درگاه پرداخت (در پردازش عادی درگاه ۱۰ دقیقه پس از ایجاد تنظیم می‌شود). |
| `PaidAtUtc` | `DateTime?` | زمان تایید نهایی پرداخت (UTC). |
| `RefundedAtUtc` | `DateTime?` | زمان عودت وجه (UTC). |
| `CreatedAtUtc` | `DateTime` | زمان صدور فاکتور (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین تغییر وضعیت (UTC). |

* **کاتالوگ خطا (`BillingErrors`) و رویدادهای دامنه مالی:**
  * خطاهای `BILLING.*` شامل `BILLING.WALLET_NOT_FOUND`، `BILLING.PAYMENT_NOT_FOUND`، `BILLING.WALLET_ALREADY_EXISTS_FOR_CURRENCY`، `BILLING.WALLET_NOT_ACTIVE`، `BILLING.WALLET_HAS_NON_ZERO_BALANCE`، `BILLING.WALLET_CURRENCY_MISMATCH`، `BILLING.WALLET_ACCESS_DENIED`، `BILLING.INSUFFICIENT_AVAILABLE_BALANCE`، `BILLING.INSUFFICIENT_LOCKED_BALANCE`، `BILLING.INVALID_PAYMENT_STATE_TRANSITION`، `BILLING.PAYMENT_EXPIRED`، `BILLING.PAYMENT_IN_PROGRESS`، `BILLING.GATEWAY_REQUIRED_FOR_PAYABLE_AMOUNT` و `BILLING.GATEWAY_ERROR`.
  * رویدادهای دامنه (`Ekip.Domain.Events.Billing`): `PaymentSucceededDomainEvent`، `PaymentFailedDomainEvent`، `PaymentExpiredDomainEvent`، `PaymentRefundedDomainEvent` و `WalletBalanceChangedDomainEvent`.

---

### بخش سوم: امنیت نشست‌ها و دستگاه‌های کاربر (`Ekip.Domain.Entities.User`)

#### ۷. مدل نشست‌ها و دستگاه‌های فعال (`UserDeviceSession`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity`
* **مسیر:** `Ekip.Domain.Entities.User`
* **ایندکس‌ها (`UserDeviceSessionConfiguration`):**
  * ایندکس یکتای ترکیبی `(UserId, DeviceId)` جهت جلوگیری از ایجاد نشست‌های تکراری برای یک سخت‌افزار واحد.
  * ایندکس یکتا روی `RefreshTokenHash`.
  * ایندکس یکتای جزئی روی `PreviousRefreshTokenHash` با فیلتر `previous_refresh_token_hash IS NOT NULL` (جهت تشخیص آنی Reuse توکن قبلی).
  * ایندکس جزئی روی `FcmPushToken` با فیلتر `fcm_push_token IS NOT NULL`.
  * ایندکس ترکیبی جزئی `(UserId, LastActiveAtUtc DESC, Id DESC)` با فیلتر `is_revoked = false` برای Keyset Pagination نشست‌های فعال.
* **قوانین امنیتی و متدها:** `Create`, `ReactivateForLogin`, `RotateRefreshToken`, `Revoke`, `ReportTokenReuse`, `UpdatePushToken`. در هنگام `Revoke` و `ReportTokenReuse` مقدار `FcmPushToken` به `null` پاک می‌شود تا هیچ پوش امنیتی/عمومی به دستگاه ابطال‌شده ارسال نشود. علاوه بر این، `UserDeviceSession.RevokeOtherActiveByUserIdAsync` در مخزن (Repository) برای ابطال سایر نشست‌های فعال کاربر به‌جز نشست جاری در جریان `ChangePassword` استفاده می‌شود (تعداد نشست‌های ابطال‌شده برگردانده می‌شود).

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین امنیتی |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه نشست (UUIDv7). |
| `UserId` | `Guid` (FK) | شناسه کاربر. |
| `DeviceId` | `string` | شناسه یکتای سخت‌افزار گوشی (حداکثر ۱۲۸ کاراکتر). |
| `DeviceType` | `DeviceType` | پلتفرم دستگاه (`Android = 1`, `Ios`, `Web`, `Desktop`). |
| `DeviceName` | `string?` | نام/مدل دستگاه (حداکثر ۱۵۰ کاراکتر). |
| `AppVersion` | `string?` | نسخه اپلیکیشن کلاینت (حداکثر ۳۰ کاراکتر). |
| `FcmPushToken` | `string?` | توکن Firebase / APNs (حداکثر ۵۱۲ کاراکتر؛ هنگام ابطال نشست به `null` پاک می‌شود). |
| `RefreshTokenHash` | `string` (Unique) | هش توکن ریفرش فعلی (حداکثر ۲۵۶ کاراکتر). |
| `PreviousRefreshTokenHash` | `string?` | هش توکن ریفرش بلافاصله قبلی جهت تشخیص Replay Attack در چرخش توکن (RTR). |
| `TokenVersion` | `int` | شمارنده چرخش توکن (RTR) جهت ابطال فوری Access Tokenهای قدیمی (پیش‌فرض: `1`). |
| `IpAddress` | `string?` | آخرین آدرس IP متصل‌شده (حداکثر ۶۴ کاراکتر). |
| `LastActiveAtUtc` | `DateTime` | زمان آخرین فعالیت یا چرخش توکن (UTC). |
| `ExpiresAtUtc` | `DateTime` | زمان انقضای قطعی نشست (UTC). |
| `IsRevoked` | `bool` | وضعیت ابطال نشست (پیش‌فرض: `false`). |
| `RevokedAtUtc` | `DateTime?` | زمان ابطال نشست (UTC). |
| `RevokedReason` | `SessionRevokeReason?` | علت ابطال به صورت Enum (`UserLogout`, `UserRevokedSession`, `TokenReuseDetected`, `AdminBan`, `PasswordChanged`, `IpMismatch`). |
| `IsActiveAt(DateTime utcNow)` | `bool` (Method) | بررسی فعال بودن نشست با زمان مرجع `utcNow`: `!IsRevoked && ExpiresAtUtc > utcNow`. |
| `CreatedAtUtc` | `DateTime` | زمان اولین ورود با این دستگاه (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین بروزرسانی نشست (UTC). |

* **Enum شناسه ورود (`LoginIdentifierType`):** `Username = 1`, `Email`, `PhoneNumber`.
* **کاتالوگ خطا (`AuthErrors`) و رویدادهای دامنه نشست:**
  * خطاهای `AUTH.*` شامل `AUTH.INVALID_CREDENTIALS`، `AUTH.ACCOUNT_SUSPENDED`، `AUTH.ACCOUNT_BANNED`، `AUTH.SESSION_NOT_FOUND`، `AUTH.SESSION_REVOKED`، `AUTH.SESSION_EXPIRED`، `AUTH.TOKEN_REUSE_DETECTED`، `AUTH.SESSION_ACCESS_DENIED` و خطاهای اعتبارسنجی ورودی/صفحه‌بندی.
  * رویدادهای دامنه (`Ekip.Domain.Events.User`): `UserLoggedInFromNewDeviceDomainEvent`، `UserSessionRevokedDomainEvent` و `UserTokenReuseDetectedDomainEvent`.

---

### بخش چهارم: زیرساخت پیام‌رسانی، امنیت، پردازشگرها و حافظه موقت (`Ekip.Infrastructure`)

#### ۱. مدیریت Transactional Outbox Pattern
* جداول `OutboxMessage`, `OutboxState`, `InboxState` به صورت بومی در لایه `Ekip.Infrastructure` توسط `MassTransit.EntityFrameworkCore` (`UsePostgres`, `QueryDelay = 1s`, `UseBusOutbox`) و `UseRabbitMq` با سیاست Exponential Retry (۵ بار تلاش برای خطاهای گذرای `NpgsqlException`, `PostgresException`, `DbUpdateConcurrencyException`, `TimeoutException`) مدیریت می‌شوند.

#### ۲. سرویس‌های امنیتی، مالی و جاب‌های پس‌زمینه
* **توکن‌های کاربر (`JwtTokenService` / `JwtOptions` - بخش `Jwt`):**
  * امضای `HS256` با کلید حداقل ۳۲ بایت (`SigningKey`) و `RefreshTokenPepper` حداقل ۳۲ بایت برای هش `HMAC-SHA256` توکن‌های ریفرش.
  * پیش‌فرض انقضا: **۱۵ دقیقه** برای Access Token (شامل Claimهای `sub`, `jti`, `sid`, `token_version`) و **۳۰ روز** برای Refresh Token (تولید ۳۲ بایت تصادفی با `Base64Url`).
* **توکن‌های ادمین و TOTP (`AdminJwtTokenService` / `AdminJwtOptions` - بخش `AdminJwt` و `Rfc6238TotpService`):**
  * ایزوله‌شده تحت Scheme اختصاصی `AdminBearer` با پیش‌فرض **۱۰ دقیقه** برای Access Token (شامل Claimهای `sub`, `jti`, `sid`, `actor_type="admin"`, `role`, `token_version`, `mfa_verified`, `perm`) و **۲۴ ساعت** برای Refresh Token.
  * `Rfc6238TotpService`: تولید Secret ۱۶۰ بیتی Base32، ساخت URI استاندارد `otpauth://totp/...` و تایید کد ۶ رقمی `HMACSHA1` با بازه ۳۰ ثانیه‌ای و پنجره انحراف زمان `±1` step (`±30s`) همراه با مقایسه `FixedTimeEquals`.
* **درگاه پرداخت و انقضای تراکنش‌ها:**
  * `DeterministicPaymentGatewayService` (`IPaymentGatewayService`): شبیه‌ساز قطعی درخواست و تایید پرداخت برای درگاه‌های خارجی.
  * `PendingPaymentExpirationWorker` (`BackgroundService` در `Ekip.Infrastructure.Billing`، ثبت‌شده با `AddHostedService`) + `PendingPaymentExpirationProcessor` (`IPendingPaymentExpirationProcessor` در `Ekip.Application.Services.Billing`): اجرای اسکن دوره‌ای هر **۳۰ ثانیه** (`PeriodicTimer`) در دسته‌های `BatchSize = 50` تا تخلیه کامل صف منقضی‌ها، با استفاده از کوئری `FOR UPDATE SKIP LOCKED`، مرتب‌سازی قطعی بر اساس `WalletId` جهت جلوگیری از Deadlock، آزادسازی `LockedBalance` کیف پول و رهاسازی اتمیک `PromoCode`.
* **تجمیع جستجو و موتور ترند شهرها:**
  * `RedisSearchQueryAggregator` (`ISearchQueryAggregator`): ثبت لحظه‌ای کوئری‌های جستجو در Redis `SortedSet` و نگهداری شهرهای فعال در `Set` با `TTL = 48 Hours`.
  * `CityTrendSnapshotWorker` (`BackgroundService` با `PeriodicTimer` هر **۱۵ دقیقه**): فراخوانی `ICityTrendCalculationProcessor.FlushSearchBufferAndRecalculateAllAsync` (`CityTrendCalculationProcessor`) برای تخلیه بافر جستجوی Redis به `SearchQueryLog`، محاسبه امتیاز ترند ۲۴ ساعته (حداکثر ۳۰ ترند در هر شهر)، ذخیره `CityTrendSnapshot` و پاک‌سازی کش‌های Redis شهر.

#### ۳. ساختار کامل کلیدهای Redis (`Ekip.Application/Caching/RedisSchemaKey.cs`)

| متد در `RedisSchemaKey` | الگوی کلید در Redis | ساختار / کاربرد |
| :--- | :--- | :--- |
| `Idempotency` | `ekip:idempotency:{userId:N}:{idempotencyKey:N}` | کش پاسخ و Idempotency عمومی درخواست‌ها |
| `RegisterIdempotency` / `RegisterLock` | `ekip:idempotency:register:{key:N}` / `ekip:lock:register:{key:N}` | جلوگیری از ثبت‌نام تکراری و قفل توزیع‌شده ثبت‌نام |
| `CreateEkipIdempotency` / `CreateEkipLock` | `ekip:idempotency:create_ekip:{creatorId:N}:{key:N}` / `ekip:lock:create_ekip:{creatorId:N}:{key:N}` | Idempotency و قفل ساخت اکیپ |
| `ApplyEkipIdempotency` / `ApplyEkipLock` | `ekip:idempotency:apply_ekip:{applicantId:N}:{key:N}` / `ekip:lock:apply_ekip:{applicantId:N}:{ekipId:N}` | Idempotency و قفل درخواست عضویت |
| `ApproveApplicationIdempotency` / `ApproveApplicationLock` | `ekip:idempotency:approve_app:{hostId:N}:{key:N}` / `ekip:lock:approve_app:{applicationId:N}` | Idempotency و قفل تایید درخواست عضویت |
| `RejectApplicationIdempotency` / `RejectApplicationLock` | `ekip:idempotency:reject_app:{hostId:N}:{key:N}` / `ekip:lock:reject_app:{applicationId:N}` | Idempotency و قفل رد درخواست عضویت |
| `CheckInIdempotency` / `CheckInLock` | `ekip:idempotency:check_in:{userId:N}:{key:N}` / `ekip:lock:check_in:{userId:N}:{ekipId:N}` | Idempotency و قفل ثبت حضور در اکیپ |
| `SubmitReviewIdempotency` / `SubmitReviewLock` | `ekip:idempotency:submit_review:{authorId:N}:{key:N}` / `ekip:lock:submit_review:{ekipId:N}:{authorId:N}:{targetId:N}` | Idempotency و قفل ثبت امتیاز پروفایل |
| `SendMessageIdempotency` / `SendMessageLock` | `ekip:idempotency:send_msg:{senderId:N}:{key:N}` / `ekip:lock:send_msg:{senderId:N}:{key:N}` | Idempotency و قفل ارسال پیام چت |
| `DirectConversationLock` / `GroupConversationLock` | `ekip:lock:conv_direct:{minId:N}:{maxId:N}` / `ekip:lock:conv_group:{ekipId:N}` | قفل ساخت گفتگوی دایرکت و گروهی |
| `MarkAsReadLock` | `ekip:lock:mark_read:{conversationId:N}:{userId:N}` | قفل بروزرسانی وضعیت خوانده‌شدن پیام‌ها |
| `UserRelationLock` | `ekip:lock:relation:{minId:N}:{maxId:N}` | قفل تغییرات رابطه دوستی/بلاک بین دو کاربر |
| `SendAiMessageIdempotency` / `AiConversationLock` | `ekip:idempotency:ai_msg:{userId:N}:{key:N}` / `ekip:lock:ai_conv:{conversationId:N}` | Idempotency پیام AI و قفل گفتگوی AI |
| `SubmitAbuseReportIdempotency` / `SubmitAbuseReportLock` | `ekip:idempotency:abuse_report:{reporterId:N}:{key:N}` / `ekip:lock:abuse_report:{reporterId:N}:{key:N}` | Idempotency و قفل ثبت گزارش تخلف |
| `CreateTicketIdempotency` / `CreateTicketLock` / `TicketActionLock` | `ekip:idempotency:create_ticket:{userId:N}:{key:N}` / `ekip:lock:create_ticket:...` / `ekip:lock:ticket_action:{ticketId:N}` | Idempotency و قفل عملیات تیکت پشتیبانی |
| `UserProfile` | `ekip:user:profile:{userId:N}` | کش پروفایل کاربر |
| `OtpRegister` / `OtpTwoFactor` / `OtpResetPassword` | `ekip:otp:register:{phone}` / `ekip:otp:2fa:{userId:N}` / `ekip:otp:reset_pw:{identifier}` | کدهای موقت OTP ثبت‌نام، 2FA و بازیابی رمز |
| `OnlinePresence` | `ekip:presence:online:{userId:N}` | وضعیت آنلاین لحظه‌ای کاربر |
| `AiDailyQuota` | `ekip:quota:ai_daily:{userId:N}:{yyyyMMdd}` | شمارنده مصرف روزانه پیام‌های هوش مصنوعی |
| `UsedRefreshToken` / `LoginDeviceLock` / `RefreshTokenLock` | `ekip:auth:used_rt:{hash}` / `ekip:lock:login_device:{userId:N}:{deviceId}` / `ekip:lock:refresh_rt:{hash}` | تشخیص Reuse توکن کاربر و قفل‌های ورود/چرخش |
| `AdminUsedRefreshToken` / `AdminRefreshTokenLock` | `ekip:admin:used_rt:{hash}` / `ekip:lock:admin_refresh_rt:{hash}` | تشخیص Reuse توکن ادمین و قفل چرخش نشست ادمین |
| `ActiveCountries` / `CountryByIsoCode` | `ekip:geo:countries:active` / `ekip:geo:country:iso:{ISO}` | کش لیست کشورهای فعال و جستجو با کد ISO |
| `ActiveProvincesByCountry` / `ActiveCitiesByProvince` | `ekip:geo:provinces:{countryId:N}` / `ekip:geo:cities:{provinceId:N}` | کش استان‌های کشور و شهرهای استان |
| `InitiatePaymentIdempotency` / `InitiatePaymentLock` | `ekip:idempotency:init_payment:{userId:N}:{key:N}` / `ekip:lock:init_payment:{userId:N}:{key:N}` | Idempotency و قفل شروع پرداخت |
| `CreateWalletLock` / `VerifyPaymentLock` | `ekip:lock:create_wallet:{userId:N}:{CURRENCY}` / `ekip:lock:verify_payment:{authority}` | قفل ساخت کیف پول ارزی و تایید پرداخت درگاه |
| `PublicSystemSettings` / `PublicSystemSetting` / `UpsertSystemSettingLock` | `ekip:config:public:all` / `ekip:config:public:key:{key}` / `ekip:lock:upsert_setting:{key}` | کش تنظیمات عمومی سیستم و قفل بروزرسانی تنظیمات |
| `CityTrends` / `CityPopularSearches` | `ekip:trend:city:{cityId:N}` / `ekip:trend:popular_search:{cityId:N}` | کش ترندها و جستجوهای محبوب هر شهر |
| `SearchQueryBuffer` / `SearchQueryActiveCities` | `ekip:trend:search_buf:{cityId:N}:{yyyyMMdd}` / `ekip:trend:search_cities:{yyyyMMdd}` | بافر `SortedSet` جستجوهای روزانه و `Set` شهرهای فعال (TTL: 48h) |
| `FaceVerificationCooldown` / `SubmitFaceVerificationLock` | `ekip:face_verify:cooldown:{userId:N}` / `ekip:lock:face_verify:{userId:N}` | Cooldown بین درخواست‌های احراز چهره و قفل جلوگیری از ثبت هم‌زمان |
| `ClaimMissionRewardLock` | `ekip:lock:claim_mission:{userId:N}:{missionId:N}` | قفل دریافت هم‌زمان جایزه مأموریت |
| `RateLimit` | `ekip:rl:{policyName.ToLower()}:{subjectKey}` | کلیدهای Distributed Rate Limiting (GCRA در Redis) |
| `MediaUploadTicket` / `CompleteMediaUploadIdempotency` / `CompleteMediaUploadLock` / `ModerateMediaLock` | `ekip:media:upload_ticket:{mediaAssetId:N}` / `ekip:idempotency:complete_media:{userId:N}:{key:N}` / `ekip:lock:complete_media:{mediaAssetId:N}` / `ekip:lock:moderate_media:{mediaAssetId:N}` | تیکت آپلود Media، Idempotency و قفل‌های تکمیل آپلود و moderation |
| `OAuthRegistrationToken` / `OAuthLoginLock` / `CompleteOAuthRegisterLock` / `OAuthLinkLock` | `ekip:auth:oauth_reg:{tokenHash}` / `ekip:lock:oauth_login:{provider}:{providerUserId}` / `ekip:lock:oauth_register:{tokenHash}` / `ekip:lock:oauth_link:{userId:N}` | توکن ثبت‌نام OAuth و قفل‌های ورود/تکمیل ثبت‌نام/لینک OAuth |
| `OtpLogin` / `OtpCooldown` / `OtpLock` / `RegisterOtpVerificationToken` | `ekip:otp:login:{phoneOrEmail}` / `ekip:otp:cooldown:{otpStorageKey}` / `ekip:lock:otp:{otpStorageKey}` / `ekip:otp:reg_verified:{tokenHash}` | OTP ورود، cooldown ارسال OTP، قفل ثبت OTP و توکن تایید ثبت‌نام |

---

### بخش پنجم: زیرساخت‌های جدید `Ekip.Infrastructure`

* **Google OAuth (`Security/OAuth/`):**
  * `OAuthOptions` (بخش `OAuth`): `RegistrationTokenExpirationMinutes = 10`، `GoogleValidationMode` (`OAuthValidationMode`, پیش‌فرض `Deterministic`)، `GoogleAllowedClientIds`، `GoogleJwksUri` (`https://www.googleapis.com/oauth2/v3/certs`)، `GoogleValidIssuers`، `JwksCacheMinutes = 60`، `TimeoutSeconds = 10`.
  * `GoogleOAuthTokenValidator` (`IOAuthTokenValidator`): اعتبارسنجی `id_token` گوگل و استخراج `provider_user_id`, `email`, `first_name`, `last_name`.
* **OTP و ارسال پیامک/ایمیل (`Security/Otp/`, `Notifications/`):**
  * `OtpOptions` (بخش `Otp`): `CodeLength = 6`، `CodeExpirationMinutes = 3`، `ResendCooldownSeconds = 60`، `MaxVerifyAttempts = 5`، `VerificationTokenExpirationMinutes = 10`.
  * `OtpService` (`IOtpService`): تولید/ذخیره/اعتبارسنجی کدهای OTP در Redis (بر اساس کلیدهای `OtpRegister`, `OtpTwoFactor`, `OtpResetPassword`, `OtpLogin`).
  * `NotificationDeliveryOptions` (بخش `NotificationDelivery`): `SmsProvider`/`EmailProvider` (پیش‌فرض `Deterministic`)، تنظیمات Sms.ir (`SmsIrVerifyEndpoint`, `SmsIrApiKey`, `SmsIrTemplateIds` بر اساس `OtpPurpose`, ...) و تنظیمات SMTP (`SmtpHost`, `SmtpPort`, `SmtpEnableSsl`, ...).
  * `SmsIrSmsSender` (`ISmsSender`) و `SmtpEmailSender` (`IEmailSender`) به‌همراه نسخه‌های Deterministic.
* **Object Storage و Anti-NSFW (`Storage/`, `ExternalChecks/Images/`):**
  * `ObjectStorageOptions` (بخش `ObjectStorage`): `ServiceUrl` (برای `rustfs`)، `AccessKey`, `SecretKey`, `PublicBucketName` (`ekip-public`)، `PrivateBucketName` (`ekip-private`)، `AutoCreateBuckets`, `Region`, `ForcePathStyle`.
  * `S3ObjectStorageService` (`IObjectStorageService`, مبتنی بر `AWSSDK.S3`): ایجاد Presigned Upload/Read URL و متد `GetObjectBytesAsync` برای خواندن بایت‌های فایل (لازم در اسکن NSFW و پردازش چهره).
  * `NsfwModerationOptions` (بخش `NsfwModeration`) + `OpenAiImageNsfwScanner` (`IImageNsfwScanner`): اسکن محتوای نامناسب تصاویر عمومی (به‌طور انحصاری `EkipCover`).
* **سرویس‌های AI واقعی (`AI/`):**
  * `AiOptions` / `AiOptionsValidator` (بخش `Ai`): `Provider` (پیش‌فرض `Deterministic`)، `BaseUrl`، `ApiKey`، `AppReferer`، `AppTitle`، `Chat`/`Memory` (`Model`, `FallbackModel`, `MaxOutputTokens`, `Temperature`, `ReasoningEffort`, `TimeoutSeconds`) و `Embedding` (`Model`، `Dimensions = EkipSemanticVector.VectorDimensions`، `NormalizeL2 = true`، `TimeoutSeconds`).
  * `OpenAiCompatibleEmbeddingService` (`IEmbeddingService`): Embedding ۱۵۳۶ بعدی با نرمال‌سازی L2 و کش L2 (Redis).
  * `OpenAiCompatibleChatHelper`: فراخوانی Chat با **Global Timeout Budget** (بودجه زمانی کل درخواست).
  * `OpenAiCompatibleAiCompanionService` (`IAiCompanionService`): پاسخ‌دهی دستیار AI با **JSON Schema** و **Whitelist** معتبرسازی خروجی.
  * `OpenAiCompatibleAiMemoryExtractionService` (`IAiMemoryExtractionService`) + `EmbeddingTextBuilder` (ساخت متن ورودی embedding از Bio، Interests، MBTI و Persona Summary).
* **Text Moderation سه‌لایه (`ExternalChecks/Texts/`):**
  * `TextModerationOptions` / `TextModerationOptionsValidator` (بخش `TextModeration`): `Provider` (پیش‌فرض `Deterministic`)، `ApproveThreshold = 0.20`، `RejectThreshold = 0.80`، `Endpoint` (`https://api.openai.com/v1/moderations`)، `ApiKey`، `Model` (`omni-moderation-latest`)، `TimeoutSeconds = 15`.
  * لایه‌ها: نرمال‌سازی Unicode/فارسی، Anti-Spam لینک، فراخوانی `/moderations` و `OpenAiCompatibleGuard`.
* **Distributed Rate Limiting (`RateLimiting/`):**
  * `IRateLimiterService` (در `Ekip.Application/Interfaces/`) و پیاده‌سازی `RedisGcraRateLimiter`: الگوریتم GCRA با **Lua Script اتمیک** و خواندن زمان از سرور Redis با `redis.call('TIME')`.
* **Face Recognition (`FaceRecognization/`):**
  * `IFaceVerificationService` + `FaceVerificationOptions` / `FaceVerificationOptionsValidator` (بخش `FaceVerification`): `Provider` (پیش‌فرض `Deterministic`)، `ModelsDirectory = FaceModels/buffalo_l`، فایل‌های مدل `det_10g.onnx`، `w600k_r50.onnx`، `MiniFASNetV2.onnx`، `EnableLiveness`، `SimilarityThreshold = 0.45`، `LivenessThreshold = 0.50`، `FaceScoreThreshold = 0.50`، `IouThreshold = 0.40`، `CooldownSeconds = 60`.
  * `InsightFaceEngine`: بارگذاری مدل با `Microsoft.ML.OnnxRuntime` و پیش‌پردازش تصویر با `Cv2.ImDecode` (`OpenCvSharp4`)، شامل مدل تشخیص زنده‌بودن `MiniFASNetV2`.
  * `InsightFaceVerificationService`: اجرای کامل تشخیص چهره و محاسبه شباهت/Liveness.
  * `DeterministicFaceVerificationService`: پیاده‌سازی قطعی برای تست/محیط‌های بدون مدل واقعی.
