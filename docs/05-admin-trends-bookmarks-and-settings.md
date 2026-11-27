# 🏛️ مستندات معماری داده و دامنه (Enterprise Domain & Data Architecture) - اپلیکیشن Ekip
## 🔴 فاز ۵: پنل ادمین ایزوله (Zero-Trust)، بوکمارک، موتور کشف ترندها و تنظیمات پویا

---

### بخش اول: زیرساخت ایزوله پنل مدیریت (`Ekip.Domain.Entities.Admin`)

#### ۱. مدل حساب کاربری مدیران (`AdminAccount`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity`, `ISoftDeletable`
* **مسیر:** `Ekip.Domain.Entities.Admin`

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین امنیتی |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای ادمین (UUIDv7). |
| `UserName` | `string` (Unique) | نام کاربری جهت ورود به پنل مدیریت. |
| `Email` | `string` (Unique) | ایمیل سازمانی ادمین. |
| `FirstName` | `string` | نام ادمین. |
| `LastName` | `string` | نام خانوادگی ادمین. |
| `PasswordHash` | `string` | هش رمز عبور (Argon2id با پارامترهای سنگین سازمانی). |
| `Role` | `AdminRole` | نقش سازمانی (`SuperAdmin = 1`, `Moderator`, `SupportAgent`, `CommercialAgent`). |
| `TotpSecret` | `string?` | کلید Google Authenticator (در اولین ورود تنظیم و فعال می‌شود). |
| `IsTwoFactorActivated` | `bool` | وضعیت فعال بودن تایید دو مرحله‌ای. |
| `FailedLoginAttempts` | `int` | شمارنده تلاش‌های ناموفق ورود جهت قفل خودکار (پیش‌فرض: `0`). |
| `LockedUntilUtc` | `DateTime?` | زمان پایان قفل موقت اکانت در صورت حمله Brute-Force (UTC). |
| `IsLockedOutAt(DateTime utcNow)` | `bool` (Method) | بررسی قفل بودن حساب با زمان مرجع `utcNow`: `LockedUntilUtc.HasValue && LockedUntilUtc.Value > utcNow`. |
| `IsActive` | `bool` | وضعیت فعال بودن حساب ادمین (پیش‌فرض: `true`). |
| `LastLoginAtUtc` | `DateTime?` | زمان آخرین ورود موفق (UTC). |
| `AllowedIps` | `IReadOnlyCollection<string>` | لیست سفید IPهای مجاز ورود (`_allowedIps`). |
| `Permissions` | `IReadOnlyCollection<string>` | دسترسی‌های ریزدانه کپسوله‌شده (`_permissions`). |
| `CreatedAtUtc` | `DateTime` | زمان ایجاد حساب (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین ویرایش (UTC). |
| `IsDeleted` | `bool` | فلگ حذف نرم حساب ادمین. |
| `DeletedAtUtc` | `DateTime?` | زمان حذف نرم (UTC). |

---

#### ۲. مدل نشست‌های اختصاصی ادمین (`AdminSession`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity`
* **مسیر:** `Ekip.Domain.Entities.Admin`
* **ایندکس‌ها (`AdminSessionConfiguration`):**
  * ایندکس یکتا روی `RefreshTokenHash`.
  * ایندکس یکتای جزئی روی `PreviousRefreshTokenHash` با فیلتر `previous_refresh_token_hash IS NOT NULL` جهت تشخیص آنی سرقت توکن ادمین.
  * ایندکس ترکیبی `(AdminId, IsRevoked)`.
* **قوانین امنیتی Zero-Trust:**
  * در متد `RotateRefreshToken`، آدرس IP فعلی با `IpAddress` اولیه نشست مقایسه می‌شود و در صورت مغایرت خطای `AdminErrors.SessionIpMismatch` برگردانده می‌شود (قفل IP مداوم).
  * در صورت تشخیص استفاده مجدد از توکن قبلی (`ReportTokenReuse`)، نشست با `SessionRevokeReason.TokenReuseDetected` ابطال شده و رویداد `AdminTokenReuseDetectedDomainEvent` صادر می‌شود.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین امنیتی |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه نشست ادمین (UUIDv7). |
| `AdminId` | `Guid` (FK) | متصل به `AdminAccount.Id`. |
| `RefreshTokenHash` | `string` (Unique) | هش توکن نشست ادمین (حداکثر ۲۵۶ کاراکتر). |
| `PreviousRefreshTokenHash` | `string?` | هش توکن بلافاصله قبلی در چرخش توکن (RTR) جهت کشف Replay Attack. |
| `TokenVersion` | `int` | شمارنده چرخش توکن (RTR) جهت ابطال فوری Access Tokenهای قدیمی (پیش‌فرض: `1`). |
| `IpAddress` | `string` | آدرس IP متصل‌شده جهت بررسی مداوم با نشست (حداکثر ۶۴ کاراکتر). |
| `UserAgent` | `string?` | مشخصات مرورگر و سیستم‌عامل ادمین (حداکثر ۵۰۰ کاراکتر). |
| `ExpiresAtUtc` | `DateTime` | زمان انقضای قطعی نشست (UTC). |
| `IsRevoked` | `bool` | وضعیت ابطال نشست (پیش‌فرض: `false`). |
| `RevokedAtUtc` | `DateTime?` | زمان ابطال نشست (UTC). |
| `RevokedReason` | `SessionRevokeReason?` | علت ابطال نشست (`UserLogout`, `UserRevokedSession`, `TokenReuseDetected`, `AdminBan`, `PasswordChanged`, `IpMismatch`). |
| `IsActiveAt(DateTime utcNow)` | `bool` (Method) | بررسی فعال بودن نشست با زمان مرجع `utcNow`: `!IsRevoked && ExpiresAtUtc > utcNow`. |
| `CreatedAtUtc` | `DateTime` | زمان ایجاد نشست (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین چرخش توکن (UTC). |

---

#### ۳. مدل لاگ امنیتی اقدامات ادمین (`AdminAuditLog`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `ICreatedAuditable`, `IAppendOnlyEntity` *(جدول Append-Only و تغییرناپذیر)*
* **مسیر:** `Ekip.Domain.Entities.Admin`

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین معماری |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه لاگ (UUIDv7). |
| `AdminId` | `Guid` (FK) | ادمین انجام‌دهنده عملیات. |
| `ActionType` | `AdminActionType` | نوع عملیات (مقادیر ۱ تا ۱۳): `BanUser = 1`, `UnbanUser`, `ApproveMedia`, `RejectMedia`, `ResolveReport`, `AdjustReputation`, `AdjustWallet`, `UpdateSetting`, `CreateAdmin`, `UpdateAdmin`, `DeactivateAdmin`, `RevokeAdminSessions`, `RefundPayment`. |
| `TargetEntity` | `string` | نام موجودیت هدف (`UserAccount`, `Ekip`, `MediaAsset`, `SystemSetting`, `AdminAccount`, `PaymentTransaction` و...). |
| `TargetId` | `Guid` | شناسه یکتای رکورد هدف. |
| `OldValueJson` | `string?` | مقادیر پیش از تغییر (JSON - نال‌پذیر در عملیات ایجاد اولیه). |
| `NewValueJson` | `string` | مقادیر پس از تغییر (JSON - اجباری جهت ثبت وضعیت جدید). |
| `Reason` | `string?` | دلیل ثبت‌شده توسط ادمین برای انجام این تغییر (حداکثر ۱۰۰۰ کاراکتر). |
| `AdminIpAddress` | `string` | آدرس IP ادمین در لحظه انجام عملیات. |
| `CreatedAtUtc` | `DateTime` | زمان دقیق رخداد (UTC). |

* **کاتالوگ خطا (`AdminErrors`):** شامل ۳۸ خطای استاندارد با پیشوند `ADMIN.*` از جمله `ADMIN.INVALID_CREDENTIALS`، `ADMIN.ACCOUNT_LOCKED`، `ADMIN.ACCOUNT_INACTIVE`، `ADMIN.IP_NOT_ALLOWED`، `ADMIN.TWO_FACTOR_REQUIRED`، `ADMIN.INVALID_TOTP_CODE`، `ADMIN.SESSION_IP_MISMATCH`، `ADMIN.TOKEN_REUSE_DETECTED`، `ADMIN.CANNOT_DEACTIVATE_SELF` و خطاهای اعتبارسنجی.

---

### بخش دوم: بوکمارک و موتور کشف ترندها (`Ekip` & `Trend`)

#### ۴. مدل اکیپ‌های نشان‌شده / بوکمارک (`SavedEkip`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `ICreatedAuditable`
* **مسیر:** `Ekip.Domain.Entities.Ekip`
* **ایندکس‌ها (`SavedEkipConfiguration`):**
  * ایندکس یکتای ترکیبی `(UserId, EkipId)` جهت جلوگیری از بوکمارک تکراری.
  * ایندکس ترکیبی `(UserId, Id DESC)` جهت Keyset Pagination سریع لیست بوکمارک‌های کاربر.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین بیزینس |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه رکورد (UUIDv7). |
| `UserId` | `Guid` (FK) | کاربر ذخیره‌کننده. |
| `EkipId` | `Guid` (FK) | اکیپ ذخیره‌شده. |
| `CreatedAtUtc` | `DateTime` | زمان ذخیره اکیپ (UTC). |

---

#### ۵. مدل ترندهای محاسبه‌شده هر شهر (`CityTrendSnapshot`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `ICreatedAuditable`
* **مسیر:** `Ekip.Domain.Entities.Trend`
* **ایندکس‌ها (`CityTrendSnapshotConfiguration`):**
  * ایندکس ترکیبی `(CityId, CreatedAtUtc DESC, Rank)` برای واکشی سریع جدیدترین رتبه‌بندی ترندهای هر شهر.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین بیزینس |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه اسنپ‌شات ترند (UUIDv7). |
| `CityId` | `Guid` (FK) | شهر هدف (متصل به `City.Id`). |
| `Type` | `TrendType` | نوع ترند (`TagOrTopic = 1`, `LocationName`, `SubCategory`). |
| `Keyword` | `string` | کلیدواژه یا مکان ترندشده (حداکثر ۱۵۰ کاراکتر). |
| `TrendScore` | `decimal` | امتیاز محاسبه‌شده نرخ رشد در ۲۴ ساعت گذشته (`precision(10, 4)`). |
| `ActiveEkipsCount` | `int` | تعداد اکیپ‌های باز مرتبط با این ترند. |
| `Rank` | `int` | رتبه ترند در شهر (بزرگ‌تر یا مساوی `1`). |
| `CreatedAtUtc` | `DateTime` | زمان محاسبه اسنپ‌شات (UTC). |

---

#### ۶. مدل لاگ جستجوهای کاربران (`SearchQueryLog`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `ICreatedAuditable`
* **مسیر:** `Ekip.Domain.Entities.Trend`

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین معماری |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه لاگ جستجو (UUIDv7). |
| `UserId` | `Guid?` (FK) | کاربر جستجوکننده (اختیاری). |
| `CityId` | `Guid` (FK) | شهر محل جستجو. |
| `NormalizedQuery` | `string` | عبارت نرمالایزشده جستجو (طول ۲ تا ۲۰۰ کاراکتر؛ Trim، حروف کوچک و یکسان‌سازی فاصله‌ها). |
| `ResultsCount` | `int` | تعداد نتایج بازگردانده‌شده. |
| `CreatedAtUtc` | `DateTime` | زمان انجام جستجو (UTC). |

* **کاتالوگ خطا (`TrendErrors`):** شامل خطاهای `TREND.INVALID_CITY_ID`، `TREND.INVALID_TREND_TYPE`، `TREND.INVALID_KEYWORD`، `TREND.INVALID_TREND_SCORE`، `TREND.INVALID_ACTIVE_EKIPS_COUNT`، `TREND.INVALID_RANK`، `TREND.INVALID_SEARCH_QUERY`، `TREND.INVALID_RESULTS_COUNT`، `TREND.INVALID_LIMIT` و `TREND.CITY_NOT_FOUND`.

---

### بخش سوم: تنظیمات پویا و Feature Flagهای سیستم (`Ekip.Domain.Entities.Configuration`)

#### ۷. مدل تنظیمات سراسری سیستم (`SystemSetting`)
* **وراثت:** `BaseEntity`, `IAggregateRoot`, `IAuditableEntity` *(دارای کلید اصلی `Guid Id` هماهنگ با کل سیستم و ایندکس یکتا روی `Key`)*
* **مسیر:** `Ekip.Domain.Entities.Configuration`
* **قوانین اعتبارسنجی و رویدادها:**
  * **نرمال‌سازی کلید (`StringExtensions.TryNormalizeSettingKey`):** طول بین ۳ تا ۱۵۰ کاراکتر، حروف کوچک ASCII، ارقام و کاراکترهای `.`، `_` و `-` (بدون `.` در ابتدا یا انتها).
  * **اعتبارسنجی و نرمال‌سازی JSON (`TryNormalizeJson`):** پارس با `JsonDocument.Parse` و سریال‌سازی مجدد جهت تضمین ساختار JSON معتبر.
  * **رویداد دامنه:** صدور `SystemSettingChangedDomainEvent(SettingId, Key, IsPublic, AdminId, OccurredOnUtc)` در `Create` و `Update`.
  * **کاتالوگ خطا (`ConfigurationErrors`):** `CONFIG.INVALID_KEY`، `CONFIG.INVALID_VALUE_JSON`، `CONFIG.INVALID_DESCRIPTION`، `CONFIG.INVALID_PAGE_SIZE`، `CONFIG.INVALID_CURSOR`، `CONFIG.SETTING_NOT_FOUND` و `CONFIG.SETTING_UPDATE_IN_PROGRESS`.

| نام پراپرتی (Property) | نوع داده در C# (Type) | توضیحات و قوانین معماری |
| :--- | :--- | :--- |
| `Id` | `Guid` (PK) | شناسه یکتای تنظیم (UUIDv7). |
| `Key` | `string` (Unique) | کلید یکتای متنی نرمال‌سازی‌شده (مانند `app.force_update_version`). |
| `ValueJson` | `string` | مقدار ساختاریافته تنظیمات (JSON معتبر و نرمال‌سازی‌شده). |
| `Description` | `string` | شرح عملکرد تنظیم در پنل مدیریت (حداکثر ۵۰۰ کاراکتر). |
| `IsPublic` | `bool` | مجوز ارسال این تنظیم به کلاینت‌های عمومی (موبایل/وب). |
| `CreatedByAdminId` | `Guid` (FK) | ادمین ایجادکننده اولیه تنظیم. |
| `UpdatedByAdminId` | `Guid?` (FK) | آخرین ادمین ویرایش‌کننده تنظیم. |
| `CreatedAtUtc` | `DateTime` | زمان ایجاد تنظیم (UTC). |
| `UpdatedAtUtc` | `DateTime?` | زمان آخرین بروزرسانی (UTC). |
