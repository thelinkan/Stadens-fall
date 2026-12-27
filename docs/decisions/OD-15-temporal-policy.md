# OD-15: Time precision, calendar and time-zone policy

**Status:** Closed. Approved by Owner (2026-12-22), with the technical questions Q1, Q2, Q3 and Q8 resolved by the Owner on 2026-12-22 (below). Task 2.1 [M01-W02]. Requirements: R11.5, R11.6, R20.1; OD-15.
**Detailed contracts:** [`docs/content-contracts.md`](../content-contracts.md) section 7.
**Amendment (Owner decision, 2026-12-22):** see "Owner amendments of 2026-12-22" below. It changes the status of the Stockholm history finding from an accepted known limitation to a defect to be resolved at task 2.4, withdraws the 1600 lower bound, and records old-TZDB handling.

## Decision (Owner, approved)

1. **Gregorian calendar.** **Europe/Stockholm** is the game's civil time zone, independent of the player's machine settings.
2. **Integer-based absolute world time with millisecond precision internally.** Authored event precision, date-only information, approximate times and uncertain intervals are kept distinct from the internal clock precision.
3. **ISO 8601** for exact authored timestamps, with unambiguous offset handling. Historical time-zone conversions are deterministic and consistent across supported platforms.
4. **Half-open validity intervals `[start, end)`.** Unknown and approximate information is preserved without inventing exact timestamps.
5. **Tests required** at the implementing tasks: midnight, date boundaries, leap years, daylight-saving transitions, historical validity, ambiguous and nonexistent local times.

## Technical contract proposed within the decision (see contracts section 7)

- `WorldInstant`: signed 64-bit milliseconds since 1970-01-01T00:00:00Z, checked arithmetic.
- Authored forms: exact instant with mandatory `Z` or Stockholm offset, `date`, `month`, `year`, `approx` (centre and tolerance in minutes) and `between` (inclusive earliest and latest). Intervals use `from` and `to` with open ends by omission.
- Case windows for chronology are checked as `[Start, Deadline]` with the successor strictly later (R20.5), which is deliberately stricter than half-open adjacency.
- Policy "Stockholm-1" (version 1): the Europe/Stockholm rules of the pinned TZDB version (2026f) delivered by NodaTime 3.3.7 behind an engine-owned port, with a playable range of 1900-01-01 to 2199-12-31 and a wider historical range for date-level information. The earlier proposal of a fixed UTC+01:00 before 1980 is withdrawn (Q2). The platform time-zone database is never used.

## Rationale and alternatives

