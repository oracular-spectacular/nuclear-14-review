# Accent database

One rule table per accent. The game files are built from here; never edit them by hand.

- `accents.json`: the registry. Each accent names its rules table, tier set, locale key and output files.
- `rules/*.tsv`: the rules, in the order the game applies them. Columns: `status`, `tier`, `source`, `result`, `note`.
  - `on`: built into the accent.
  - `dial`: kept, but off. Set it to `on` to try it.
  - `shadowed`: an earlier rule already covers this source, so it could never fire.
- `build_accents.py`: writes `Resources/Prototypes/_Misfits/Accents/*.yml` and `Resources/Locale/en-US/_Misfits/accent/*.ftl`.

## Change an accent

1. Edit the TSV row (or add one).
2. Run `python3 Tools/_Misfits/accents/build_accents.py`.
3. Commit the TSV and the rebuilt files together.

## Rules the game imposes (`ReplacementAccentSystem`, matched exactly by `WordListAccentSystem`)

- A source is matched as a whole word, ignoring case. It goes into a regex unescaped: letters, digits, spaces, `'` and `-` only.
- Each match is masked, so later rules cannot touch it. A multi-word rule (or hyphenated one) must come before the single words it contains, or it never fires.
- Capitals follow the speaker: `The` becomes `De`, `THE` becomes `DE`.

## Adding an accent

Add an entry to `accents.json` and its TSV, rebuild, then add a trait with a `WordListAccent` component (same as `ReplacementAccent`, fast with thousands of rules) to `Resources/Prototypes/_Misfits/Traits/speech.yml`, the `N14SpeechAccents` group, and `traits.ftl`.
