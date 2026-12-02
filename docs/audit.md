# MediGuard technical audit

Audit of commit `f000270` (2 December 2026). Every finding below was checked against the code or reproduced by running it; nothing is assumed from tests passing.

## Implementation state at the start of the audit

| Area | State found |
|---|---|
| Architecture | Six projects with clean dependencies: Detection (no dependencies), Domain (none), Application (Domain, Detection, EF Core), Infrastructure (Application, SQL Server, Identity), Web (composition root), Tests. User administration logic sat in `AdminController` instead of a service. |
| Detection | Normalization, Levenshtein, Jaro-Winkler, bigram Dice, an Indian-English sound key, context comparison, candidate blocking and explanations all work as documented. Score = max(look-alike, sound-alike), one cut-off (0.70) for both workflows. |
| Brand screening | Submit, compare, ranked explained report, history. **No review step or status**: the report was the end of the workflow. |
| Catalogue review | Catalogue add, CSV import with provenance, review run, decisions with mandatory dismissal reason, status filters, decision history, audit. Reviews run inside the web request. **Medicines could not be withdrawn** from a catalogue. |
| Persistence | Organisation query filters on every private entity, transactions for each change plus its audit entry. **No unique constraint** on catalogue entries; **no concurrency control** on pair decisions. |
| Security | Identity with lockout, role + organisation-type policies, fallback policy, bearer-only API, antiforgery on every MVC POST, security headers. **No login rate limiting, no Content Security Policy, no way to disable a user.** |
| Operations | **Only works in Development**: migrations, roles and the first administrator were created by the development seeder, so a Production deployment had no roles and no way to sign in. No health check. Unhandled API errors returned the HTML error page. No backup procedure. |
| Tests | 184 passing: algorithms, domain rules, services on SQLite, full web app through `WebApplicationFactory`. No labelled detection benchmark, no concurrency tests. |

## Findings, by severity

### High

| # | Finding | Evidence | Resolution |
|---|---|---|---|
| H1 | Detection recall at the 0.70 cut-off is 0.71 on published Indian LASA pairs; Celebrex/Celexa (0.69) and Ambisome/Ambiform (0.65) are missed. | `benchmarks/evaluate.cs` on 38 pairs from Naik et al. 2009 | Review cut-off 0.65, screening cut-off 0.60 (decided with the project owner). See `docs/detection-evaluation.md`. |
| H2 | The sound key drops single-letter modifiers: "Telma-H" encodes as `TELMA`, identical to "Telma", because a non-initial H is treated as silent. "Pan-D" only differs by one letter. | Probe: Telma 40 / Telma-H scored 1.00 | Single-letter tokens are encoded as the spoken letter name ("H" → aitch). |
| H3 | Catalogue reviews run inside the HTTP request. A 5,000-medicine catalogue took ~28 s, long enough to time out. | Benchmark runtime section | Reviews become background jobs with Queued/Running/Completed/Failed status and restart recovery (decided with the project owner); pair finding also runs in parallel. |
| H4 | Non-Development environments never apply migrations nor create roles or an administrator, so a Production deployment cannot be used. | `Program.cs` only seeded in Development | Roles and the administrator are bootstrapped in every environment; demo data stays Development-only; migrations are applied explicitly (`dotnet ef database update` or a migration bundle), or automatically when `Database:MigrateOnStartup` is true. |
| H5 | Two reviewers deciding the same pair at once silently overwrite each other's status. | No concurrency token on `LasaPair` | Row-version concurrency token; the losing request is told the pair changed and shown the latest state. |
| H6 | Brand screening stopped at the report: no review request, decisions or status tracking. | Workflow inspection | Screeners record a decision on each match (Concern / Not a concern with reason / Needs discussion); screenings show Open or Reviewed (decided with the project owner). |
| H7 | Unhandled exceptions on `/api/*` were re-executed into the HTML error page. | `UseExceptionHandler("/Home/Error")` applied to every path | API paths return RFC 7807 problem details. |

### Medium

