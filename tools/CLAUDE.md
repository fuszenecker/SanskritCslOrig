# CLAUDE.md — tools/ (SanskritDictionaries, the `ds` command)

An offline CLI for searching the csl-orig dictionaries. User documentation:
[README.md](README.md); history and release notes: [CHANGELOG.md](CHANGELOG.md).
The repository root [CLAUDE.md](../CLAUDE.md) applies here too: **never modify
anything under `../v02/`**. This tool only reads it.

## Layout

```
tools/
  SanskritDictionaries.slnx
  install.sh                       source-tree install: publish + ~/.local/bin/ds symlink + config data_dir
  CHANGELOG.md                     Keep a Changelog; the release notes are cut from it
  SanskritDictionaries/            console app (AssemblyName = SanskritDictionaries)
    Program.cs                     argument parsing, commands, pager, colour decision
    Config.cs                      JSON config + DS_* env + CLI override, data-dir discovery
    Translit.cs                    SLP1 <-> HK / ITRANS / IAST / Devanagari, NormKey, LooseKey
    DictIndex.cs                   SQLite index: build, staleness, lookup, glob, suggestions
    Renderer.cs                    Cologne markup -> ANSI text, abbreviation expansion, wrapping
    Abbreviations.cs               AbbrTable: embedded csl-pywork abbreviation/source tables
    Abbreviations/*.txt            <d>ab.txt, <d>auth.txt (embedded resources)
    Dicts.cs                       dictionary titles, order, special handling sets
    WindowsConsole.cs              enables ANSI colours in classic conhost
  SanskritDictionaries.Tests/      MSTest
    Fixture.cs, Env.cs             temp fake v02 tree; scoped environment variables
    *Tests.cs                      translit, renderer, index, abbreviations, config, CLI end-to-end
    RealDataTests.cs               [TestCategory("RealData")] checks over the real ../v02
  packaging/
    publish.sh                     self-contained single-file publish for one RID
    stage-data.sh                  copies redistributable v02 data + licence headers
    bundle-exclude.txt             dictionaries never bundled (ap, fri)
    build-deb.sh, deb-control.in   .deb (amd64, arm64)
    build-rpm.sh, *.spec           .rpm (x86_64, aarch64)
    build-nsis.sh, installer.nsi   Windows x64 installer (built with makensis on Linux)
    copyright                      licence notice shipped in every package
    release-notes.sh               cuts a version's section out of CHANGELOG.md
    update-abbreviations.sh        refreshes Abbreviations/ from csl-pywork
../.github/workflows/sanskrit-dictionaries.yml   CI + packages + release
```

Build/test: `dotnet build SanskritDictionaries.slnx`, `dotnet test SanskritDictionaries.slnx`.

## Technical decisions

1. **.NET 10, C#.** The user's default platform. Single external dependency:
   `Microsoft.Data.Sqlite`. No CLI parser library (System.CommandLine) – the
   handful of options are parsed by hand in `Program.Parse`.
2. **Name: the project/binary is `SanskritDictionaries`, the command is `ds`.**
   `ds` is only what the installers create: the `/usr/bin/ds` symlink (deb/rpm),
   the `~/.local/bin/ds` symlink (`install.sh`), the `ds.cmd` shim (Windows,
   no symlinks there). Don't rename the assembly to `ds`. Config/cache
   directories are still called `ds`.
3. **SQLite index, but the text comes from the source.** The index stores only
   keys + `(dict, L, k1, k2, h, pc, byte offset, length)`; the entry body is
   read from `v02/<d>/<d>.txt` at display time, so what is shown is exactly
   what is on disk. Size ≈260 MB, full build ≈1 min.
4. **Per-dictionary staleness.** The `meta` table holds each source file's
   size + mtime; if it changes, only that dictionary is re-indexed
   (automatically with `auto_index`). `PRAGMA user_version` =
   `DictIndex.IndexVersion`; bump it when the schema or key derivation changes →
   automatic full rebuild. A bulk build (>3 dictionaries) drops the secondary
   indexes and recreates them afterwards.
5. **SLP1 is the pivot.** Every input scheme is decoded to SLP1, every output is
   encoded from SLP1. Roman schemes: token table, greedy longest match; the
   first token for an SLP1 value is the output form, the rest are input
   aliases (ITRANS `aa`, `chh`, `x`, …). Devanagari: separate inherent-a/virama
   algorithm. IAST input is lower-cased and NFC-normalised. Devanagari/IAST
   queries are auto-detected; for ASCII the configured `input` decides.
6. **Romanised output is always decodable.** At each token boundary the encoder
   checks whether the two tokens would be read back as one (a+u → `au`,
   k+h → `kh`, ITRANS a+a → `aa`) and then inserts `_` (HK, ITRANS) or, in
   IAST, the traditional diaeresis (`aü`, `aï`). The decoders accept both.
   Verified over all 377 539 distinct SLP1 headwords of v02: lossless round
   trip in all five schemes (`RealDataTests`).
