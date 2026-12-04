# MediGuard

An India-specific Look-Alike Sound-Alike (LASA) medicine name screening platform.

- **Brand screening:** a pharmaceutical company submits a proposed brand name, gets an explainable report of similar existing names, and records its assessment of each match (Concern, Needs discussion, or Not a concern with a reason).
- **Catalogue review:** a hospital analyses its own catalogue for confusable pairs in a background job and records reviewer decisions (Confirmed, Needs discussion, or Dismissed with a reason).

MediGuard is a screening aid. Similarity scores are technical text-comparison signals, not probabilities of medication error, and nothing it produces is a clinical, regulatory or medical-safety decision.

## Projects

| Project | Responsibility |
|---|---|
| `MediGuard.Detection` | Name normalization, Levenshtein, Jaro-Winkler, bigram and phonetic similarity, context comparison, candidate blocking and ranking. No dependencies. |
| `MediGuard.Domain` | Entities and their rules (organisations, medicines, screenings, reviews, decisions, audit entries, import batches). |
| `MediGuard.Application` | Use cases: catalogue, screening, catalogue review, organisations, audit log. |
| `MediGuard.Infrastructure` | EF Core (SQL Server), ASP.NET Core Identity, organisation query filters, migrations. |
| `MediGuard.Web` | MVC pages, the bearer-token API, authorization policies and the development seeder. |
| `MediGuard.Tests` | xUnit v3 tests: algorithms, domain rules, services on SQLite, and the full web app via `WebApplicationFactory`. |

## Requirements

- .NET SDK 11.0.100 (pinned in `global.json`)
- SQL Server 2022 (for example the `mcr.microsoft.com/mssql/server:2022-latest` Docker image)
- `dotnet-ef` 11 for migrations

## First run

Store the connection string and seed credentials in user-secrets (never in `appsettings`):

```bash
cd src/MediGuard.Web
dotnet user-secrets set "ConnectionStrings:MediGuard" "Server=localhost,1433;Database=MediGuard;User Id=sa;Password=<your SA password>;TrustServerCertificate=True"
dotnet user-secrets set "Seed:AdminPassword" "<a password of 10+ characters with upper, lower, digit and symbol>"
dotnet user-secrets set "Seed:DemoPassword" "<another such password>"
dotnet user-secrets set "Seed:AdminDisplayName" "<the administrator's full name>"   # optional
```

Then run the app:

```bash
dotnet run --project src/MediGuard.Web --launch-profile https
```

In Development the app applies migrations on start-up (`Database:MigrateOnStartup` is true in `appsettings.Development.json`) and seeds:

- roles and the administrator `admin@mediguard.test`
- two pharmaceutical companies and one hospital, with demo users sharing `Seed:DemoPassword`:
  `screener@acme-pharma.test`, `screener@zenith-pharma.test`, `pharmacist@cityhospital.test` and `reviewer@cityhospital.test`
- an illustrative reference catalogue and hospital catalogue from `src/MediGuard.Web/SeedData`. This is demo data, not an official registry. Load the real reference data with the NRCeS import below; it withdraws the illustrative reference entries.

To apply migrations without running the app:

```bash
dotnet ef database update -p src/MediGuard.Infrastructure -s src/MediGuard.Web
```

## Deployment (non-Development)

1. **Configure** through environment variables or a secret store, never `appsettings.json`:
   - `ConnectionStrings__MediGuard`
   - `Seed__AdminEmail` and `Seed__AdminPassword`, to create the first platform administrator on first start
   - `AllowedHosts`, set to the site's host name
   - `ASPNETCORE_ENVIRONMENT=Production`. Demo data is never created in Production, even if `Seed:DemoData` is set.
2. **Apply migrations** as a release step before starting the new version:

   ```bash
   dotnet ef migrations bundle -p src/MediGuard.Infrastructure -s src/MediGuard.Web -o efbundle
   ./efbundle --connection "<connection string>"
   ```

   The app refuses to start while migrations are pending, unless `Database:MigrateOnStartup` is true.
3. **Publish and run** with `dotnet publish src/MediGuard.Web -c Release`. On every start the app creates any missing roles and, if configured, the first administrator.
4. **Use the health check.** `GET /health` (anonymous) returns 200 `Healthy` when the database is reachable and has the schema, otherwise 503 `Unhealthy`. Point load-balancer and uptime checks at it.

