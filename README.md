# Beyond Good and Evil — a visual novel

A choice-based visual novel through the complete *Beyond Good and Evil*: the preface, all nine parts (296 numbered aphorisms, plus 65A, 73A and 237A) and the closing poem *From the Heights*.
Anton, the reader from the *Tractatus* visual novel, reads the book and comments on it.

![Choosing a thread after aphorism 1](docs/06_choice_aph1.png)

**Play:** download `BeyondGoodAndEvil.exe` from [itch.io](https://trnma.itch.io/beyond-good-and-evil-visual-novel) or the latest release (or build it, see below) and run it. It's a single file with nothing to install, and it runs on Windows 10/11 (needs .NET Framework 4.x, which is built into Windows). Windows SmartScreen may warn about an unsigned app: choose *More info → Run anyway*.

## How it plays

- **Threads, not a tree.** The aphorisms are numbered straight through, so the branching comes from their themes. Each aphorism is tagged with up to three threads (Masks, Truth, God, Morals, Free spirits, Will to power, Philosophers, Knowledge, Suffering and pity, Rank, Peoples, Woman). After reading one you can read on, follow a thread to its next unread aphorism anywhere in the book, or open the index.
- **The mask.** At 40 ("Everything that is profound loves the mask") you choose whether Anton reads the rest behind a mask. At 289 ("every word is also a mask") you can take it off.
- **The hailstorm.** Part IV is 125 short apophthegms. You keep the ones that strike you and let the rest pass, or step out of the storm into Part V.
- **The abyss.** At 146 something looks back.
- **The altitude.** The meter on the left climbs as you read, towards "6000 feet beyond man and time".
- **The heights.** After 296 you climb to the closing poem, where the poet waits on a mountain for his friends. The friends who come are the apophthegms you kept.
- **Music and sound.** Each part has its own loop: the Sphinx in E phrygian, a crooked music-box waltz for the masks, organ for the religious mood, rain and hail for Part IV, a march for the peoples, a lydian climb for the heights. There are sound effects for pages, parts, the mask, keeping, the abyss and the summit. Everything is synthesized in code when the game starts, so the .exe still ships no audio files. Set music and effects levels (Off / Quiet / Normal / Loud) in the menu. The speaker button in the top-right corner, or M, mutes everything.
- Progress saves automatically to `%APPDATA%\BeyondGoodEvilVN\save.txt`.

| Key | Action |
|---|---|
| Space / Enter / click | next text, or take the first choice |
| 1–4 | pick a choice |
| I | index of aphorisms |
| ← / Backspace | previous aphorism |
| H / right-click | hide the text box |
| M / speaker button | mute / unmute all sound |
| Esc | menu (text speed, music and sound levels, fullscreen, save & quit) |
| F11 | fullscreen |

![Keeping an apophthegm in Part IV](docs/12_interlude_choice.png)

## Building

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1            # compile dist\BeyondGoodAndEvil.exe
powershell -ExecutionPolicy Bypass -File build.ps1 -Convert   # also regenerate the text from the EPUB
dist\BeyondGoodAndEvil.exe --render shots                     # render test screenshots of key scenes to .\shots, and every music loop and sound effect to .\shots\audio
```

| Path | What it is |
|---|---|
| `source_text/pg4363.epub` | Project Gutenberg eBook #4363 |
| `tools/convert_bge.py` | turns the EPUB into `data/bge_en.txt` and tags each aphorism with its threads (no third-party packages) |
| `src/Book.cs` | loads the text, the parts, the threads and the poem |
| `src/TextLayout.cs` | word wrapping, italics, pagination, typewriter reveal (shared with the Tractatus game) |
| `src/Art.cs` | Anton and his mask, the eleven backgrounds, the abyss, the altitude meter (all drawn in code) |
| `src/Script.cs` | Anton's lines (original writing) |
| `src/Audio.cs` | the synthesizer, the eleven music loops, the sound effects, and a waveOut mixer (all generated in code) |
| `src/GameForm.cs` | game flow, threads, the mask, the hailstorm, the heights, saving, input |

## Text and rights

- The text is Helen Zimmern's 1906 English translation, from Project Gutenberg #4363. Zimmern died in 1934, so the translation is in the public domain in the US and in life+70 countries. *From the Heights* is L. A. Magnus's translation (he died in 1924), also public domain.
- This e-text prints the original italics in CAPITALS. The converter turns them back into italics. A capitalised word becomes lower case, keeps its capital at the start of a sentence, and stays capitalised for words the book always capitalises (German, Europe, God…). The words themselves are unchanged.
- The threads are assigned by keyword (see `THREADS` in the converter), so a few tags are rough.
- Parts VII and VIII contain Nietzsche's passages on women and on Jews. They are included unaltered, as is everything else, and Anton responds to them.
