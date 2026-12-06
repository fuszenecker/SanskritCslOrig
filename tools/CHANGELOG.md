# Changelog — SanskritDictionaries (`ds`)

All notable changes to the `ds` tool are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses
[Semantic Versioning](https://semver.org/).

**Release notes come from this file.** For a release, move the `Unreleased`
items into `## [x.y.z] — YYYY-MM-DD`, commit, and push the tag
`sanskrit-dictionaries-vx.y.z`. The release workflow publishes that section as
the GitHub release notes and refuses to release a version without one.

## [Unreleased]

## [1.0.0] — 2026-12-06

First release of **SanskritDictionaries**, an offline command-line lookup in the
Cologne Digital Sanskrit Dictionaries, installed as the `ds` command.

### Highlights

- **45 dictionaries offline**: Monier-Williams (1899, 1872), Apte (1890),
  Böhtlingk (PW, PWG), Cappeller, Macdonell, Benfey, Wilson, Śabdakalpadruma,
  Vācaspatya, Edgerton's BHS, Grassmann, the English-Sanskrit dictionaries,
  the koshas and the indexes, read straight from the csl-orig `v02` sources.
- **Any transliteration in and out**: SLP1, Harvard-Kyoto, ITRANS, IAST and
  Devanagari. Devanagari and IAST queries are recognised automatically.
- **Abbreviations explained** with `-x/--expand` (`ind.p. ⟨indeclinable
  participle⟩`, `MBh. ⟨Mahābhārata⟩`), using the Cologne tooltip tables;
  `ds abbr DICT [ABBR…]` looks them up directly.
- **Forgiving search**: anusvara/nasal and final-visarga variants match each
  other, `*`/`?`/`[..]` wildcards list headwords, and a miss prints "Did you
  mean" suggestions (`krtva` → `kṛtvā`).
- **Installers** for Debian/Ubuntu (`.deb`), Fedora/RHEL/openSUSE (`.rpm`),
  both x86_64 and arm64, and Windows x64 (NSIS). No .NET runtime needed.

### Added

- Commands: `search` (default), `index`, `dicts`, `abbr`, `config`, `translit`.
- Options: `-i/--input`, `-o/--output`, `-d/--dict`, `-x/--expand`,
  `-e/--exact`, `-l/--list`, `-n/--suggestions`, `--no-color`, `--color`,
  `--no-pager`, `--data-dir`, `--index`.
- Coloured output tuned for dark terminals, on by default; `--no-color` and
  `NO_COLOR` for scripts and AI agents. Long output is paged with `less`.
- Readable rendering of the Cologne markup: inline corrections applied,
  metadata hidden, print line breaks and hyphenated words re-joined, alternate
  headwords (`{{Lbody=…}}`) resolved to their text.
- Unambiguous romanised output: hiatus is marked (`kuberaüpādhyāya` in IAST,
  `kubera_upAdhyAya` in HK/ITRANS), so any output can be pasted back as a query.
- SQLite headword index (`~/.cache/ds/index.sqlite`), built on first use and
  refreshed per dictionary when its source file changes.
- JSON configuration (`~/.config/ds/config.json`, `ds config --init`) with
  `DS_*` environment overrides.
- `install.sh` for installing from a source checkout (`~/.local/bin/ds`).

### Packaging and licences

- The packages bundle the dictionary sources together with each dictionary's
  licence header and the licence survey.
- **Not bundled**: `ap` (Apte 1957–59; "all rights reserved", no reproduction
  without permission) and `fri` (no licence metadata). Both remain searchable
  from a csl-orig checkout via `data_dir`.
- Every release carries `SHA256SUMS` for all files.

### Quality

- 120+ automated tests: transliteration, rendering, index, abbreviations,
  configuration and end-to-end CLI runs. On the real data they check a lossless
  transliteration round trip of all 377 539 headwords in every scheme, that all
  ≈1.5 million entries render without leftover markup, and that every alternate
  headword target exists.
- Every package is installed and smoke-tested in CI: the `.deb` on Ubuntu, the
  `.rpm` in Fedora, and the Windows installer silently on Windows (including
  uninstall).