### Operational behaviour

- **Catalogue reviews run in a background worker inside the app.**
  - Queued runs live in the database, so they survive restarts.
  - A run left Running by a stopped process is requeued after 30 minutes and failed after three attempts.
  - Several instances can share the queue safely.
- **Sign-in is rate-limited** per client address (`Security:SignInAttemptsPerMinute`, default 10) on the login form and `POST /api/auth/token`. Excess attempts get 429. Behind a reverse proxy, configure forwarded headers so the client address is real.
- **Unhandled errors** return RFC 7807 problem details on `/api/*` and the error page elsewhere, without exception details. Details are written to the log with the request id.
- **Disabled accounts.** Administrators can disable accounts. Browser sessions end within 5 minutes; an already-issued API token stays valid until it expires (at most 1 hour).

### Backup and recovery

Take full backups with checksums. This was verified against the Docker SQL Server 2022 container: a restored copy matched the original row for row and passed `DBCC CHECKDB`.

```sql
BACKUP DATABASE MediGuard TO DISK = N'/var/opt/mssql/backup/MediGuard.bak' WITH INIT, CHECKSUM, COMPRESSION;
RESTORE VERIFYONLY FROM DISK = N'/var/opt/mssql/backup/MediGuard.bak' WITH CHECKSUM;
-- Test a restore under another name, compare, then drop it:
RESTORE DATABASE MediGuard_RestoreCheck FROM DISK = N'/var/opt/mssql/backup/MediGuard.bak'
  WITH MOVE N'MediGuard' TO N'/var/opt/mssql/data/MediGuard_RestoreCheck.mdf',
       MOVE N'MediGuard_log' TO N'/var/opt/mssql/data/MediGuard_RestoreCheck_log.ldf', CHECKSUM;
DBCC CHECKDB (MediGuard_RestoreCheck) WITH NO_INFOMSGS;
```

For point-in-time recovery, use the FULL recovery model with scheduled log backups, and copy backup files off the database host.

**Recovering from a failed import or review.**
- **Imports:** an import is one transaction, so a failure leaves the catalogue unchanged.
- **Reviews:** a failed review keeps its status and reason, and a new one can be requested straight away.

### Administrator account

The platform administrator is identified by `Seed:AdminEmail`. The optional `Seed:AdminDisplayName` is the name shown in the interface; it is applied on every start, so changing it in configuration renames the account. The interface shows the administrator's name, email and the *Platform Administrator* role, separately from organisation users.

Only the first administrator is created from configuration. If `Seed:AdminEmail` is later changed while an administrator already exists, no second administrator is created; a warning is logged instead. To change the administrator's sign-in email, update the existing account's `Email`, `NormalizedEmail`, `UserName` and `NormalizedUserName` in `AspNetUsers` (normalized values in upper case), then set `Seed:AdminEmail` to the new address.

## User interface

- **Look:** a soft pastel palette (ivory, mint, aqua, lavender and peach, with charcoal text), frosted-glass cards and rounded components. The palette is defined once as CSS variables at the top of `wwwroot/css/site.css`.
- **Layout:** a sidebar that shows only the sections the signed-in role can open, with the user's name, role and a sign-out button at the bottom; it becomes a slide-out menu below 992 px. The top bar has:
  - a catalogue search (it opens the catalogue page with the search filled in)
  - role-specific quick actions
  - notifications
  - a light/dark theme switch
  - an account menu
