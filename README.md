# Nova ♟️

**English** | [Français](README.fr.md)

**A tiny 3D chess pawn that lives on your Windows desktop, listens to you, and answers in French, online or offline.**

![Nova: idle, listening, thinking, speaking](docs/nova.png)

Nova floats on your screen and wakes up when you say her name. She runs simple commands instantly, asks [Claude](https://claude.com/claude-code) when you are online, and falls back to a small AI running on your own PC when you are not.

She was built for an ordinary laptop: 8 GB of RAM and a 3 GB graphics card. No Electron, no browser engine, no API key in the code.

> **Language:** Nova currently understands and speaks **French only**. The code comments are in French too.

## What she can do

- **Hands-free talking.** Say "Nova, …". She waits when you hesitate or leave a sentence unfinished, lets you add details while she is thinking, and ignores "euh" and stutters.
- **Instant commands, no AI involved.** Open apps, folders and websites, change the volume or brightness, set reminders and timers, take notes, find files.
- **Online: Claude.** Questions, web search, files and actions on your PC, through your own Claude Code login.
- **Offline: a local AI.** Qwen 3.5, in a 4B version (more accurate) or a 2B version (faster). Nova picks one from the question and the free memory. It can find, list and read your files, but never changes them.
- **Eyes on your screen, only when asked.** "Regarde mon écran", "clique sur Enregistrer".
- **Memory you can edit.** What she knows about you is stored in plain text files on your PC. "Oublie que…" erases it.
- **A morning hello.** One chess tip and one Bible verse a day (can be turned off).

## Requirements

- Windows 11, 64-bit (the only version tested)
- A French voice and a microphone
- For online answers: [Claude Code](https://claude.com/claude-code), installed and signed in
- For offline answers: about 5 GB of disk space, and ideally a graphics card that supports Vulkan

## Install

**The easy way:** [download the project](https://github.com/Meruhem/nova-desktop-assistant/archive/refs/heads/main.zip), unzip it, and double-click **`installer.cmd`**. If Windows shows a warning, that is because the file is not signed: click *More info*, then *Run anyway*.

**Or in one line:** open PowerShell and paste

```powershell
irm https://raw.githubusercontent.com/Meruhem/nova-desktop-assistant/main/installer.ps1 | iex
```

The installer (in French) asks which version you want, then does everything: it builds the program with the C# compiler that ships with Windows, downloads the voice and the AI, checks every file against its official fingerprint, puts an icon on your desktop and starts Nova. If the connection drops, run it again: it picks up where it stopped.

| Choice | What you get | Download |
|---|---|---|
| 1. Légère (light) | Voice. Answers need the internet and Claude Code | about 0.3 GB |
| 2. Normale (normal) | Voice and a fast offline AI | about 2.2 GB |
| 3. Complète (full) | Voice and two offline AIs, one more accurate | about 4.9 GB |

If a free Microsoft component (Visual C++) is missing, Windows asks for your permission to add it. Everything goes into the `Nova` folder of your user profile; to remove it, run `Desinstaller Nova.cmd` in that folder.

For online answers, also install [Claude Code](https://claude.com/claude-code) and sign in once.

<details>
<summary>What is downloaded, and from where</summary>

- [llama.cpp](https://github.com/ggml-org/llama.cpp/releases) b13791, Windows Vulkan
- [whisper.cpp](https://github.com/ggml-org/whisper.cpp/releases) and its [models](https://huggingface.co/ggerganov/whisper.cpp)
- [Qwen3.5 2B](https://huggingface.co/unsloth/Qwen3.5-2B-GGUF) and [Qwen3.5 4B](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF), Q4_K_M
- [Piper](https://github.com/rhasspy/piper/releases/tag/2023.11.14-2) and its [French voice](https://huggingface.co/rhasspy/piper-voices)

The exact addresses and fingerprints are at the top of `installer.ps1`. To build the program only, run `jarvis-pion\jarvis-pion\compiler.cmd`: it creates `Jarvis.exe`, the project's first name.

</details>

## Safety: please read

Nova can act on your PC. With Claude, she can write files and run PowerShell commands.

- In this version, **"Demander mon accord avant chaque action"** (ask before each action) is on by default. You can change it by right-clicking the pawn. If you turn it off, most actions run without asking.
- Shutting down, sleeping and deleting always ask for confirmation when you use Nova's own commands.
- She refuses to read known password and key files, and to type into password boxes or command windows. These rules reduce the risk; they do not remove it.
- The local AI servers only listen on `127.0.0.1`.
- Your voice is transcribed on your PC. When you are online, the text of your questions, the notes Nova keeps about you, any file she reads to answer, and your screen if you asked her to look, are sent to Claude.

## What to expect

Measured on an i5-9300H laptop with 8 GB of RAM and a GTX 1050 3 GB:

| | |
|---|---|
| Idle | about 50 MB of memory, under 1% CPU |
| First offline answer | 30 to 40 seconds (the 4B model has to load) |
| Next offline questions | about 7 seconds |
| Offline test, 10 questions | 4B: 10 correct, 2B: 7 correct |

Ten questions is a small test. Local models do make things up: check anything important.

## How it is made

C# and WinForms, with no NuGet package. The pawn is a real 3D shape, ray-marched once on the CPU at startup and then shown as plain images, so it costs nothing while idle (`src/Rendu.cs`). `Tests*.cs` and `outils/` hold the tests, which talk to the real program with a synthetic voice.

## Credits

The original idea comes from **J.A.R.V.I.S.**, the browser assistant by Aditya Dewaskar (MIT license). Nova is a different program, written separately in C#.

[Claude Code](https://claude.com/claude-code) (which also helped write Nova), [llama.cpp](https://github.com/ggml-org/llama.cpp), [whisper.cpp](https://github.com/ggml-org/whisper.cpp), [Qwen](https://huggingface.co/Qwen), [Piper](https://github.com/rhasspy/piper). French voice: SIWIS dataset, [CC BY 4.0](https://datashare.is.ed.ac.uk/handle/10283/2353); `extras/pion.json` is a modified copy of its settings file. Bible verses: Louis Segond, 1910 (public domain).

Nova is an independent personal project, not affiliated with Anthropic. License: [MIT](LICENSE).