7. **Three key levels** (`keys` table: `key`, `norm`, `loose`):
   - `key` = k1 without accent marks (`--exact`, GLOB),
   - `norm` = `NormKey`: letters only, homorganic nasal before a stop → `M`,
     final `H` dropped (default lookup),
   - `loose` = `LooseKey`: phonetic skeleton for suggestions. Suggestions:
     bucket by the skeleton's first letter (index range scan) + length filter,
     then optimal-string-alignment distance (adjacent swap = 1 edit)
     ≤ max(1, 30 % of the length).
8. **Dictionary-specific handling** (`Dicts.cs`), based on inspecting the data:
   - `EnglishHeadwords` (ae, mwe, bor): k1 is English, matched against the raw
     lower-cased query (kind=2), not the transliteration.
   - `WholeBodySanskrit` (skd, vcp, armh, nybj, nmmb): no `{#..#}`, so every
     text run outside markup is transliterated.
   - `SynonymLexicons` (abch, acph, acsj, nmmb): no `<k1>`; every word of
     `<syns>a-puM,b-strI` is a key (kind=1), gender suffix dropped.
   - `{{Lbody=N}}`: alternate headword; the CLI shows record L=N of the same
     dictionary (the renderer drops any unresolved marker). Every target
     resolves in v02 (`RealDataTests`).
9. **Rendering** (`Renderer`): inline corrections `{{old->new||…}}` → `new`;
   metadata (`<info …/>` – also with nested `<s>` inside the attribute –,
   `<lbinfo/>`, `<eid>`, `{part=…}`, `;` lines, `[Page…]`, 🞄) dropped; print
   lines joined, a word broken by a hyphen at the end of a line re-joined;
   `{#..#}`/`<s>` transliterated; `{%..%}` italic, `{@..@}` bold, `<ls>`,
   `<lex>`, `<ab>`, `<hom>` coloured; `<div>`/`<P>`/ae `Ⓑ Ⓝ` → new paragraph.
   Wrapping by visible width (without ANSI codes and combining marks).
   `RealDataTests` renders all ≈1.5 M entries and asserts that no raw markup
   survives.
10. **Abbreviation expansion** (`-x`): tables from csl-pywork
    (`v02/distinctfiles/<d>/pywork/<d>ab/<d>ab_input.txt`, `…/<d>auth/tooltip.txt`),
    stored BOM-free and embedded as resources, so the tool stays offline.
    `<ab>`/`<lex>`: whole-text lookup, else part by part; `<ls>`: longest source
    key that prefixes the text at a word boundary; inline `<ab n="…">` /
    `<ls n="…">` win. The expansion is injected as an internal `<x>⟨…⟩</x>`
    element before tokenising, so it is styled but never transliterated.
    Refresh with `packaging/update-abbreviations.sh`; it skips the dictionaries
    in `bundle-exclude.txt` (the `ap` tables would otherwise ship in the binary).
11. **Colour is on by default** (the user asked for it), even when piped; a
    256-colour palette **tuned for a dark background** (no "dim" attribute,
    light tints). Off with `--no-color` (scripts, AI agents), `"color": "never"`,
    or `NO_COLOR` (unless `--color` is given explicitly). `auto` = only on a
    terminal. Windows: VT processing is switched on via `SetConsoleMode`.
12. **Config: JSON** (`~/.config/ds/config.json`, `%APPDATA%\ds` on Windows;
    comments and trailing commas allowed) – System.Text.Json, no extra package
    (TOML would need one). Precedence: default < file < `DS_<KEY>` < CLI.
    Unknown keys are an error. `Config.ConfigPath` is evaluated on every use,
    so tests can redirect it with `XDG_CONFIG_HOME`.
