# SanskritDictionaries — offline lookup in the Cologne Sanskrit dictionaries

A command-line tool for searching the 45 dictionaries of the
[Cologne Digital Sanskrit Dictionaries](https://www.sanskrit-lexicon.uni-koeln.de/)
completely offline, straight from the canonical sources of this repository
(`../v02/<dict>/<dict>.txt`). The executable is called `SanskritDictionaries`;
the installers expose it as the **`ds`** command.

```
$ ds kRtvA -d mw -x
mw · Monier-Williams Sanskrit-English Dictionary (1899)
───────────────────────────────────────────────────────
  kṛtvā  [L54676, p. 304,1]
    kṛtvā ind.p. ⟨indeclinable participle⟩ having done See s.v. ⟨sub voce, i.e. the word in the
    Sanskrit order⟩ √ 1. kṛ.
```

## Installation

### Packages (recommended)

Every release on GitHub carries ready-made installers. The dictionary data is
bundled, so nothing else is needed:

| System | File | Install |
|---|---|---|
| Debian, Ubuntu | `sanskrit-dictionaries_<ver>_amd64.deb` / `_arm64.deb` | `sudo apt install ./sanskrit-dictionaries_*.deb` |
| Fedora, RHEL, openSUSE | `sanskrit-dictionaries-<ver>-1.x86_64.rpm` / `.aarch64.rpm` | `sudo dnf install ./sanskrit-dictionaries-*.rpm` |
| Windows 10/11 x64 | `SanskritDictionaries-<ver>-win-x64-setup.exe` | run it (silent: `/S`) |

The Linux packages install the binary to `/usr/lib/sanskrit-dictionaries/`, the
data to `/usr/share/sanskrit-dictionaries/v02/`, and the `/usr/bin/ds` symlink.
The Windows installer installs to `C:\Program Files\SanskritDictionaries\`
(with `v02\` inside), adds that folder to the system `PATH`, and provides `ds`
through a `ds.cmd` shim. A new console is needed after installing.

**Bundled data and licences.** Each dictionary keeps its own licence (in its
`<code>header.xml`, installed next to the data; summary in `LICENSE_SURVEY.md`).
Two dictionaries are **not** bundled: `ap` (Apte 1957–59, "all rights reserved")
and `fri` (no licence metadata). See [packaging/bundle-exclude.txt](packaging/bundle-exclude.txt).

### From the source tree

Requirement: **.NET SDK 10**.

```sh
cd tools
./install.sh                 # → ~/.local/share/SanskritDictionaries + ~/.local/bin/ds symlink
PREFIX=/opt/sd ./install.sh  # somewhere else
./install.sh --uninstall     # removes the binary and the symlink (config and index stay)
```

`install.sh` publishes the app, creates the `ds` symlink and, if there is no
config yet, writes one with `data_dir` pointing at this repository's `v02`.
To run it without installing at all:

```sh
dotnet run --project SanskritDictionaries -- kRtvA
```

On the first search the index is built automatically (≈1 minute, ≈260 MB;
`~/.cache/ds/index.sqlite`, on Windows `%LOCALAPPDATA%\ds\index.sqlite`).

## Usage

```
ds [search] WORD... [options]   headword lookup (search is the default command)
ds index [--rebuild]            build / refresh the index
ds dicts                        list the dictionaries (* = searched by default)
ds abbr DICT [ABBR...]          explain abbreviations / literary sources of a dictionary
ds config [--init]              show the effective configuration / write a template
ds translit TEXT... -i X -o Y   transliterate text between schemes
```

| Option | Meaning |
|---|---|
| `-i, --input SCHEME` | scheme of the query: `slp1` `hk` `itrans` `iast` `deva` |
| `-o, --output SCHEME` | scheme for printed Sanskrit: `slp1` `hk` `itrans` `iast` `deva` |
| `-d, --dict CODES` | dictionaries, comma separated (repeatable), or `all` |
| `-x, --expand` | explain abbreviations: `m. ⟨masculine gender⟩`, `MBh. ⟨Mahābhārata⟩` |
| `-e, --exact` | exact headword match (no anusvara/visarga normalisation) |
| `-l, --list` | list only the matching headwords and their dictionaries |
| `-n, --suggestions N` | number of "Did you mean" suggestions |
| `--no-color` | plain text output (for scripts / AI agents); `NO_COLOR=1` does the same |
| `--color WHEN` | `always` (default) / `auto` (only on a terminal) / `never` |
| `--no-pager` | do not page through `less` |
| `--data-dir DIR`, `--index FILE` | data directory / index file |

### Examples

```sh
ds kRtvA                      # HK input (default), IAST output (default)
ds kftvA -i slp1 -o deva      # SLP1 in, Devanagari out
ds kRRitvA -i itrans -o hk
ds कृत्वा                      # Devanagari and IAST queries are auto-detected
ds 'kRt*' -d mw               # wildcards (* ? [..]) → headword list
ds -l dharma                  # which dictionary has which form
ds able -d ae,mwe             # English-Sanskrit dictionaries: English headword
ds kRSNa -d mw -x             # with abbreviations and sources explained
ds abbr pw "N. pr." MBh.      # look up abbreviations directly
ds krtva                      # no exact match → suggestions:
#   ds: no entry for 'krtva' (hk → SLP1 'krtva')
#   Did you mean:
#     kṛtvā    mw wil shs mw72 bhs vcp
#     ...
ds dharma --no-color | grep -c .   # for scripts
```

Exit codes: `0` found, `1` not found (suggestions printed if any), `2` usage/config error.

### Output

Colour is **on by default** and tuned for a dark terminal background: headwords
orange, Sanskrit gold, grammatical categories green, literary sources teal,
abbreviations grey, expansions italic teal. `--no-color` / `NO_COLOR` give plain
text. Long output is paged through `less -R` on a terminal.

Romanised output is always unambiguous, so it can be pasted back as a query:
where two letters would merge on reading (a+u in *kubera-upādhyāya*, ITRANS a+a),
IAST marks the hiatus with a diaeresis (`kuberaüpādhyāya`, as in *praüga*) and
HK/ITRANS insert `_` (`kubera_upAdhyAya`).

### Matching

1. **Normalised match** (default): `akampana` also finds `akaMpana` (ap90),
   and `deva` also finds `devaH` (Śabdakalpadruma-style nominative headwords).
   `--exact` turns this off.
2. **Wildcards**: `*`, `?`, `[..]` (SQLite GLOB, case sensitive, on SLP1 keys).
3. **Suggestions** when nothing matches: headwords whose "phonetic skeleton"
   (ignoring vowel length, aspiration, retroflexion, sibilant and nasal
   distinctions) is identical or within a small edit distance, counting a swap
   of two adjacent letters as one edit (`krtva` → `kṛtvā`, `abel` → `able`).

### Abbreviations (`-x`, `ds abbr`)

The tables are the ones behind the tooltips of the Cologne web display (from
[csl-pywork](https://github.com/sanskrit-lexicon/csl-pywork)), compiled into the
binary. Available for: ae, ap90, ben, bhs, bur, cae, gra, lan, md, mw, pw,
pwg, pwkvn, stc (abbreviations) and ae, ap90, ben, bhs, gra, mw, sch
(literary sources). The `ap` tables are left out for the same licence reason
as its data. Inline expansions in the data (`<ab n="…">`) are used for
every dictionary.

## Configuration

`~/.config/ds/config.json` (Windows: `%APPDATA%\ds\config.json`);
`ds config --init` writes a commented template (comments and trailing commas
are allowed). Precedence: built-in default < config file < `DS_<KEY>`
environment variable < command-line option.

```jsonc
{
  "input": "hk",            // slp1 | hk | itrans | iast | deva
  "output": "iast",
  "dicts": "all",           // or ["mw", "ap90", "pw"] – this is also the display order
  "data_dir": "/path/to/csl-orig/v02",
  "index": "~/.cache/ds/index.sqlite",
  "auto_index": true,       // re-index a dictionary automatically when its file changed
  "color": "always",        // always | auto | never
  "pager": "auto",          // auto ($PAGER or less -RFX) | never | command
  "width": 0,               // 0 = terminal width (max 100)
  "suggestions": 10,
  "limit": 200,             // max headwords listed for a wildcard query
  "expand": false           // always behave as if -x was given
}
```

Environment variables: `DS_INPUT=slp1`, `DS_DICTS=mw,ap90`, `DS_EXPAND=true`,
`DS_CONFIG=/other/config.json`, `NO_COLOR=1`, `XDG_CONFIG_HOME`, `XDG_CACHE_HOME`.

Without `data_dir` the tool looks for a `v02/` folder above its own location and
above the current directory, then in `/usr/share/sanskrit-dictionaries/v02`.

## Known limitations

- Only text stored in SLP1 is transliterated (`{#…#}`, `<s>…</s>`, and the
  whole body of the native Sanskrit lexicons). Text that the source already
  stores in IAST (e.g. bhs, sch, ieg, `<s1>` in mw) is shown as is.
- Accent marks (`/ \ ^`) are dropped from the output.
- Kosha records (abch, acph, acsj, nmmb) are headed by their first synonym,
  even if you searched for another word of the synonym group.
- Windows has no `less`; long output is printed without paging there.

## Roadmap

- **Stemmer** (next): look up inflected forms – `gacCati` → `gam`,
  `devAya` → `deva`, `kftvA` → `kf` – by stripping declension/conjugation
  endings and accepting only stems that are real headwords. Plan in
  [CLAUDE.md](CLAUDE.md#roadmap-stemmer-next-milestone).

## Development

```sh
dotnet build SanskritDictionaries.slnx
dotnet test  SanskritDictionaries.slnx                                  # unit + end-to-end
dotnet test  SanskritDictionaries.slnx --filter TestCategory=RealData   # only the ../v02 checks
```

Packages are built by [.github/workflows/sanskrit-dictionaries.yml](../.github/workflows/sanskrit-dictionaries.yml);
locally with the scripts in [packaging/](packaging/) (`build-deb.sh`,
`build-rpm.sh`, `build-nsis.sh`). The release process and the technical
decisions are in [CLAUDE.md](CLAUDE.md); changes in [CHANGELOG.md](CHANGELOG.md).
