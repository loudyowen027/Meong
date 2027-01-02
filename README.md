# Meong

Pixel cats that live on your Windows desktop and chat with the AI CLI you already use: Claude Code, ChatGPT (Codex) or opencode. One small native exe, no admin rights needed. Menus are in English or Indonesian.

[Bahasa Indonesia](README.id.md) (more detailed)

[![Download for Windows](https://img.shields.io/badge/%E2%AC%87_Download_for_Windows-2ea44f?style=for-the-badge)](https://github.com/loudyowen027/Meong/releases/latest/download/Meong-Setup.exe)

<img src="images/desktop-en.png" width="800" alt="Meong cats on the desktop with a chat open">

## Install

1. Download **[Meong-Setup.exe](https://github.com/loudyowen027/Meong/releases/latest/download/Meong-Setup.exe)** and open it.
2. Click **Install**. Your cat shows up on the desktop.

If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. It appears because the app is not code-signed. Your antivirus may also scan or question it.

Meong needs 64-bit Windows 10 or 11 and an account for one AI: Claude (a paid plan or an API account), ChatGPT (Codex) or a provider that opencode supports. The first start asks which one you want, runs its official installer if it is not on your PC yet, and opens its login.

- **Update**: Settings > Meong app > **Check for updates**. Meong downloads the new version from this page and restarts. Settings, chats and cat memories are kept. On 1.4.0 or older: close Meong, then run the new installer
- **Uninstall**: Windows Settings > Apps. Your data stays unless you tick the box to delete it
- **Without installing**: download [Meong.exe](https://github.com/loudyowen027/Meong/releases/latest/download/Meong.exe), put it in any folder and open it

## How it looks

### Chat with a cat

Click a cat and type. Your message sits on a colored field. What the AI did is folded into one line (right above the answer); click that line to see every step, as shown here.

<img src="images/steps-en.png" width="480" alt="Chat with the steps of the AI unfolded">

### You decide what it may do

Before the AI changes a file or runs a command, the cat asks. You see exactly what it wants to do, then choose Allow or Deny.

<img src="images/ask-en.png" width="480" alt="Oren asks for permission to run npm install">

### Full screen, with all cats beside it

The strip on the left shows who is working, idle or asleep. Click another cat to go to its chat.

<img src="images/full-en.png" width="800" alt="Full-screen chat with three cats in a strip on the left">

### Care and look

Left: the card of a cat, where you feed it and play with it. Right: transparency, color and background image of the chat, with sliders for blur and for the field that keeps text readable on it.

<img src="images/card-en.png" width="400" alt="Cat card with fullness, happiness and affection">
<img src="images/look-en.png" width="400" alt="Chat look settings">

### They have a life of their own

Cats groom each other, chase the feather wand and nap together.

<img src="images/play.png" width="800" alt="Cats grooming, playing with the feather wand and napping">

## Features

- **Chat**: click a cat to open or close the chat, Esc to close it. Work goes on in the background. Pin the chat to keep it above other apps
- **Chat size**: drag the edges, each cat keeps its own size, and the ⋯ menu brings back the default. Maximize (F11) fills the screen: all cats jump into a strip on the left that shows who is working and who is idle. The paw button puts everything back where it was
- **Chat as a window**: drag the maximized chat by its top, like any app. Let go at the left or right edge of the screen for half of it, in a corner for a quarter, at the top for all of it. The button at the top right switches between full screen and window, minimize goes to the taskbar. Its edges can be dragged, and so can the line between the cats and the chat (also in full screen, double-click for the default width). It goes behind the app you switch to, and it has a taskbar button
- **Limits always in view**: the big chat, as a window or full screen, shows what is left of the 5-hour and weekly limit of Claude, when each resets, and when it runs out if you go on like this (an estimate from your average use since the last reset). Click it for the details
- **Easy to read**: your messages sit on a colored field, and the commands and files the AI used are folded into one line. Click it to see them. Tables, lists and code in the answers are drawn as such, and you choose the font size (8 to 24): Ctrl + and Ctrl -, Ctrl + mouse wheel, `/font`, or the ⋯ menu
- **Right-click** to copy and paste: a selection, one whole message, or the whole chat
- **Doodles behind the chat**: no image at hand? Pick a pattern under Settings > Chat look > Doodle or image: cats, paw prints, fish, space, garden or snacks. It adapts to your background color
- **Images**: paste a screenshot, drop a file on the cat or the chat, or use `/image`
- **Up to 5 cats**, each with its own name, color, AI, folder and memory. A slider sets their size, from 1x to 12x in steps of 0.1. They play, groom and nap together
- **Care**: feed, pet and play with a ball or a feather wand
- **Settings inside the chat**: AI and permissions, cat, look, language. The version is shown on the Meong app row
- **Auto model** (Claude): `/model` > Auto starts on Sonnet medium and moves up to Sonnet high or Opus medium by itself when a task is too heavy. Opus high only after you say yes in the chat
- **Status and tokens** (Claude): account, model, limits and context, plus a token saver
- **Sync to the Claude app** (Claude, off by default): `/sync` or Settings > Advanced. The chat also shows up at claude.ai/code and in the Code tab of the Claude app, and you can reply from there while Meong runs. Needs a Claude subscription login
- **History** of the last 200 chats, stored on your PC

## Permissions

Meong asks before the AI changes files or runs commands, unless you pick another mode. With Codex and opencode the default is read-only. "Allow everything" is never saved: a new chat asks again. "Allow" rules you saved in Claude Code itself still apply.

## Your data

Settings, chats and cat memories stay in `%LOCALAPPDATA%\Meong`. Messages and images you send go to the AI provider through its own CLI. What a cat remembers about you is sent along too. Meong has no account of its own and uses the login of the CLI. It contacts GitHub only when you click "Check for updates".

## Build

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

It uses the C# compiler that comes with Windows and writes `Meong.exe` and `Meong-Setup.exe` to `app`. The version number is in `src\Version.cs`. Tests: build first, then `bash tests/jalan.sh` in Git Bash. They run one after another; some need a logged-in CLI and use a little quota.