- **Platform zone data rejected.** `TimeZoneInfo` differs between Windows and Linux for historical dates. Even the IANA database changed `Europe/Stockholm` to an alias of `Europe/Berlin` in release 2022b, so its pre-1970 content depends on build options ([IANA tzdb 2022b NEWS](https://data.iana.org/time-zones/tzdb-2022b/NEWS)). The Owner requirement of identical results on every platform therefore needs an engine-pinned source.
- **Always-offset timestamps** give one syntax, no implicit choice in the autumn overlap and no dependency on zone data to read a value. Offset-free local times were considered and not proposed.
- **Closed `TimeKnown` bounds, half-open validity intervals** are kept as distinct types so that "possible time range" and "validity" cannot be confused (R11.1).

## Consequences

- Tasks that need time types must not start before the contracts are accepted. Core, Application and the content pipeline must not call `TimeZoneInfo`, `DateTime.Now` or culture-dependent parsing (architecture test at 2.4).
- The Content_Lock and saves record the temporal policy version.

## Depends on this decision

2.4 (time types and dated-value histories), 2.7 (Property 37), 2.9 and 2.14 (chronology, Property 7), 2.11 (round trip), 2.13 (Property 6); later 6.1 (World_Clock, M05, with the OD-14 rates and rounding rule) and the persistence tasks that store `WorldInstant`.

## Owner resolution of open questions (2026-12-22)

| Q | Owner resolution (recorded as given) | Specified in |
| --- | --- | --- |
| Q1 | Use NodaTime with a pinned TZDB version, behind an appropriate abstraction. Core must not depend on NodaTime types in its public domain model if avoidable. Record the library and TZDB versions. Consistent behaviour across Windows and Linux must be verified. | contracts 7.3.1 |
| Q2 | Use the historical time-zone rules supplied by the selected TZDB version, and do not ignore historical DST. Remove the "fixed UTC+01:00 before 1980" policy. Record what the pinned version actually does for Europe/Stockholm. If it differs from Sweden's actual history before 1970, record it as a known limitation for Owner awareness, without working around it. | contracts 7.3.2 |
| Q3 | Offsets approved. Exact authored timestamps must include an explicit offset or `Z`. Reject nonexistent local times and require disambiguation of ambiguous local times. | contracts 7.4, 7.8 |
| Q8 | Accept 1900 to 2199 as the initial supported playable world-clock range (world clock, case windows, `WorldInstant` during play). Do not impose it on historical domain information: birth dates, construction dates, historical documents, gravestones and other records must be able to represent earlier dates without inventing precise timestamps. | contracts 7.3.3, 7.4, 7.5 |

**Design alignment (clarification C).** The design sketch of `WorldInstant` named its member `Ticks`. It now uses `Milliseconds` (design section 3), because the unit is one millisecond and a tick suggests the 100 ns .NET tick.

### Decisions taken in the contract within these resolutions

- **Civil-time port.** Core defines an engine-owned port (working name `ICivilTimeRules`) in terms of `WorldInstant`, `CivilDate`, `CivilDateTime` and a whole-second UTC offset. A NodaTime-backed adapter lives in one infrastructure project (proposed `StadensFall.Time`, referencing Core and NodaTime). The Godot host, the tools and the tests reference the adapter. Core, Application, Content and Generation never reference NodaTime. Task 2.4 adds `NodaTime` to the forbidden prefixes of the Core and Application architecture tests and a test that only the adapter assembly references it. The layering follows design section 1 (Core has no outward dependency, infrastructure implements interfaces that Core or Application define). The port sits in Core and not in Application because Core's time types need it and Core must not reference Application.
- **Historical date range (superseded by Owner decision, 2026-12-22: the 1600 lower bound is withdrawn, see the amendments below).** `date`, `month` and `year` values: proleptic Gregorian 1600-01-01 to 2199-12-31. Exact instants, `approx` and `between` only inside the playable range, because the pinned TZDB has no Swedish rules before 1900. Day boundaries before 1900 use fixed +01:00 by convention.
- **Policy versioning.** Policy Stockholm-1 = TZDB 2026f via NodaTime 3.3.7. The Content_Lock and saves record `{ temporal_policy: 1, tzdb: "2026f" }`. A different TZDB version is a new policy version with Owner approval.

### Dependency and verification

| Item | Version | Licence (package metadata) | Source | Added by |
| --- | --- | --- | --- | --- |
| NodaTime | 3.3.7 (latest stable on nuget.org, confirmed) | Apache-2.0 (licence expression in the `.nuspec`) | https://www.nuget.org/packages/NodaTime/3.3.7, https://github.com/nodatime/nodatime | Task 2.4 |
| Embedded TZDB | 2026f (`DateTimeZoneProviders.Tzdb.VersionId` = `TZDB: 2026f (mapping: 49)`, `TzdbDateTimeZoneSource.Default.TzdbVersion` = `2026f`) | IANA tz database, public domain | inside NodaTime 3.3.7 | Task 2.4 (asserted by a test) |

NodaTime 3.3.7 lists net8.0 and netstandard2.0 targets. The net8.0 build ran on net10.0 in the probe. Its only dependency is `System.Runtime.CompilerServices.Unsafe` 6.1.2 on netstandard2.0. Nothing was added to `Directory.Packages.props` or any lock file at task 2.1.

### Probe record (task 2.1, Windows, temporary console project on net10.0 under `%TEMP%`, deleted afterwards)

Europe/Stockholm offsets at 00:00Z of the date (`DateTimeZoneProviders.Tzdb`):

| Instant | Offset | Zone name | Interval |
| --- | --- | --- | --- |
| 1850-01-01 | +00:53:28 | LMT | before 1893-03-31T23:06:32Z |
| 1900-01-01 | +01 | CET | 1893-03-31T23:06:32Z to 1916-04-30T22:00:00Z |
| 1916-06-01 | +02 | CEST | 1916-04-30T22:00:00Z to 1916-09-30T23:00:00Z |
| 1950-06-01 | +01 | CET | 1949-10-02T01:00:00Z to 1980-04-06T01:00:00Z |
| 1979-06-01 | +01 | CET | same interval |
| 1980-06-01 | +02 | CEST | 1980-04-06T01:00:00Z to 1980-09-28T01:00:00Z |

Also: 1917-06-01 and 1943-06-01 give +02, 1945-06-01 gives +03 (Berlin gives the same at every probed date from 1900 to 1960). `CanonicalIdMap["Europe/Stockholm"]` is `Europe/Berlin`. The alias group of Berlin contains Europe/Copenhagen, Europe/Oslo, Europe/Stockholm, Arctic/Longyearbyen and Atlantic/Jan_Mayen.

Local-time mapping (`MapLocal`, `ZoneLocalMapping.Count`):

| Local time | Count | Result |
| --- | --- | --- |
| 2010-03-28T01:59:59 | 1 | +01:00 |
| 2010-03-28T02:00:00 | 0 | skipped, gap between +01:00 and +02:00 |
| 2010-03-28T02:30:00 | 0 | skipped |
| 2010-03-28T03:00:00 | 1 | +02:00 |
| 2010-10-31T01:59:59 | 1 | +02:00 |
| 2010-10-31T02:30:00 | 2 | ambiguous: 2010-10-31T00:30:00Z (+02:00) and 2010-10-31T01:30:00Z (+01:00) |
| 2010-10-31T03:00:00 | 1 | +01:00 |

Transition instants: 2010-03-28T00:59:59Z gives +01, 01:00:00Z gives +02. 2010-10-31T00:59:59Z gives +02, 01:00:00Z gives +01.

Range edges: local 1900-01-01T00:00:00 is 1899-12-31T23:00:00Z, Unix milliseconds -2208992400000, offset +01. Local 2199-12-31T23:59:59.999 is Unix milliseconds 7258114799999, offset +01. Summer time exists in 2199 (2199-03-31T01:00:00Z to 2199-10-27T01:00:00Z, +02) and in 2100.

NodaTime's assembly manifest holds the resource `NodaTime.TimeZones.Tzdb.nzd`.

### Defect: Stockholm history before 1980 (Owner decision, 2026-12-22: not an accepted limitation; resolved at task 2.4)

The text below is the task 2.1 finding, kept as evidence. Its former heading "Known limitation (not worked around)" is withdrawn (see "Owner amendments of 2026-12-22").

NodaTime's Europe/Stockholm is Germany's history from the 2022b link. To our knowledge of the IANA `backzone` data, Sweden used summer time only in 1916 (with other start and end dates), not in 1917, 1918 and 1940 to 1949, and never had the 1945 +03:00. The probe shows that the pinned data has summer time in all those years. Before 1900 the local mean time also differs. This was not checked against `backzone` in this task. Results for civil times from 1900 to 1979 are therefore as accurate as Berlin's history. From 1980 on, Sweden and the pinned data agree. Correcting it is a new policy version with other data (see the amendments below).

### Verification plan

- **Cross-platform behaviour is not verified at task 2.1** and is not claimed. NodaTime is expected to be platform independent because the tz data is an embedded resource and the TZDB provider does not call the operating system's zone database. Task 2.4 makes this an **acceptance criterion**: the same golden-table tests for Europe/Stockholm run locally on Windows and in CI on ubuntu-24.04 and must produce identical results. No SDK was installed in WSL for this task.
- Task 2.4 also implements the civil-time port and adapter, the architecture tests, the TZDB version assertion, and the test matrix of contracts section 7.9 (midnight, date boundaries, leap years, DST transitions, historical validity, ambiguous and nonexistent local times, ranges).
- Task 2.7 (Property 37), 2.11 (round trip), 2.13 (Property 6) and 2.14 (Property 7) reuse the port.

## Owner amendments of 2026-12-22

Recorded as "Owner decision, 2026-12-22". Documentation only. Nothing was added to any project, `Directory.Packages.props` or lock file.

1. **Historical time-zone accuracy.** NodaTime stays. Using Berlin's historical offsets for Sweden between 1916 and 1980 is **not** the intended behaviour, and the Stockholm = Berlin result is a **defect to be resolved at task 2.4**, not an accepted limitation. Task 2.4 investigates first the historical Swedish zone data in the IANA TZDB `backzone` file, with a pinned and reproducible TZDB-based solution preferred over independently maintained historical rules. Option to evaluate, not asserted to work: a NodaTime-compatible time-zone data file built from a pinned IANA release including `backzone` and loaded through the NodaTime TZDB source API. If the supplementary data cannot reasonably be integrated, a small, source-verified historical correction behind the existing civil-time port is presented to the Owner. Until task 2.4 resolves it, **no content may rely on pre-1980 Stockholm offsets**. Task 2.4 includes Swedish historical reference tests (1900 to 1980, including the 1916 summer time and the years without summer time, values sourced from and cited to the pinned IANA `backzone` data) plus the modern golden table, identical on Windows and Linux CI. The IANA release (data version) used is pinned and recorded alongside the NodaTime version, and **the temporal-policy identity changes if the data source changes** (Stockholm-1 is therefore provisional). Contracts 7.3.2, 7.3.3, 7.9.
2. **Historical lower bound.** No general lower bound of 1600. Date-only, month and year forms support the practical range of the selected Gregorian date representation (proleptic Gregorian years 1 to 9999 as in .NET `DateOnly`, the range the design's engine-owned `CivilDate` uses, with the exact bounds and the representation type chosen at task 2.4). The playable world-clock range 1900 to 2199 is unchanged. Exact historical instants before 1900 are not required at this stage and stay disallowed for now (not a permanent rule). The Julian-calendar note stays: authors convert, or record as approximate or date-only with a source note. This supersedes "Historical date range (provisional until M03-W01)" above.
3. **Old time-zone databases.** Approved: the concrete retention and resolution mechanism is defined at M03-W01 and the release retention policy is finalised before M12. The temporal-policy identity and TZDB version are already recorded in the Content_Lock. An unavailable historical version is never silently replaced with a different one: the diagnostic is a `SFC-SAVE-*` or `SFC-DEP-*` code defined with the mechanism at M03-W01, and the save or case is reported as not loadable, not reinterpreted.

## Open items

None blocking. Assigned: the Stockholm defect and the historical date representation (task 2.4), and retention of old TZDB data for supported saves (M03-W01 and before M12).

## Task 2.4 outcome (backzone investigation, 2026-12-22; Owner review pending)

The Stockholm = Berlin defect is resolved with IANA data, not with hand-written rules. Details: docs/content-contracts.md section 7.3.4 and docs/dependency-register.md section 2.3.

| Question | Result |
| --- | --- |
| Does NodaTime 3.3.7 accept data built from backzone? | Yes. NodaTime's TZDB compiler (not on NuGet) builds from the NodaTime source, tag 3.3.7, commit cee37f17fcb462d0d17c3374844e253c96e4a7cd. It reads only the fixed file list (africa to systemv, backward) and never backzone, so tools/build-tzdb.ps1 first derives a source directory: the Zone Europe/Stockholm block of backzone (lines 1561 to 1566 of tzdata2026f) replaces the line Link Europe/Berlin Europe/Stockholm of backward. TzdbDateTimeZoneSource.FromStream loads the result. |
| Is it reproducible? | Yes. Pinned (full values, source https://data.iana.org/time-zones/releases/tzdata2026f.tar.gz): tarball SHA-256 `01B4A91CEC5167ED48C11E8AB78F2048CEAD78CE94B0CAFCAD0AE8C5A3044D3D`, NodaTime commit `cee37f17fcb462d0d17c3374844e253c96e4a7cd`, CLDR file SHA-256 `B329FB0C7D2E54892D5ED2E880544287D31E721A2C2CE7435436D17CFED4370D`, backzone block (lines 1561 to 1566) SHA-256 `7F1456923E37E42042C6FC65E192FBD39AB30B7FAFB1EA2348659E65092300A1`, result SHA-256 `77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266`. Four builds on Windows gave identical bytes. No Linux build was run. |
| Size | 133,014 bytes. Not a large asset. Committed as an embedded resource. |
| Unmodified baseline | The same compiler on the unmodified tarball gives Europe/Stockholm = Europe/Berlin (CanonicalIdMap), as the embedded data does, so the cause is the data selection and not the compiler. |
| Result for Europe/Stockholm | LMT +01:12:12 to 1878-12-31T22:47:48Z; SET +01:00:14 to 1899-12-31T22:59:46Z; CET +01:00; CEST +02:00 only 1916-05-14T22:00Z to 1916-09-30T23:00Z; CET until 1980; EU rules from 1980-04-06T01:00Z. No summer time 1917 to 1979 and no +03:00 in 1945. |
| IANA signature | IANA publishes a GPG signature (tzdata2026f.tar.gz.asc). It was not verified (no gpg on the development machine). The pin is the SHA-256 computed on download. |

**Temporal policy.** The data source changed, so the identity changed: **Stockholm-2, version 2** (the provisional Stockholm-1 was never implemented or recorded). The Content_Lock and saves record { temporal_policy: 2, tzdb: "2026f" }, and ICivilTimeRules.DataIdentity names the data variant.

**Date representation (decided at task 2.4).** CivilDate, an engine-owned wrapper around DateOnly: 0001-01-01 to 9999-12-31, authored forms up to 2199-12-31 (contracts 7.3.4). This supersedes "chosen at task 2.4" in the amendments above.

**Open for the Owner.** (1) Review and approve the data approach (embedded .nzd built from backzone, only the Stockholm zone changed, policy Stockholm-2). (2) Decide whether the whole backzone selection for zone.tab zones is wanted instead (not needed by the game, larger blast radius; not done). (3) Linux identity is shown only by the first CI run after an authorised push.

## Owner decisions on task 2.4 (2026-12-22)

1. **Stockholm-only backzone approved.** Only `Europe/Stockholm` is taken from `backzone`; no other zone changes.
2. **Pinned SHA-256 is sufficient for development.** Source: https://data.iana.org/time-zones/releases/tzdata2026f.tar.gz. Full checksums are recorded above, in `docs/dependency-register.md` section 2.3 and in the header of `tools/build-tzdb.ps1`. Independent verification of the IANA GPG signature is desirable before a public release and is a release-readiness item of task 13.11.
3. **Policy Stockholm-2 (version 2) approved.**
4. **`ValueSource` approved as provisional provenance** of dated values. Attribute-level provenance stays separate from entity-level provenance (contracts section 3.7). The generator tasks (4.9) replace or extend it with the full generation provenance (R22.1, R54.8).
5. **History is chronological and ordinary gameplay never modifies the past.** `History<T>.TryAppend` appends in chronological order. Authored historical data may be sorted and validated before initialisation. `History<T>.TryRecord` records a change during play at world time `now`: it rejects a start before `now` (`Retroactive`). A future-dated (scheduled) entry does not block it: a change starting at or after `now` and before the first scheduled entry is inserted ahead of that entry (contracts section 7.6). Any future correction or migration of recorded history is not defined and not allowed until it is explicitly specified. Such a specification must preserve records the Player has acquired (journal, evidence, transcripts) and the consistency of active cases and their preserved start backups.

6. **Owner clarifications (2026-12-22), recorded in contracts sections 7.6 and 3.7.** (a) Unconditional scheduled changes (`History<T>` Scheduled entries, certain at their time) are distinct from conditional future events, which depend on something occurring. Conditional changes are not stored as scheduled entries and become effective only when the event occurs; the mechanism is defined at task 6.4. Scheduled values never reach player-facing information: player projections and `AsOf`/`Current` for the present show recorded values only, and `Scheduled()` is internal (tests at 2.7 and 2.20). (b) Requiring persons to carry physical attributes (2.9, 4.9) does not require known values: `Known.Unknown` stays valid where contracts permit it, and the validator checks slot presence and vocabulary conformity of known values only.
