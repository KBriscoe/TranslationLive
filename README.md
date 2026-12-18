# TranslationLive

Listens to a live stream, a video or anything else playing on a Linux desktop and shows what's said in
English, about a second after each phrase ends. Speech recognition runs on the CPU and translation on a local
model, so nothing leaves the machine.

```
[1] App: Spotify
[2] App: Firefox (a live stream - Twitch)
> listen 2
00:00:55  想明白的话，记得晚上给他打电话。
00:00:55  If you figure it out, remember to call him tonight.  (0.6 s)
```

## Using it

1. Start the translation model: KoboldCpp on port 5001, or any server with an OpenAI-style chat API.
2. `dotnet run --project src/TranslationLive`

| Command | |
|---|---|
| `list` | what can be listened to: one app, everything an output plays, or a microphone |
| `listen <number>` | start translating it, or switch to it while listening to something else |
| `stop` | stop listening |
| `language <name>` | what's spoken, like `Spanish`; `Auto` guesses again for every phrase, so set it when you know it |
| `profile <name>` | use the names and notes of a channel, show or game; `profile none` for none |
| `switch <name>` | translator: `Local`, `DeepL` or `Google` |
| `quit` | |

Only that one is heard: music, calls and other browser tabs are left out. An app is in the list while it has
sound open, so start the video first. The list keeps itself up to date while nothing is being translated, and
numbers only start over when you type `list` or `stop`. When its stream ends and it opens a new one (the next video), that one is
followed, but never another tab that was already playing.

To translate a recording instead: `translation-live video.mp4 --language Spanish --profile my-show`
(`--no-translate` shows only the original).

### Profiles

`profiles/<name>.json` in the data folder. Names matter most: the recognizer listens for them, and the
translator spells them the same way every time. Keep it to about 30. `language` is optional.

```json
{
  "language": "Chinese",
  "title": "My Show, a Chinese dating show",
  "names": { "林与": "Lin Yu", "王雨晴": "Wang Yuqing" },
  "notes": "Lin Yu calls Wang Yuqing by her first name."
}
```

## Setting up

Needs the .NET 10 SDK, PipeWire (`pw-record`, `pactl`) and, for recordings, `ffmpeg`.

Put these in `models/` in the data folder (`~/.local/share/translation-live`), from the
[sherpa-onnx releases](https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models):

- `sherpa-onnx-qwen3-asr-0.6B-int8-2026-03-25` (unpacked)
- `sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8` and `sherpa-onnx-nemo-parakeet-tdt-0.6b-ultra-int8` (unpacked), for
  European languages
- `silero_vad.onnx`

Settings are in `src/TranslationLive/appsettings.json`. Put this machine's own, including API keys, in
`appsettings.Local.json` beside it; git ignores that file.

## How it works

`LiveTranslation` runs four steps, each handing over to the next in order:

1. `Audio/PipeWire`: sound as 16 kHz mono, through `pw-record`. Reconnecting is turned off on purpose: otherwise
   PipeWire moves the recorder to the microphone when the app's stream ends.
2. `Speech/PhraseCutter`: cuts it into phrases at the pauses (Silero voice detection).
3. `Speech/`: the recognizer for the language, through sherpa-onnx. `QwenRecognizer` (Qwen3-ASR) for Asian languages
   and `Auto`; `ParakeetRecognizer` for European ones, with two models.
4. `Translation/`: the translator in use, given the last lines for context. Where the two Parakeet models heard
   different things, the local model gets both and works out what was said.

`ISubtitleView` is where lines appear; the terminal is the only one so far.

## Recognition

Character errors on 24 Chinese scenes with reference subtitles (26 minutes, 2026-12-16):

| | Errors |
|---|---|
| SenseVoice | 14.9% |
| FireRedASR2 (Chinese and English only) | 9.7% |
| Qwen3-ASR | 11.4% |
| … with the voice threshold at 0.3 (0.5 skips quiet speech) and 0.2 s of padding | 8.5% |
| … and the characters' names | 7.7% |
| The app as it is, phrases of 6 s at most | 7.5% |

Spanish was compared by reading on 4 minutes of a fast Argentine stream with music, without a reference. Qwen3-ASR
drifted into Chinese and lost the slang ("Estoy quemada, hola"); Parakeet got it ("Estoy quemada, boludo") in a
quarter of the time.

Given names to listen for, Qwen3-ASR recites the whole list when a sound has no clear words. `NameRecital` drops those.

## Limits

- Phrases are cut at 6 seconds in nonstop speech, sometimes in the middle of a sentence.
- People talking over each other, and singing, come out badly.
- Names in a profile help the recognizer only with Qwen3-ASR; with Parakeet they only reach the translator.
- Song lyrics are translated like speech.
- A phrase can hold two speakers; they aren't told apart.

## Tests

`dotnet test --solution TranslationLive.slnx`

## License

MIT, see [LICENSE](LICENSE).
