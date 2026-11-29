DREAM DUNGEON — ORIGINAL SYNTHESIZED AUDIO PACK
================================================

Contents
- SFX/: 30 short sound effects for UI, building, combat, rewards and shop.
- Music/: 5 original synthesized background music loops/themes.
- Ambience/: 4 atmospheric loops.

Format
- WAV, PCM 16-bit, 44.1 kHz.
- SFX and ambience are mono; music is stereo.
- All audio in this pack was procedurally synthesized for this project.

Suggested Unity import settings
- SFX: Load Type = Decompress On Load; Compression = PCM or ADPCM; Force To Mono = enabled.
- Music: Load Type = Streaming; Compression = Vorbis; Loop = enabled for menu/builder/battle tracks.
- Ambience: Load Type = Streaming or Compressed In Memory; Loop = enabled.
- Tune volume in AudioMixer; do not normalize every clip to maximum in-game volume.

Suggested routing
- UI_* -> UI mixer group
- Build_* -> SFX mixer group
- Combat_*, Monster_*, Trap_*, Core_*, Wave_*, Victory, Defeat -> SFX / Combat groups
- Currency_*, Shop_*, Quest_* -> UI / Rewards group
- BGM_* -> Music group
- Ambience_* -> Ambience group

Notes
- These are starter assets made from synthesized tones/noise, not recordings or orchestral performances.
- Review them in Unity and adjust volume, pitch, and mixer routing to fit your game.