13. **Data directory**: `data_dir`; otherwise walk up from the binary and the
    current directory looking for `v02/` (finds the source tree and the Windows
    install's `v02\`), then `/usr/share/sanskrit-dictionaries/v02` (deb/rpm).
14. **Pager**: on a terminal, when the output is taller than the screen →
    `$PAGER` or `less -RFX`; `--no-pager` / `"pager": "never"` turns it off.

## Packaging

- **Self-contained single-file** publish per RID (`linux-x64`, `linux-arm64`,
  `win-x64`) with `IncludeNativeLibrariesForSelfExtract` (SQLite's native
  library). No .NET runtime needed on the target.
- **Bundled data**: `stage-data.sh` copies `v02/<d>/<d>.txt` +
  `<d>header.xml` (the licence) for every dictionary except those in
  `bundle-exclude.txt`, plus `LICENSE` and `docs/LICENSE_SURVEY.*`.
  **`ap` is excluded: its header says "all rights reserved, no reproduction
  without permission". `fri` is excluded: no licence metadata.** Don't add
  them back without a licence change upstream.
- **deb/rpm**: binary in `/usr/lib/sanskrit-dictionaries/`, data in
  `/usr/share/sanskrit-dictionaries/v02/`, `/usr/bin/ds` symlink. The rpm spec
  disables stripping/`__os_install_post` (would corrupt the single-file bundle)
  and `AutoReqProv`. Pre-release versions `x.y.z-rc.1` become `x.y.z~rc.1`.
  Permissions are normalised (0755/0644) regardless of the builder's umask.
- **NSIS**: built on Linux with `makensis`. The system `PATH` is edited through
  PowerShell, never with NSIS string functions (1024-char limit would truncate
  a long PATH). Uninstall removes the PATH entry; config and index are kept.
- `SD_PUBLISH_DIR=<dir>` makes the build scripts reuse an existing publish.

## CI and releases

Workflow `../.github/workflows/sanskrit-dictionaries.yml` (paths `tools/**`):

1. **test** – `dotnet test` (unit + end-to-end + RealData over the checked-out v02).
2. **package** – publish the three RIDs, build deb/rpm (amd64, arm64) and the
   NSIS installer, upload them as workflow artifacts.
3. **verify** – install and smoke-test every package for real: the .deb on
   Ubuntu, the .rpm in a Fedora container, the NSIS installer silently on a
   Windows runner (`ds kRtvA`, `ds -x`, uninstall).
4. **release** – only for a tag `sanskrit-dictionaries-vX.Y.Z`: checks that the
   tag matches a `CHANGELOG.md` section, cuts it with `release-notes.sh`, and
   creates the GitHub release with all packages and `SHA256SUMS`.

Release steps: move the `Unreleased` items into `## [X.Y.Z] — YYYY-MM-DD`,
merge via PR, then push the tag `sanskrit-dictionaries-vX.Y.Z`. Never commit
or push data under `v02/` as part of this.

## Roadmap: stemmer (next milestone)

Goal: find the dictionary entry for an **inflected form** (`devAya`, `devEH`,
`gacCati`, `kftvA`, `gataH`) – today the query must be the headword itself.
Agreed with the user as the next round of work (2026-12-06).

Design (proposal):

1. **Dictionary-validated candidate generation.** Strip known endings with
   rule tables and propose stems; accept a candidate **only if it is a headword
   in the index** (`norm` key). The dictionaries themselves act as the lexicon,
   which keeps false stems out. Rank: exact match > fewer rules applied >
   more dictionaries containing the stem.
2. **Stages**, each shippable on its own:
   - nominal declension: a/ā/i/ī/u/ū/ṛ stems and the main consonant stems
     (-at/-ant, -in, -an, -as, -vas), all cases and numbers;
   - verbal forms: present system of the ten classes (via `mw_roots.tsv`),
     participles (-ta/-na, -tavat, -at/-ant, -māna), absolutives
     (-tvā/-ya), infinitive (-tum), common perfect/aorist/future patterns;
   - word-final sandhi (visarga, anusvara, -o/-aḥ, final consonants);
   - compound splitting (samāsa) last, as a separate, optional step.
3. **UX**: no exact hit → try the stemmer before suggestions; show
   "`gacCati` → `gam` (3. sg. pres. P.)"; `--stem` / `--no-stem` and a
   `"stem"` config key; `ds stem WORD` prints the analysis only.
4. **Measured, not guessed**: an evaluation set built from repository data
   (krm – Kṛdantarūpamālā lists derived forms per root; `v02/mw/mw_roots.tsv`;
   paradigm forms quoted in mw/pw entries), with precision/recall printed by a
   test and tracked in CHANGELOG. Unit tests per rule table.
5. **Code**: `Stemmer.cs` + rule tables as embedded resources (like
   `Abbreviations/`), pure functions over SLP1, no new dependency. Do not copy
   tables from licence-restricted external analysers.

## Fork and upstream sync

This repository (`fuszenecker/SanskritCslOrig`) is a fork of
`sanskrit-lexicon/csl-orig` and must stay mergeable with it:

- Keep **every** change of ours inside `tools/` and our own workflow file
  `.github/workflows/sanskrit-dictionaries.yml`. Never edit upstream files
  (root README/CHANGELOG/CLAUDE.md, other workflows, `scripts/`, `v02/`):
  that is the only place conflicts could come from.
- Merge PRs into `main` with a **merge commit** (release tags point at PR-branch
  commits, which must stay in `main`'s history).
- Update from upstream by merging, never by resetting:
  `git fetch upstream && git checkout main && git merge upstream/main && git push`
  (remote `upstream` = https://github.com/sanskrit-lexicon/csl-orig.git), or
  GitHub's *Sync fork → Update branch*. Never *Discard commits*.
- Inherited upstream workflows also run in the fork. On PRs only the read-only
  linters (F821, changelog lint) fire; `update-stardict` fires only when `v02/**`
  changes on `main`, so it never runs for `tools/` changes.

## Conventions

- Files are UTF-8 **without BOM** (`new UTF8Encoding(false)` when writing).
- `TreatWarningsAsErrors` is on; keep the build warning-free.
- Tests never touch the developer's real config/cache: `Env` clears every
  `DS_*`, `NO_COLOR` and `PAGER`, and points config/index into a temp dir.
- For a new dictionary quirk: extend `Dicts.cs` / `Renderer`, add a test with a
  small inline fixture, and re-run `RealDataTests`.
- Changing key derivation (`NormKey`/`LooseKey`, parsing) → bump
  `DictIndex.IndexVersion`. Changing user-visible behaviour → add a line under
  `Unreleased` in `CHANGELOG.md`.