- **Notifications:** work waiting for the signed-in user, worked out from their own data on each page (`ViewComponents/NotificationsViewComponent.cs`). For example, screenings with matches to assess, pairs waiting for a decision in the latest review, a failed review, or locked-out accounts for administrators. Nothing is stored, and the same permissions and organisation isolation apply as on the pages.
- **Dashboards:** separate for administrators, brand screeners, pharmacists and reviewers. Each has a hero card with key figures. Every figure comes from the same services as the rest of the application.
- **Screening results workspace:** brand screeners can check a name straight from their dashboard (brand name plus optional ingredients, strength and dosage form). The check opens a dedicated results page at `/Screenings/Details/{id}`, which shows:
  - the submitted medicine
  - summary cards: potential matches, then how many are both look-alike and sound-alike, look-alike only, or sound-alike only. These groups follow the engine's own screening cut-off; the engine has no high, medium or low bands.
  - a table of every match with look-alike, sound-alike and technical scores and its assessment
  - a detail card per match: the two names side by side, score meters, ingredient, strength and dosage-form comparison (from the engine's `ContextComparer`), the reasons it was listed, assessment history and the assessment form
  - The page never labels a name safe or dangerous, and a screening with no matches is not presented as safe.
- **Themes:** light is the default. The choice is saved in the browser (`localStorage`, key `mediguard-theme`) and applied by `wwwroot/js/theme-init.js` in `<head>` before the page is drawn, so the wrong theme never flashes. Colours are CSS variables in `wwwroot/css/site.css` mapped onto Bootstrap 5.3's own variables, so every Bootstrap component follows the theme.
- **No inline script:** behaviour is in `wwwroot/js/site.js` and driven by data attributes, so the Content Security Policy can keep `script-src 'self'`. This covers the theme switch, password reveal, confirmation dialogs (`data-confirm`), button loading states (`data-loading-text`) and printing. Every page still works without JavaScript.
- **Icons:** inline SVG from `Infrastructure/Icon.cs`, with no icon font or external request.

## Roles and data isolation

| Role | Organisation | Can |
|---|---|---|
| Administrator | none (platform) | manage organisations, users (create, disable, enable) and the reference catalogue; read the audit log |
| BrandScreener | pharmaceutical company | screen proposed names, assess matches and read their own organisation's reports |
| Pharmacist | hospital | maintain the hospital catalogue (add, import, withdraw/restore), request reviews, record decisions |
| Reviewer | hospital | record decisions on flagged pairs |

Policies check both the role and the organisation type, and application services check again: hiding a button is never the only protection. EF Core global query filters scope every private record (screenings, hospital catalogues, reviews, pairs and decisions) to the signed-in user's organisation, and services re-check access. Records that belong to another organisation return 404.

## Detection in brief

1. **Normalize:** remove strengths, bare numbers and dosage-form words (`Dolo-650 Tablet` → `DOLO`), but keep modifiers such as `SR`, `DUO` and `D`.
2. **Look-alike:** the mean of Levenshtein, Jaro-Winkler and character-bigram (Dice) similarity.
3. **Sound-alike:** sound keys built from rules for Indian brand spellings and Indian English speech (PH/F, soft C, V/W, Z/J, aspirated consonants, EE/OO; single-letter words such as the "H" in "Telma-H" spoken as letter names), compared with Levenshtein similarity.
4. **Rank:** score = max(look-alike, sound-alike). Screening lists names at or above `Detection:ScreeningMinimumScore` (0.60, at most 20 names); catalogue review flags pairs at or above `Detection:ReviewMinimumScore` (0.65). These are review-workload cut-offs chosen on a published-pair benchmark, not validated risk thresholds.
5. **Explain:** plain-language reasons covering shared prefixes and suffixes, sound keys, shared or differing ingredients, dosage form and strength.
6. **Block:** catalogue review only compares pairs that share a first letter, a first sound, or two bigrams (no flagged pair is lost on the benchmark), and runs the comparisons in parallel.

Withdrawn medicines are excluded from new screenings and reviews. Strengths are compared after converting mass units ("1 g" = "1000 mg").

**Evaluation.**
- **Data:** 38 published Indian LASA pairs (Naik et al. 2009).
- **Catalogue review (0.65):** recall 0.76, precision at least 0.83.
- **Screening:** the published partner appears in the top 10 for 96% of queries.
- **Details:** `docs/detection-evaluation.md`. Reproduce the figures with `dotnet run benchmarks/evaluate.cs`.

The technical audit is in `docs/audit.md`.

## API

All endpoints except `POST /api/auth/token` require `Authorization: Bearer <accessToken>`. Browser cookies are not accepted by the API.

| Method | Path | Policy |
|---|---|---|
| POST | `/api/auth/token` | anonymous |
| GET | `/api/medicines?scope=Reference\|Organisation&search=&page=&pageSize=` | signed in |
| GET | `/api/medicines/{id}` | signed in |
| GET, POST | `/api/screenings` | BrandScreener |
| GET | `/api/screenings/{id}` | BrandScreener |
| POST | `/api/screenings/matches/{id}/decisions` | BrandScreener |
| GET | `/api/reviews`, `/api/reviews/{id}?status=&page=&pageSize=` | Pharmacist or Reviewer |
| POST | `/api/reviews` (202 Accepted; poll the Location until `summary.status` is `Completed` or `Failed`) | Pharmacist |
| GET | `/api/pairs/{id}` | Pharmacist or Reviewer |
| POST | `/api/pairs/{id}/decisions` | Pharmacist or Reviewer |

Errors use problem details:
- **400:** validation failure.
- **403:** wrong role or organisation.
- **404:** missing, or belongs to another organisation.
- **409:** the record changed since you read it.
- **429:** too many sign-in attempts.

Decisions accept an optional `expectedVersion` (the `version` returned with the pair or match). When it is sent, a decision made from an outdated view is refused with 409 instead of overwriting someone else's decision.

Import `postman/MediGuard.postman_collection.json` into Postman, set the `email` and `password` collection variables, then run **Get token** first.

## Reference data: NRCeS Common Drug Codes for India

The real reference catalogue comes from the **Common Drug Codes for India (Flat Files Package)** published by NRCeS, C-DAC Pune (about 94,000 brands). The package is not stored in this repository: its licence allows redistribution only within India. Download it, unpack it anywhere, and import it from the command line. The import runs as a platform administrator (`Seed:AdminEmail`, or `--admin <email>`) and the web app does not need to be running.

```bash
dotnet run --project src/MediGuard.Web -- import-nrces ~/Downloads/CommonDrugCodesForIndia_FlatFilePackage --dry-run
```

The dry run reads and checks every file and prints what would change, without writing anything. Back up the database (see *Backup and recovery*), then run the same command without `--dry-run`.

How the files are used:

| MediGuard | NRCeS source |
|---|---|
| Brand name (compared by the detection engine) | `ProductMaster` product name, e.g. "Pantocid" |
| Source description | `BrandMaster` brand name, e.g. "Pantocid 40 mg/vial powder for solution for injection" |
| Source code | `BrandMaster` identifier (traces the entry back to NRCeS) |
| Dosage form | `GenericMaster` → `DrugFormMaster` coded dose form |
| Manufacturer | `SupplierMaster` supplier name |
| Ingredients and strengths | `GenericMaster` → `SubstanceMaster` substances; each strength is read from the generic name |

Clinical text (indications, contraindications, interactions, toxicity), routes and chemistry columns are not imported. The product name is used rather than the full brand text because the full text ends in dose-form wording ("oral tablet", "powder for solution for injection") that the normaliser does not remove and that would make unrelated names look similar.

The import is one transaction, recorded as an import batch with the problems found in the source (for example brands with no generic, or strengths that could not be read) and an audit entry. It can be re-run with a newer package: records are matched on their NRCeS identifier, so new brands are added, changed ones updated and brands no longer listed withdrawn. Reference entries not loaded from NRCeS (the illustrative demo data) are withdrawn too. Nothing is deleted, because past screening results refer to these medicines.

Known limits of the source data: substances use SNOMED CT names, which are often salts or international names (for example "Acetaminophen" rather than "Paracetamol"), so a screening that enters "Paracetamol" shares no ingredient with those medicines. This affects the context shown beside a match, not the name score. Licence status, licence number and excipients are empty in the package.

**Attribution.** Common Drug Codes for India (Flat Files Package) © 2019 Centre for Development of Advanced Computing (C-DAC), Pune, produced by the National Resource Centre for EHR Standards (NRCeS), licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The package contains SNOMED CT content used under the SNOMED CT Affiliate Licence; redistribution and derived products are permitted within India. Brand and trade names belong to their owners. C-DAC does not warrant the accuracy, completeness or adequacy of the content. MediGuard shows this attribution on the reference catalogue, on each imported medicine and on the About page.

## Catalogue CSV format

```csv
BrandName,Ingredients,DosageForm,Manufacturer
Dolo 650,Paracetamol 650 mg,Tablet,
Augmentin 625 Duo,"Amoxicillin 500 mg + Clavulanic Acid 125 mg",Tablet,
```

`BrandName` and `Ingredients` are required. A file that cannot be read (empty, or missing those columns) is rejected without being recorded; otherwise valid rows are imported in one transaction and invalid or duplicate rows are listed. Ingredients are separated by `+` or `;`. Each import is recorded as an import batch (source, file, user, time, rejected rows) and linked to every medicine it created.

## Tests

```bash
dotnet test
```

The web tests start the real application on in-memory SQLite, seed it with the development seeder using a password generated for the test run, and sign in through the real login form and token endpoint.
