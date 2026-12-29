# Digisensus Recorder: free call recorder and AI meeting notes for Linux

**A free, open source call recorder and bot-free AI meeting note taker for Linux.** Record Zoom, Google Meet, Microsoft Teams, Slack, Discord and other calls with no bot joining the meeting, then get transcripts that show who said what and AI meeting notes with the decisions and next steps. In a meeting with several participants each speaker is told apart, and you can give them names.

Recordings stay on your computer. Made by [Digisensus.com](https://digisensus.com). Digisensus Recorder is also available [for Mac](https://github.com/Digisensus/digisensus-recorder) and [for Windows](https://github.com/Digisensus/digisensus-recorder-windows).

![Digisensus Recorder, a call recorder for Linux: a day of recorded calls with AI meeting notes for a Google Meet call](docs/screenshots/main-day.png)

<table>
  <tr>
    <td><img src="docs/screenshots/main-transcript.png" alt="Call transcript on Linux that shows who said what, split into you and them, with timestamps and named speakers"></td>
    <td><img src="docs/screenshots/transcript-search.png" alt="Search inside a call transcript: matches highlighted, with the speakers' names beside each line"></td>
  </tr>
  <tr>
    <td align="center">Transcripts that show who said what</td>
    <td align="center">Search inside a transcript</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/free-calls.png" alt="Get your calls transcribed, free: try 3 calls with no sign-up, 100 languages, up to 3 hours a day with an email sign-in, recordings never used to train AI models"></td>
    <td><img src="docs/screenshots/languages.png" alt="The 100 languages Digisensus transcribes, detected automatically"></td>
  </tr>
  <tr>
    <td align="center">Free transcripts, no sign-up for the first 3 calls</td>
    <td align="center">100 languages, detected automatically</td>
  </tr>
</table>

**[Download for Linux](https://recorder.digisensus.com/download?platform=linux)** (x64; [arm64](https://recorder.digisensus.com/download?platform=linux&arch=arm64)). It is an AppImage: make the file executable and run it, no installation and no administrator rights. The app adds itself to your applications menu and keeps itself up to date. It needs a desktop with PipeWire or PulseAudio, as on Ubuntu 24.04 or later, current Fedora and Debian 13. More on [digisensus.com](https://digisensus.com/call-recorder-mac/).

```sh
chmod +x Digisensus-Recorder-*.AppImage
./Digisensus-Recorder-*.AppImage
```

Calls are recorded with the other side on the left channel and your microphone on the right, as an Ogg Opus file that stays on your computer. The app records one program's sound, not everything your computer plays, and notices by itself when a call app or a browser takes the microphone.

You choose which apps are recorded. Known call apps and meetings in a browser start by themselves, a YouTube video or a Google voice search never does, and the app asks once about any other app that uses the microphone. “Never record” is one click in the banner, and every choice is in Settings › General. To tell a meeting from another website, the app reads the titles of the browser's windows on your computer; they are not sent anywhere.

## Transcripts and summaries

Recording is free with no account, and nothing is uploaded unless you ask for a transcript or set up Submit Calls. Try Digisensus on your first 3 calls with no sign-up and no email; after that it stays free, up to 3 hours of transcripts a day, once you sign in with your email (no password). Digisensus transcribes calls in [100 languages](docs/screenshots/languages.png) and detects the language by itself. When several people speak on the other side, a transcript made by Digisensus tells them apart as Speaker 1, Speaker 2 and so on, and you can give each of them a name. Or use your own server (any OpenAI-compatible speech-to-text and chat server, such as Ollama or LM Studio), or a cloud AI provider with your own API key. Or skip AI entirely.

**Submit calls to your own system.** Settings › Submit Calls sends a call's audio file to any HTTP endpoint that takes uploads, by itself when the call ends or when you press Submit. You enter the address, an optional bearer token and your own JSON; `{{call_timestamp}}` becomes the start of the call (ISO 8601, with the time zone) and `{{app_name}}` the app or meeting service. The request is a `multipart/form-data` POST with the audio in a field you name (Ogg Opus, not a link), and the JSON either as a form field for each key (`metadata[app]`) or whole in one field. Each call carries an `Idempotency-Key` header, so your endpoint can recognise a repeated upload. It is off until you turn it on, and calls have no Submit button until then.

Every 15 minutes while it runs, the app checks for messages from Digisensus, sending its version, the name and version of your Linux distribution and how it was installed (the AppImage, a package such as the one in the AUR, or a store). While you are not signed in, it also asks at launch whether the free calls are offered where you are, with the same details. Unless you turn off Settings › Advanced › Share usage statistics, the message check also carries an identifier derived from your computer (a one-way hash, not a serial number), whether the app just started, the computer's model and processor, your preferred language, the language the app is shown in and which AI service you chose (Digisensus, your own or none, and for your own the kind, such as Ollama or OpenAI, never its address or key). The free calls are counted per computer, so starting them sends that identifier and the computer's name even when usage statistics are off. Recordings, transcripts and notes are never part of any of this.

## Layout

| Project | What it is |
|---|---|
| `shared` | The projects every desktop version of the app uses, as a git submodule: `DigisensusRecorder.Core` (library database, account, transcription and summary clients, exports, translations), `DigisensusRecorder.Audio` (Ogg Opus, the stereo capture file, levelling, the player) and `DigisensusRecorder.Cli` (the `recorder` command and its MCP server for AI agents). |
| `src/DigisensusRecorder.Capture` | Recording one program's audio and the microphone, and noticing when a call starts, through the PulseAudio client library (`libpulse`), which PipeWire answers too. |
| `src/DigisensusRecorder.App` | The app: window, tray icon, recording and the library ([Avalonia](https://avaloniaui.net)). |
| `src/DigisensusRecorder.Probe` | A console program for trying capture and call detection on a Linux machine. |
| `tools/DigisensusRecorder.Shots` | Renders the app's windows to pictures without a screen, for looking at changes and for the screenshots above. |

## Building

You need the .NET 11 SDK and the submodule:

```sh
git clone --recurse-submodules https://github.com/Digisensus/digisensus-recorder-linux
cd digisensus-recorder-linux
dotnet build
dotnet test
```

The projects compile on Linux, macOS and Windows; the app and the capture library run on Linux.

## Running the app

```sh
dotnet run --project src/DigisensusRecorder.App
```

A copy run this way keeps its data where an installed one does: recordings in `Digisensus Recorder` inside your Music folder, the library, settings and log in `~/.local/share/digisensus-recorder`. Secrets go to the desktop keyring when one is open, otherwise to a file only you can read.

## Building the AppImage

```sh
RID=linux-x64 ./package.sh
RID=linux-arm64 ./package.sh
```

This writes `dist/Digisensus-Recorder-<version>-<build>-x86_64.AppImage` (or `-aarch64`), with the description and screenshots that software catalogues show in `usr/share/metainfo` (`packaging/com.digisensus.recorder.metainfo.xml`, which needs an entry for each release). It needs `mksquashfs` (squashfs-tools), or Docker to run it in, and downloads the AppImage runtime from the [AppImage project](https://github.com/AppImage/type2-runtime), checking it against the SHA-256 written in the script. The AppImage carries .NET and ICU; it uses the system's X11 libraries, fontconfig and `libpulse`.

Started from an AppImage, the app writes a launcher into `~/.local/share/applications`, its icon, and a `recorder` command into `~/.local/bin`, all pointing at the AppImage file wherever it is. It leaves launchers and commands it did not write alone.

## Packages

A package can carry the same files as the AppImage: the contents of `usr/lib/digisensus-recorder`, a launcher and the icon. It says who installed the app in a file named `install-source` next to the program, holding one lowercase word (`aur`, for instance). A copy with that file reports the word in the check described above and leaves updating to the package: Settings says that updates come from your software store or package manager.

`packaging/aur.sh <version> <build> <x64 AppImage> <arm64 AppImage>` writes the `PKGBUILD` and `.SRCINFO` of [digisensus-recorder-bin](https://aur.archlinux.org/packages/digisensus-recorder-bin) for the [Arch User Repository](https://aur.archlinux.org), which takes the AppImages from this repository's release and unpacks them into `/opt/digisensus-recorder`.

## Updates

A copy run from an AppImage that you can write to asks `recorder.digisensus.com` once a day for a newer build, downloads it, checks its length, SHA-256 and Ed25519 signature against the key built into the app and that the file is built for this processor, replaces the AppImage file and restarts when the app has been idle for a while. A copy run from a build folder never updates itself. `UPDATE_PUBLIC_KEY=<base64>` for `package.sh` builds with another key.

## Trying capture on Linux

```sh
dotnet run --project src/DigisensusRecorder.Probe -- streams
dotnet run --project src/DigisensusRecorder.Probe -- detect 30
dotnet run --project src/DigisensusRecorder.Probe -- record firefox 10 call.wav
dotnet run --project src/DigisensusRecorder.Probe -- selftest test.wav
```

`streams` lists the microphones and who is using one, `detect` prints calls as they start and end, `record` captures one program (or `system`, or `whole` for everything the default output plays) with the microphone, and `selftest` checks that the app can hear its own sound.

## Languages

The app is available in 25 languages. The translations come from the shared `Core` project (`shared/src/DigisensusRecorder.Core/Language/Strings`). Text that reads differently on Linux ("Show in Folder", "On this computer", the tray wording) is kept by hand in `src/DigisensusRecorder.App/Language/LinuxStrings`, one JSON file per language. A test fails when a string in the code is missing from a language.

Arabic and Hebrew lay the windows out right to left. Call titles, summaries, transcripts and notes follow the direction of their own text, and the player always runs left to right.

## License

Digisensus Recorder is licensed under the [GNU General Public License version 3](LICENSE), with additional terms under section 7 set out in [NOTICE](NOTICE). In short: you may use, study, change and share it, and works based on it stay open source under the same terms. They must keep the attribution "Based on Digisensus Recorder by Digisensus.com", with a link to https://digisensus.com, in their legal notices (in this app, Settings › License). They must also not present themselves as the official app or use the Digisensus name and logos as their own branding.

The Linux app is built on these open source projects, whose licenses are in [src/DigisensusRecorder.App/Licenses](src/DigisensusRecorder.App/Licenses) and ship inside the AppImage:

| Project | Used for | License |
| --- | --- | --- |
| [Concentus](https://github.com/lostromb/concentus) | Audio compression (Opus) | BSD 3-Clause |
| [SQLite](https://sqlite.org) | Recording library, transcripts and search | Public domain |
| [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) | Recording library, transcripts and search | MIT |
| [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) | Recording library, transcripts and search | Apache-2.0 |
| [.NET](https://github.com/dotnet/runtime) | Runs the app | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | Draws the app's windows | MIT |
| [SkiaSharp](https://github.com/mono/SkiaSharp) and HarfBuzzSharp | Drawing and text layout | MIT |
| [Tmds.DBus.Protocol](https://github.com/tmds/Tmds.DBus) | Tray icon, notifications and the keyring | MIT |
| [MicroCom](https://github.com/kekekeks/MicroCom) | Part of Avalonia | MIT |
| [ICU](https://github.com/microsoft/icu) | Sorting and formatting text in every language | Unicode-DFS-2016 |
| [Inter](https://github.com/rsms/inter) | The app's typeface | OFL-1.1 |
| [Lucide](https://github.com/lucide-icons/lucide) | Icons | ISC |
