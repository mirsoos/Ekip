# ⚙️ مستندات زیرساخت پایگاه‌داده، EF Core و ارکستراسیون .NET Aspire

## ۱. لایه `Ekip.Persistence`
* **`EkipDbContext`:**
  * شامل **۴۶ جدول دامنه** (۴۶ `DbSet<T>`) + **۳ جدول بومی MassTransit Outbox/Inbox** (`inbox_state`, `outbox_state`, `outbox_message`). نام جدول‌ها مفرد و `snake_case` است (مثلاً `user_account`, `face_verification_attempt`). جدول‌های `FaceVerificationAttempt`, `Badge`, `UserBadge`, `Mission`, `UserMissionProgress` از جمله DbSetها هستند.
  * ثبت اکستنشن‌های PostgreSQL شامل `postgis`، `vector` و `pg_trgm` (برای جستجوی فازی نام شهرها با ایندکس `GIN`).
  * کنترل همزمانی خوش‌بینانه (`Optimistic Concurrency`) با Shadow Property متصل به `xmin`.
  * فیلتر سراسری `ISoftDeletable` (`!IsDeleted`) در `OnModelCreating` و متدهای **`GetDomainEvents()`** و **`ClearDomainEvents()`** برای استخراج و پاک‌سازی اتمیک رویدادهای دامنه.
  * ثبت به صورت **`AddDbContextPool<EkipDbContext>`** (کانتکست کاملاً Stateless جهت سازگاری با Pooling و Aspire).
* **`AuditableAndSoftDeleteInterceptor`:**
  * تزریق `TimeProvider` جهت ثبت یکپارچه زمان‌های UTC (`DateTimeKind.Utc`).
  * جلوگیری از ویرایش/حذف جداول `IAppendOnlyEntity` در `ChangeTracker`.
  * تبدیل حذف فیزیکی `ISoftDeletable` به `IsDeleted = true` و `DeletedAtUtc` همراه با محافظت از Owned Entityها در برابر پاک‌شدن ناخواسته.
* **`PropertyBuilderExtensions`:**
  * **`HasJsonbConversion<T>()`:** تبدیل ساختارهای پیچیده و `IReadOnlyDictionary` (مانند `PlanEntitlements`) به `jsonb` با `System.Text.Json` و `ValueComparer<T>` اختصاصی.
  * **`HasPgVectorConversion(dimensions)`:** تبدیل `float[]` دامنه به `Pgvector.Vector` با `ValueComparer<float[]>` برای ستون‌های `vector(1536)`.
* **ایندکس‌های یکتای Soft Delete:**
  * در `UserAccount` ایندکس‌های یکتای `username`، `email` و `phone_number` دارای فیلتر `is_deleted = false` هستند؛ اما `national_id_hash` و `referral_code` سراسری یکتا می‌مانند.
  * ستون `OAuthProviders` (`jsonb`) دارای ایندکس `GIN jsonb_path_ops` با نام `ix_user_account_oauth_providers` و فیلتر `is_deleted = false` است.
* **پیکربندی‌ها (`Ekip.Persistence/Configurations/`):** از جمله `UserAccountConfiguration`, `UserRelationConfiguration`, `FaceVerificationAttemptConfiguration`, `SubscriptionPlanConfiguration`, `BadgeConfiguration`, `MissionConfiguration`, `UserBadgeConfiguration`, `UserMissionProgressConfiguration`, `MediaAssetConfiguration` و ... .
* **پرس‌وجوها و مخزن‌ها:** پوشه‌های `Queries/` (کوئری‌های Dapper سمت Read) و `Repositories/` (پیاده‌سازی قراردادهای `Ekip.Application/Interfaces/Repositories/`).
* **`DependencyInjection.cs`:** ثبت `EkipDbContext` (Pooling)، Interceptorها، مخزن‌ها، `IUnitOfWork` و `ISqlConnectionFactory`.

---

## ۲. ارکستراسیون `.NET Aspire` (`Ekip.AppHost`)
* **پیش‌نیاز محیط توسعه:** Docker Desktop به‌روز (Linux Containers / WSL 2).
* **موتور دیتابیس:** کانتینر سفارشی `postgres:18.7` با نصب پکیج‌های رسمی `postgresql-18-postgis-3` و `postgresql-18-pgvector` در مسیر `Ekip.AppHost/docker/postgres/Dockerfile` (بدون پسوند فایل).
* **منبع Aspire:** دیتابیس با نام **`"EkipDatabase"`**، ولوم پایدار `ekip-postgres-data` و ابزار وب `pgweb` رجیستر شده است.
* **Object Storage محلی (S3-compatible):** کانتینر **`rustfs/rustfs:latest`** با نام `rustfs`، دو Endpoint HTTP روی پورت‌های `9000` (API) و `9001` (Console)، محیط‌های `RUSTFS_ACCESS_KEY`, `RUSTFS_SECRET_KEY`, `RUSTFS_ADDRESS`, `RUSTFS_CONSOLE_ENABLE`, `RUSTFS_CONSOLE_ADDRESS` و ولوم پایدار `ekip-rustfs-data` روی `/data`.
* **Redis و RabbitMQ:** کانتینر Redis (پورت `6379`، ولوم `ekip-redis-data`) و RabbitMQ (پورت `5672`، ولوم `ekip-rabbitmq-data`، همراه با Management Plugin).
* **پیکربندی `Ekip.Api`:** فراخوانی `AddPersistenceServices(builder.Configuration)` و سپس `EnrichNpgsqlDbContext<EkipDbContext>()` (با حفظ Retry، HealthCheck و Tracing). در AppHost، `Ekip.Api` با `WithReference` به `ekipDb`، `redis`، `rabbitmq` متصل و منتظر `rustfs` است.

---

## ۳. قوانین Migration و تاریخچه اسکیما
* **تولید Migration جدید (از PMC):**
  ```powershell
  Add-Migration <MigrationName> -Project Ekip.Persistence -StartupProject Ekip.Api
  ```
* **Migrationهای ثبت‌شده در `Ekip.Persistence/Migrations/`:**
  1. `20261222133907_InitialEkip`: ایجاد کامل ۴۵ جدول دامنه + ۳ جدول Outbox/Inbox (کل ۴۸ جدول `CreateTable`) در فازهای ۱ تا ۵.
  2. `20261227115227_AddFaceVerificationAndVerifiedFaceAsset`: افزودن جدول `face_verification_attempt` با ایندکس `(user_id, id DESC)` و ایندکس یکتای جزئی `status = 1` روی `user_id`، به‌علاوه ستون `verified_face_asset_id` روی `user_account`. (ایندکس `GIN jsonb_path_ops` روی `oauth_providers` در Migration اولیه ایجاد شده است.)
