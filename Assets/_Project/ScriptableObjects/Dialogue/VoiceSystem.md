# Procedural mumble voices

Dialogue speaks with synthesized vowel formants. No recorded audio, no external packs.
Each character owns one `CharacterVoiceProfileSO`; the speaker registry maps display names
to profiles so a character sounds the same in every dialogue set.

## Where things live

| Asset | Purpose |
|---|---|
| `ScriptableObjects/Voices/Voice_*.asset` | Per-character tuning |
| `ScriptableObjects/Voices/SpeakerVoiceRegistry.asset` | Speaker name → voice |
| `MainScene/GameManagers/MumbleVoice` | Synthesizer + dialogue controller |
| `MainScene/UIRoot/MumbleTestRoot` | Runtime test panel (`F2` toggle) |
| `MainScene/UIRoot/DialogueRoot` | Story overlay, wired to the voice track |

Story lines speak automatically: `DialogueView.PlayLine` calls `MumbleDialogueController.Prepare`,
then fires `SpeakStep` as each character is revealed. The overlay keeps owning its own
typewriter, continue hint and Easy Text Effects links.

Rebuild with `StudioClock > Build Mumble Voice System`. Existing presets are never overwritten,
so hand tuning survives a re-run.

## Add a character

1. Duplicate an existing `Voice_*.asset` (Ctrl+D) and rename it.
2. Set `Character Id`, `Character Name`, and optionally `Portrait`.
3. Tune the voice:
   - `Base Pitch Hz` — 95 deep, 140 male, 210 female, 280 child.
   - `Formant Scale` — 0.85 giant, 1.0 adult male, 1.18 female, 1.35 child. Shifts all formants
     without straining pitch.
   - `Breathiness` — noise blend; higher reads older or quieter.
   - `Pitch Jitter` — per-syllable imperfection; keeps speech from sounding robotic.
   - `Mouth Openness` — low = muttering, high = projected.
   - `Wobble Rate/Depth` — steady elderly tremolo.
   - `Speaking Speed Multiplier` — scales the typewriter cadence.
4. Open `SpeakerVoiceRegistry.asset` and add the profile to `Profiles`.
5. In dialogue, the line's `Speaker` string must match `Character Name` exactly (case-insensitive).

## Vowel overrides and inline SFX

`Vowel Overrides` replaces the shared F1/F2/F3 table for one vowel of this character.
`Inline Sfx` maps a token such as `{purr}` to an `AudioClip`; write the token in dialogue text and
it plays at that character position and is not displayed.

## Prosody rules (automatic)

- One syllable per vowel-cluster start; consonants are silent.
- Reveal cadence is `DialogueProsodyParser.BaseCharacterDelaySeconds` (0.025 s), fast enough
  that 0.2 s syllables overlap into a continuous mumble instead of stuttering gaps.
- Pitch drifts down across a phrase and resets after `,`.
- `?` lifts the last syllable; `!` raises the opening pitch and volume.
- `...` softens and slows the following phrase.
- ALL CAPS words shout slightly louder and higher.
- Same sentence always yields the same melody, so voices stay consistent.

## Verify

- `StudioClock > Build Mumble Voice System` — compiles and wires the scene.
- Select a voice asset → `Test Voice Sample`, or use its context menu, without entering Play mode.
- Play `MainScene` → `VOICE` button top-right.
