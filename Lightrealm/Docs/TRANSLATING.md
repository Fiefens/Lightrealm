# Translating / editing Lightrealm's text

All player-facing text lives in `Content/lang/<Language>.xlsx`. The file name is the language name
(`English.xlsx`, `Spanish.xlsx`, `Portuguese (Brazil).xlsx`: letters, spaces, `()` and `-` only).

## The files

Every file has one sheet with three columns:

| ID | Text | Context |
|---|---|---|
| `game1.you_hit_for` | `You hit {target} for {damage}.` | Where it shows, and what each `{...}` is |

- **English.xlsx** holds every ID. Edit its Text to change the game's English. Context is yours: notes for translators.
- **Other languages** hold only their own translations: ID + translated text + the translator's own notes. They
  never contain an English copy. A blank Text (or a missing ID) shows the English text for that line.
- Rows are matched by **ID**, so you can sort, filter and reorder freely. Don't change IDs.
- `language.native` is the language's name in itself (`Español`), shown in the language list.

## Text syntax

- `{name}` - filled in by the game. A translation must use **exactly the same** `{...}` names as English, in any
  order. If it doesn't, the game uses English for that line and logs it.
- Choice rows: when a line's wording depends on a value, the choices are rows of their own right below it, named
  `<line ID>.<placeholder>.<case>`. Example: `drift.synopsis.band` is `{faction} is {organized} band...`, and
  `drift.synopsis.band.organized.yes` = `an organized`, `drift.synopsis.band.organized.other` = `a loose`. The game
  picks the row for the value (`other` when no row matches, nothing when there's no `other` row; `none` when the value
  is empty). Inside a choice row, its own `{organized}` is the raw value.
- Plurals are choice rows too: `{n} {blocks}` with `....blocks.one` = `block` and `....blocks.other` = `blocks`;
  picked by the number just before the word.
- Pronouns: `{they}` `{them}` `{their}` `{themselves}` `{they're}` `{they've}` (and `{take}`, `{think}`, `{parent}`,
  `{spouse}`, `{sibling}`) come from the `gender.<word>.female/male/other` rows at the end of the file, picked by the
  person's sex. A capital (`{They}`) gives a capital. `{watcher.them}` is the pronoun for `{watcher}`.
- `\{`, `\}`, `\\` - literal braces / backslash.
- Words in `[BRACKETS]` (`[DISTRICTNAME]`, `[CLR]`) are filled in by the game: keep them as they are.
- Lower-case style tags (`[gold]...[/]`, `[wave]...[/]`, `[red][shake]...[/][/]`) colour or animate the words between
  them (UI/RichText.cs). Move them to the matching words of your translation, or drop them; an unclosed tag runs to the
  end of the line. Used sparingly on purpose: names, places, a few dramatic words. They show on the exposition
  screens, the travel map text and centered screen messages (death, collapse); the observations log strips them.
- Line breaks inside a cell (Alt+Enter) are line breaks in the game. Leading/trailing spaces matter.
- A second-person log line (`You hit ...`) seen by another player in multiplayer uses the row `<id>.3p` if your
  file has one (with `{actor}` for the character's name), otherwise `Name: <your text>`.

## In the game

The globe button on the title screen opens the language list (each language's coverage is shown). Picking one
applies it at once and is saved. **Reload files** re-reads the files, so you can edit in Excel (even with the file
open) and look again without restarting. Problems (bad placeholders, unknown IDs) are listed in
`Documents/.LightrealmData/lang-scan.log`.

The game reads the files next to the executable (`bin/.../Content/lang`); a build copies them from `Content/lang`.
English is also built into the game, so it still runs if English.xlsx is missing or broken.

## Tool (`Tools/LocTool`)

Run from the project folder: `dotnet run --project Tools/LocTool -- <command>` (close the file in Excel first when
the command writes it).

| Command | Does |
|---|---|
| `new Spanish` | Creates `Spanish.xlsx` with every ID and empty Text |
| `sync` | Adds IDs that are new in English to every other language (blank), reports ones English dropped |
| `check` | Validates every file and every ID the code uses; prints coverage |
| `add ID "Text" ["Context"]` | Adds/changes one English row |
| `pseudo [path]` | Writes `Pseudo.xlsx` (`[!tExt ~~~!]`, 30% longer). Text still plain in game wasn't extracted; overflow shows. Don't ship it. `LIGHTREALM_LANG=Pseudo` forces it |
| `extract [--dry] [--extra DIR]` | For programmers: moves new display text in the C# into English.xlsx and rewrites the code (see below) |
| `dump Spanish` | Prints a file as tab-separated text (for reviewing changes; xlsx diffs badly) |

Note: the tool rewrites the whole file (cell text is kept; your own Excel formatting such as colours isn't).

## For programmers

- Show text with `Loc.T("id", ("name", value), ...)` (a string, current language). Log lines and messages take
  `Loc.S(...)` (a `LocString`): `TextStorage.Data` / `Message.MessageContent` keep **English** for logic, saves and
  multiplayer; `TextStorage.Display` / `Message.ContentShown` render the selected language. Never compare translated text.
- Button `Text` stays the code's key (`Loc.EnLabel("id")`, English from the file); the label shown is its translation, or set with `LocId` / `LabelFn`.
- Text tables (dictionaries/lists of text) stay in code; the places that show them call `Loc.Label(...)`.
- New text: write it as before and run `extract` (it finds text by following where values go: DrawString,
  MeasureString, log/message funnels; text that is compared or switched on is left alone). It writes
  `Tools/LocTool/report/extract-report.txt` with what it could not convert. Generated names and procgen data
  (`Content/data/*.txt`) are never extracted.
- **Two kinds of rows.** Most rows are whole lines the code asks for by ID (`Loc.T`/`Loc.S`). The rest is text the
  code builds and keeps (world history, item names and descriptions, lines made from pieces): the code reads those
  as English with `Loc.En("id", ("name", value), ...)`, so English.xlsx is the only place the English lives.
  Everything drawn goes through `Loc.Show`, which swaps those English pieces for the current language. So editing any
  row changes the game, but a piece is matched inside other text: keep it a phrase that reads on its own. Slots the
  code fills in afterwards (`/m` = a material, `^p` = a person, `{T}`, `[ITEM]`) must stay in the text.
- **Words the code also uses as keys** (item, material and body-part names, `case` labels, words from
  `Content/data`) stay as literals in code; `Localization/LocSource.g.cs` maps them to their rows (IDs `term.*` and
  a few others) so they still translate on screen. Editing such a row changes how it reads, never the key.
- **Not in the files on purpose:** the typed-command grammar ("ask ~ about ~", the suggestions shown while typing a
  command): the command parser only understands English, so those stay in code. Also debug/test/profiler text,
  file paths, procedural-generation data (`Content/data/*.txt`) and low-level error messages.
- Grammar helpers (Humanizer plurals, "a/an") still produce English for pieces they build. Fonts are ASCII-only for now.
- `LocTool prune` removes catalogue rows the current rules no longer want (run after changing the extractor's rules).
