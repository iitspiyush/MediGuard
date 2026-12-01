# MediGuard

An India-specific Look-Alike Sound-Alike (LASA) medicine name screening platform.

- **Brand screening:** a pharmaceutical company submits a proposed brand name and gets an explainable report of similar existing names.
- **Catalogue review:** a hospital analyses its own catalogue for confusable pairs and records reviewer decisions.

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
```

Then run the app:

```bash
dotnet run --project src/MediGuard.Web --launch-profile https
```

In Development the app applies migrations and seeds:

- roles and the administrator `admin@mediguard.test`
- two pharmaceutical companies and one hospital, with demo users sharing `Seed:DemoPassword`:
  `screener@acme-pharma.test`, `screener@zenith-pharma.test`, `pharmacist@cityhospital.test` and `reviewer@cityhospital.test`
- an illustrative reference catalogue and hospital catalogue from `src/MediGuard.Web/SeedData`. This is demo data, not an official registry.

To apply migrations without running the app:

```bash
dotnet ef database update -p src/MediGuard.Infrastructure -s src/MediGuard.Web
```

## Roles and data isolation

| Role | Organisation | Can |
|---|---|---|
| Administrator | none (platform) | manage organisations, users and the reference catalogue; read the audit log |
| BrandScreener | pharmaceutical company | screen proposed names and read their own organisation's reports |
| Pharmacist | hospital | maintain the hospital catalogue, run reviews, record decisions |
| Reviewer | hospital | record decisions on flagged pairs |

Policies check both the role and the organisation type. EF Core global query filters scope every private record (screenings, hospital catalogues, reviews, pairs and decisions) to the signed-in user's organisation, and services re-check access. Records that belong to another organisation return 404.

## Detection in brief

1. **Normalize:** remove strengths, bare numbers and dosage-form words (`Dolo-650 Tablet` → `DOLO`), but keep modifiers such as `SR`, `DUO` and `D`.
2. **Look-alike:** the mean of Levenshtein, Jaro-Winkler and character-bigram (Dice) similarity.
3. **Sound-alike:** sound keys built from rules for Indian brand spellings and Indian English speech (PH/F, soft C, V/W, Z/J, aspirated consonants, EE/OO), compared with Levenshtein similarity.
4. **Rank:** score = max(look-alike, sound-alike). Matches at or above `Detection:MinimumScore` (default 0.70, a review-workload cut-off rather than a validated threshold) are reported.
5. **Explain:** plain-language reasons covering shared prefixes and suffixes, sound keys, shared or differing ingredients, dosage form and strength.
6. **Block:** catalogue review only compares pairs that share a first letter, a first sound, or two bigrams.

## API

All endpoints except `POST /api/auth/token` require `Authorization: Bearer <accessToken>`. Browser cookies are not accepted by the API.

| Method | Path | Policy |
|---|---|---|
| POST | `/api/auth/token` | anonymous |
| GET | `/api/medicines?scope=Reference\|Organisation&search=&page=&pageSize=` | signed in |
| GET | `/api/medicines/{id}` | signed in |
| GET, POST | `/api/screenings` | BrandScreener |
| GET | `/api/screenings/{id}` | BrandScreener |
| GET | `/api/reviews`, `/api/reviews/{id}?status=` | Pharmacist or Reviewer |
| POST | `/api/reviews` | Pharmacist |
| GET | `/api/pairs/{id}` | Pharmacist or Reviewer |
| POST | `/api/pairs/{id}/decisions` | Pharmacist or Reviewer |

Import `postman/MediGuard.postman_collection.json` into Postman, set the `email` and `password` collection variables, then run **Get token** first.

## Catalogue CSV format

```csv
BrandName,Ingredients,DosageForm,Manufacturer
Dolo 650,Paracetamol 650 mg,Tablet,
Augmentin 625 Duo,"Amoxicillin 500 mg + Clavulanic Acid 125 mg",Tablet,
```

`BrandName` and `Ingredients` are required. Ingredients are separated by `+` or `;`. Each import is recorded as an import batch (source, file, user, time, rejected rows) and linked to every medicine it created.

## Tests

```bash
dotnet test
```

The web tests start the real application on in-memory SQLite, seed it with the development seeder using a password generated for the test run, and sign in through the real login form and token endpoint.
