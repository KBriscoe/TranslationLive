# TranslationLive

A .NET 9 console service that listens to a live audio source, transcribes speech, and translates
the result in real time — with the transcription and translation backends both swappable at
runtime.

## What it does

- Captures audio via WASAPI loopback/microphone capture (`NAudio`).
- Streams that audio to a speech-to-text backend behind an `IAudioStreamService` abstraction.
  Two implementations exist:
  - **`LocalASRAudioStreamService`** (active by default) — streams PCM audio over a TCP socket
    to a companion local ASR server built on NVIDIA NeMo models (**localAsrAudioStream**,
    published as its own repo), with energy-based voice activity detection, resampling, and
    confidence-based filtering of low-confidence words.
  - **`AzureSTTAudioStreamService`** — an alternate implementation that sends audio directly to
    Azure Cognitive Services Speech instead of the local model. Present in the code as a second
    provider but not wired up as the active service (see [Provider architecture](#provider-architecture)).
- Translates recognized text behind an `ITranslationService` abstraction, with `DeepL` and
  `Google Translate` implementations selectable and hot-swappable at runtime via console
  commands, through a factory + `DynamicTranslationSwitcher`.
- Runs as a `BackgroundService` with a simple console command loop — no HTTP surface.

## Provider architecture

The audio-capture and translation backends are each behind their own interface
(`IAudioStreamService`, `ITranslationService`) with multiple implementations selected via DI and
a factory. This is the main architectural point of interest in the project: swapping ASR or
translation vendors doesn't touch the pipeline logic, just the registered implementation.
Currently:

| Interface             | Active implementation        | Also implemented (not wired up) |
|------------------------|------------------------------|----------------------------------|
| `IAudioStreamService`  | `LocalASRAudioStreamService`  | `AzureSTTAudioStreamService`, `WasapiAudioStreamService` |
| `ITranslationService`  | `DeepL` / `Google` (both registered, switch at runtime) | — |

See `DependencyInjection/SingletonServiceExtensions.cs` and `HostedServiceExtensions.cs` to
change which audio provider is active.

## Console commands

Once running, the process reads commands from stdin:

| Command | Effect |
|---|---|
| `list devices` | List available audio capture devices |
| `use device <index>` | Select a capture device by index |
| `listen` | Start capture on the selected device |
| `stop` | Stop capture |
| `switch <DeepL\|Google>` | Hot-swap the active translation provider |

## Companion service

`LocalASRAudioStreamService` expects a running instance of **localAsrAudioStream** (a Docker/NeMo
socket server, published as its own repo) reachable at `127.0.0.1:50505`. Configure its location
under `PythonASR` in `appsettings.json` if you're launching it separately, or run it via Docker
per that project's README.

## Configuration

Secrets are **not** committed. `appsettings.json` holds only placeholder values; provide real
values via `appsettings.Development.json` / `appsettings.Production.json` (both gitignored) or,
preferably, [.NET user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```powershell
dotnet user-secrets init
dotnet user-secrets set "AzureSpeech:Key" "..."
dotnet user-secrets set "AzureSpeech:Region" "..."
dotnet user-secrets set "DeepL:ApiKey" "..."
dotnet user-secrets set "Google:ApiKey" "..."
```

Config keys:

- `AzureSpeech:Key` / `AzureSpeech:Region` — only needed if you switch to `AzureSTTAudioStreamService`.
- `DeepL:ApiKey` — [DeepL API](https://www.deepl.com/pro-api) free or pro key.
- `Google:ApiKey` — Google Cloud Translation API key (only needed if you switch to the `Google` provider).
- `PythonASR:WorkingDirectory` / `PythonASR:PythonExe` — location of the companion ASR project, if launching it as a subprocess rather than a separate Docker container.
- `AudioSource:LastUsed` — populated automatically at runtime with the last-selected capture device.

## Running it

1. Install the [.NET 9 SDK](https://dotnet.microsoft.com/download).
2. Start the companion ASR service (see above) if using the default local-ASR provider.
3. From this directory:
   ```powershell
   dotnet run
   ```
4. Use the console commands above to select a device, start listening, and switch translation providers.

## Platform notes

- Audio capture (`NAudio.CoreAudioApi.WasapiCapture`) is a Windows-only API. The Azure/DeepL/Google
  HTTP calls are cross-platform, but capture itself currently requires Windows.
- The project uses the `Microsoft.NET.Sdk.Web` SDK for historical reasons but exposes no HTTP
  endpoints — it's a console `BackgroundService` host, not a web API.

## Known limitations

- `Google` translation requires its own API key to be configured; without one, `switch Google`
  logs a warning rather than crashing.
- `ValidateTranscription()` and `DoesProviderSupportLanguage()` are extension points left as
  pass-throughs/unused — see inline comments in `AzureSTTAudioStreamService` and
  `DynamicTranslationSwitcher`.
- No automated tests yet.

## License

MIT — see [LICENSE](LICENSE).
