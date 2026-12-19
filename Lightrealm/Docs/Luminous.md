# Luminous

Luminous is the scripting language of Realmwalker realms. It looks like C#. You write it in the Realm Creator's
**Scripts** tab, which lists every script in the realm, checks it as you type and has every function one click away.

```csharp
// a healing potion that only works at night
int hour = flag("hour");   // (a flag you set yourself; null counts as 0)
if (alive(actor) && hour > 20)
{
    heal(actor, 30);
    say(name(actor) + " feels the moonlight in the draught.");
}
else
{
    say("Nothing happens. Maybe after dark.");
    return false;   // (a use script returning false keeps the item)
}
```

## Where scripts run

A script belongs to something in the realm and runs at a moment (its **hook**). Each hook gives it a few variables.

| Hook | When | Variables |
|---|---|---|
| `enter` | someone enters a location or structure | `self`, `actor` |
| `talk` | someone talks to a person | `self`, `actor` |
| `turn` | every 10 cycles, for a Scripted person nearby | `self`, `actor` |
| `death` | a person dies | `self`, `actor` |
| `use` | an item is used (used up unless the script returns `false`) | `self`, `actor`, `target` |
| `throw` | an item is thrown | `self`, `actor`, `target` |
| `start` / `complete` | a quest starts / is completed | `actor` |
| reply *condition* | whether a dialogue reply is offered (one expression, no effects) | `self`, `actor` |
| reply *effect* | when a dialogue reply is chosen | `self`, `actor` |

`self` is what the script is on, `actor` is who did it, `target` is what an item was used on or thrown at.

## The language

- **Values:** whole numbers, text (`"..."`), `true` / `false`, `null`, and entities (people, items, places).
- **Variables:** `var x = 1;` or with a type: `int`, `string`, `bool`, `entity`. The type is a reading aid; a typed
  variable with no value starts at `0`, `""`, `false` or `null`.
- **Operators:** `+ - * / %`, `== != < <= > >=`, `&& || !`, `x ? a : b`, `= += -= *= /= %=`, `++ --`.
  `+` joins text.
- **Control:** `if (...) { } else if (...) { } else { }`, `while (...) { }`, `for (int i = 0; i < n; i++) { }`,
  `foreach (var i in 0..n) { }` (0 up to n - 1), `break`, `continue`, `return`. Braces are optional around a
  single statement.
- **Your own functions,** written at the top level of a script and callable anywhere in it (also before they're
  written). Recursion is allowed.

  ```csharp
  int square(int n) { return n * n; }
  void warn(entity who) { say(name(who) + " should be careful."); }
  ```
  Functions see their own parameters and variables, and the script's top-level variables.
- **Comments:** `// to the end of the line` and `/* across lines */`.
- Semicolons are optional at the end of a line.

The first Luminous syntax (`let`, `and` / `or` / `not`, `for i in 0..n`) still works.

## Functions

**Maths and text:** `min(a, b)`, `max(a, b)`, `abs(n)`, `len(text)`, `str(v)`, `random(a, b)` (the world's seeded dice).

**Looking things up:** `entity("id")` (what the realm placed with that ID), `name(e)`, `energy(e)`, `maxenergy(e)`,
`level(e)`, `alive(e)`, `conscious(e)`, `inparty(e)`, `has(e, "type")`, `count(e, "type")`, `flag("name")`,
`quest("id")` (`"inactive"`, `"active"`, `"complete"`), `location(e)` (its location's ID).

**Reading anything in the realm:**

| Function | Gives |
|---|---|
| `type(e)` | `"person"`, `"item"`, `"location"`, `"structure"`, `"district"`, or `""` if it's gone |
| `get(e, "field")` | one of its fields; `fields(e)` lists them |
| `find("name")` | the person, item or place with that name |
| `place(e)` | the location it's in |
| `locations()`, `locationat(i)` | how many locations there are; the i-th |
| `people(place)`, `person(place, i)` | how many people are in a location or structure; the i-th |
| `items(place)`, `item(place, i)` | how many items are in a location or structure, or carried by a person; the i-th |

Lists count from 0 and are in a fixed order, so every player's game sees the same thing.

**Fields:** people: `name`, `energy`, `hostile`, `role`, `pain`, `bleeding`, `unconscious` can be changed;
`maxenergy`, `level`, `alive`, `conscious`, `race`, `sex`, `age`, `held`, `location`, `structure` can be read.
Items: `name`, `weight`, `integrity`, `dye`, `description` can be changed; `type`, `holder`, `location` read.
Locations: `name`, `wealth` change; `type`, `population` read. Structures and districts: `name`.

**Effects:** `say(text)`, `setflag("name", value)`, `heal(e, n)`, `hurt(e, n)`, `bleed(e, n)`, `pain(e, n)`,
`knockout(e, cycles)`, `hold(e, cycles)`, `give(e, "type" [, "material"])`, `take(e, "type")`, `attack(a, t)`,
`hostile(e)`, `calm(e)`, `learnspell(e, "spell")`, `startquest("id")`, `completequest("id")`, `dialogue(e, "id")`.

**Creating, changing, removing:**

| Function | Does |
|---|---|
| `spawn("race", place [, "role" [, level]])` | a new person in a location or structure; gives them back |
| `create("type", where [, "material"])` | a new item, carried by a person or lying in a location or structure |
| `set(e, "field", value)` | changes a field (see Fields) |
| `move(e, where)` | an item to a person or place; a person who isn't on screen to another location |
| `destroy(e)` | an item is gone; a person (not in the party) vanishes |

```csharp
// a merchant restocks every time the party comes in
var shop = entity("market");
if (items(shop) < 5)
    for (int i = 0; i < 3; i++) create("vial", shop, "glass");
```

## Limits

Scripts are sandboxed: they can only use the functions above, and they stop if they go over a limit (what they
did up to then stands). There is no clock and no outside input, and `random` uses the world's dice, so every
player's copy of the game runs every script the same way.

| Limit | |
|---|---|
| Steps per run | 250,000 |
| Calls inside calls | 64 |
| Variables (per script, and per function) | 1,024 |
| Stack | 512 |
| Effects per run | 512 |
| Text length | 10,000 characters |
| Script length | 200,000 characters |

## Checking

The Scripts tab, Validate, the upload and the server all check every script: it must compile, use only things in
the realm (`entity("id")`), stay within the limits, and do the same thing twice from the same seed. A quest's
`flag` objective needs some script to set that flag.

## Editor keys

The Scripts tab's editor uses Visual Studio's keys: arrows, Home / End, Ctrl+Home / End, Ctrl+Left / Right,
PageUp / Down (Shift selects); mouse click, drag, Shift+click, wheel; Ctrl+A, Ctrl+C / X / V, Ctrl+Z, Ctrl+Y /
Ctrl+Shift+Z; Tab / Shift+Tab (also Ctrl+] / Ctrl+[) indent and outdent; Enter keeps the indent; brackets and
quotes close themselves; Ctrl+/ comments lines; Ctrl+D duplicates; Ctrl+Shift+K or Ctrl+L deletes a line;
Alt+Up / Down moves lines; Ctrl+Backspace / Delete deletes a word; Escape leaves the editor.
