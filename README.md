# Simple Attendance API

ASP.NET Core 8 Web API + MySQL (Pomelo EF Core) + JWT + Swagger. Built from `Simple_Attendance_App_Plan.pdf`.

## Run locally

1. Install the .NET 8 SDK and have MySQL 8 (or MariaDB 10.5+) running.
2. Create an empty database: `CREATE DATABASE attendance_db CHARACTER SET utf8mb4;`
3. Edit `appsettings.json` (or use `appsettings.Development.json` / environment variables):
   - `ConnectionStrings:DefaultConnection`
   - `Database:ServerVersion` (`8.0.36-mysql`, or e.g. `10.6.0-mariadb` for MariaDB)
   - `Jwt:Key` (long random secret, 32+ chars)
   - `Seed:Office` (your office Lat / Lng / RadiusM)
4. `dotnet run` then open `http://localhost:5056/swagger` (or the port printed in the console).

On first start the API creates the 4 tables (`Database:AutoCreate`), the settings row, and the first admin:

| employee number | password |
|---|---|
| `admin` | `Admin@12345` (you must change it on first login) |

Test in Swagger: `POST /api/v1/auth/login` -> copy `token` -> **Authorize** -> paste token ->
`POST /api/v1/auth/change-password` -> now every other endpoint works.

## Endpoints (prefix `/api/v1`)

| Method | Endpoint | Who |
|---|---|---|
| POST | /auth/login | anyone |
| POST | /auth/change-password | logged in |
| POST | /devices/register | employee |
| POST | /attendance/challenge | employee |
| POST | /attendance/check-in | employee |
| POST | /attendance/check-out | employee |
| GET | /attendance/me | employee |
| GET | /admin/employees | admin |
| POST | /admin/employees | admin |
| PUT | /admin/employees/{id} | admin |
| POST | /admin/employees/{id}/reset | admin |
| GET | /admin/attendance?date=&status= | admin |
| GET / PUT | /admin/settings | admin (extra, not in the plan) |

## How the fingerprint check works

1. Phone creates an ECDSA **P-256** key pair in its secure hardware (Android Keystore / iOS Secure Enclave), protected by fingerprint.
2. `POST /devices/register` with the public key as base64 X.509 SubjectPublicKeyInfo.
3. To check in/out: `POST /attendance/challenge` -> `nonce`. The user scans his finger, the phone signs the UTF-8 bytes of `nonce` with SHA-256 ECDSA and sends `{nonce, signature(base64), latitude, longitude}` to `/attendance/check-in` (or `check-out`).
4. Server verifies: code is his, unused, not expired (burned immediately) -> signature matches his registered key -> GPS within `radius_m` of the office (haversine) -> day rules.

Rules (09:00-18:00, Friday weekend, late after 09:15) come from the `settings` table and `App:WeekendDays`. Times are saved in UTC and evaluated in `App:TimeZone` (default `Asia/Riyadh`).

## Notes for deployment

- Put secrets in environment variables on the server instead of the file: `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Seed__AdminPassword`.
- Set `"Swagger:Enabled": false` when you no longer want the docs public.
- If you create tables yourself, use `Database/schema.sql` and set `Database:AutoCreate` to `false`.
- Windows hosting: the time zone falls back automatically (`Arab Standard Time`, then fixed UTC+3).
- If you prefer EF migrations later: `dotnet tool install -g dotnet-ef`, `dotnet ef migrations add Initial`, then replace `EnsureCreatedAsync` with `MigrateAsync` in `Data/DbInitializer.cs`.
