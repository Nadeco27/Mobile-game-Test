# Dialogue text effects

Selective character animation uses [Easy Text Effects](https://github.com/LeiQiaoZhi/Easy-Text-Effects-for-Unity)
tag effects on the dialogue body text. Only the words inside a tag animate; the rest of the line stays static.

## Tag syntax

```text
Elias Vane: The clock is <link=wave>still ticking</link>, even now.
```

Multiple effects on the same span:

```text
<link=wave+title>the old workshop</link>
```

Tags can be used in the `Text` field of any `DialogueSequenceSO` asset under `Assets/_Project/ScriptableObjects/Dialogue`.

## Available tags

| Tag | Effect |
|---|---|
| `wave` | gentle vertical wave |
| `bounce` | bouncing characters |
| `shake` | shaky emphasis |
| `wiggle` | small irregular wobble |
| `size` | pulsing scale |
| `rotate` | full rotation loop |
| `pendulum` | swinging rotation |
| `title` | animated colour gradient |

The list lives on the `TextEffect` component on `DialogueRoot/DialoguePanel/BodyText` in `MainScene`.

## Changing the tag list

1. Select `DialogueRoot/DialoguePanel/BodyText` in the scene.
2. Open the `Text Effect` component.
3. Add or remove rows in `Tag Effects`, then drag an effect asset from
   `Assets/Samples/Easy Text Effects/Effects`.
4. The asset's `Effect Tag` field is the name used inside `<link=...>`.

Re-running `StudioClock > Build Dialogue System` re-applies the default eight tags and wipes manual
component edits. To keep custom tags, edit the scene after the last rebuild, or change
`TagEffects` in `Assets/_Project/Editor/DialogueTextEffectsSetup.cs`.

## How it works with the typewriter

`DialogueView` reveals characters with TMP `maxVisibleCharacters`. The `TextEffect` component only
animates characters that are currently visible, so effects follow the letter-by-letter reveal and keep
looping while the line is on screen. `DialogueView` calls `TextEffect.Refresh()` when a new line starts
so link tags are re-parsed, and the effect starts are aligned with the first character.