| # | Finding | Resolution |
|---|---|---|
| M1 | Duplicate catalogue entries are only prevented by an application check, which concurrent imports can race past. | Unique index on (organisation, brand name, dosage form); violations become a clear validation error. |
| M2 | Concurrent imports that create the same new ingredient fail with an unhandled unique-key error (HTTP 500). | Unique-key violations during catalogue writes are reported as "changed concurrently, try again". |
| M3 | A user could be created without a role if the role assignment failed, and the user's audit entry was a separate save. User administration logic lived in the controller. | User administration moved to an Infrastructure service; user, role and audit entry are saved in one transaction. |
| M4 | Administrators could not disable an account (e.g. a staff member leaving). | Disable/enable accounts; sign-in is refused and cookies are re-validated every 5 minutes. |
| M5 | No rate limiting on the login form or token endpoint beyond per-account lockout. | Fixed-window rate limiter per client IP on both. |
| M6 | No Content Security Policy; one inline `onclick` handler. | CSP with `script-src 'self'`; the handler moved to `site.js`. |
| M7 | Strengths in different units are reported as different ("1 g" vs "1000 mg"). | Strengths are compared after converting mass units. |
| M8 | Medicines could not be withdrawn; discontinued products stayed in every future review and screening. | Medicines can be withdrawn and restored; withdrawn medicines are excluded from new reviews and screenings, and history is kept. |
| M9 | An import whose header is invalid still created an empty import batch. | The file is rejected without creating a batch. |
| M10 | Sound keys are stored in 200-character columns, but a long name can produce a longer key, which would make the save fail. | Stored keys are truncated to the column length (they are for display only). |
| M11 | `UnauthorizedAccessException` from services surfaced as HTTP 500 in the MVC interface. | Mapped to 403 for pages as it already was for the API. |
| M12 | No health endpoint for load balancers or monitoring. | `/health` checks database connectivity. |
| M13 | The review page listed every pair: a 5,000-medicine synthetic catalogue produced a 23 MB page (found in the SQL Server load test). | Pairs are paged (50 per page in the UI; `page`/`pageSize` in the API). |

### Low and documented

| # | Finding | Status |
|---|---|---|
| L1 | Candidate blocking never compares 2 of the 38 benchmark pairs (Amaryl/Reminyl, Vioxx/Zyvox). Both score 0.43, far below either cut-off, so no flagged pair is lost. | Kept; covered by a regression test that compares blocked and exhaustive results on the benchmark. |
| L2 | Ingredient matching is exact after normalisation: "Amlodipine Besylate" and "Amlodipine" are different ingredients. | Documented limitation; salt-form mapping needs a curated source. |
| L3 | Bearer tokens remain valid for up to one hour after an account is disabled (the bearer handler does not re-check the security stamp). | Documented; token lifetime kept at one hour. |
| L4 | `AllowedHosts` is `*`. | Must be set per deployment; documented in the README. |
| L5 | The 55-pair list in Paramathma 2015 could not be extracted (glyph-encoded PDF), so the benchmark has 38 pairs. | Documented in the evaluation. |

## Verification (3 December 2026)

| Check | Result |
|---|---|
| Automated tests (`dotnet test`) | 237 passed, 0 failed, run twice in a row with the same result; 0 build warnings. Up from 184 before the audit; no existing test was changed to accept wrong behaviour. Tests changed because the intended behaviour changed: review runs are queued (202 Accepted, then completed), API review pairs are paged, and detector options are split into two cut-offs. |
| Detection benchmark | See `docs/detection-evaluation.md`: review cut-off recall 0.76 / precision ≥ 0.83; screening Recall@10 0.96. Guarded by regression tests. |
| Migrations on SQL Server 2022 | All three new migrations applied on start-up against the Docker SQL Server. Existing reviews migrated as Completed with their original times, existing matches as Pending, and existing screenings record the 0.70 cut-off they ran at. The unique catalogue index is unfiltered. |
| Backup and restore | Checksummed backup verified, restored under another name, row counts identical (118 medicines, 13 pairs, 11 audit entries, 5 users), `DBCC CHECKDB` clean, restore copy dropped. |
| Load (SQL Server, through the real pages) | 5,000-row CSV import in 2.3 s. A background review of 5,000 synthetic medicines completed in 30 s while the site stayed responsive, flagging 52,783 pairs because the synthetic names share few syllables. That led to M13. |
| Browser, all four roles | Screening with assessments, including a refused "not a concern" without a reason. Status tracking in the history. Withdrawing a medicine and seeing it excluded from the next review. A queued review refreshing to Completed. A reviewer decision refused as outdated after a colleague's decision. Admin user list and audit log. No console errors under the Content Security Policy. |

## Remaining limitations

| Item | Why it remains |
|---|---|
| Benchmark size (38 positives, one source) | Paramathma 2015 could not be extracted. A larger, independently labelled Indian set is needed before tuning further; more tuning on 38 pairs would overfit. |
| Rhyme and handwriting confusions (Allegra/Viagra, Paxil/Plavix, Lasix/Lenex) | Edit-distance measures do not capture them. A suffix/rhyme signal is the natural next step but must be validated on new data. |
| Ingredient salt forms ("Amlodipine Besylate" vs "Amlodipine") | Needs a curated salt-to-base mapping source. |
| Bearer tokens stay valid up to 1 hour after an account is disabled | The bearer handler does not re-check the security stamp; a server-side token revocation list would be a new component. |
| Postman collection | Updated for the new flows and checked against the API tests' requests, but not executed inside Postman/Newman in this environment. |
| Load-test data | The "Load Test Hospital" (5,000 synthetic medicines, 52,783 pairs) remains in the local development database; delete it or recreate the database if it is not wanted. |
