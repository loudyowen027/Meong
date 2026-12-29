# Meong

Pixel cats that live on your Windows desktop and chat with the AI CLI you already use: Claude Code, ChatGPT (Codex) or opencode. One small native exe, no admin rights needed. Menus are in English or Indonesian.

[Bahasa Indonesia](README.id.md) (more detailed)

[![Download for Windows](https://img.shields.io/badge/%E2%AC%87_Download_for_Windows-2ea44f?style=for-the-badge)](https://github.com/loudyowen027/Meong/releases/latest/download/Meong-Setup.exe)

## Install

1. Download **[Meong-Setup.exe](https://github.com/loudyowen027/Meong/releases/latest/download/Meong-Setup.exe)** and open it.
2. Click **Install**. Your cat shows up on the desktop.

If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. It appears because the app is not code-signed. Your antivirus may also scan or question it.

Meong needs 64-bit Windows 10 or 11 and at least one AI CLI, installed and logged in: Claude Code, Codex or opencode.

- **Update**: close Meong, then run the new installer. Settings, chats and cat memories are kept
- **Uninstall**: Windows Settings > Apps. Your data stays unless you tick the box to delete it
- **Without installing**: download [Meong.exe](https://github.com/loudyowen027/Meong/releases/latest/download/Meong.exe), put it in any folder and open it

## Features

- **Chat**: click a cat to open or close the chat, Esc to close it. Work goes on in the background. Pin the chat to keep it above other apps
- **Chat size**: drag the edges, each cat keeps its own size, and one button brings back the default. Maximize (F11) fills the screen: all cats jump into a strip on the left that shows who is working and who is idle. The paw button puts everything back where it was
- **Chat as a window**: drag the maximized chat by its top, like any app. Let go at the left or right edge of the screen for half of it, in a corner for a quarter, at the top for all of it. The button at the top right switches between full screen and window, minimize goes to the taskbar. Its edges can be dragged, and so can the line between the cats and the chat (also in full screen, double-click for the default width). It goes behind the app you switch to, and it has a taskbar button
- **Easy to read**: your messages sit on a colored field, and the commands and files the AI used are folded into one line. Click it to see them
- **Images**: paste a screenshot, drop a file on the cat or the chat, or use `/image`
- **Up to 5 cats**, each with its own name, color, AI, folder and memory. A slider sets their size, from 1x to 12x. They play, groom and nap together
- **Care**: feed, pet and play with a ball or a feather wand
- **Settings inside the chat**: AI and permissions, cat, look, language. The version is shown on the Meong app row
- **Status and tokens** (Claude): account, model, limits and context, plus a token saver
- **History** of the last 200 chats, stored on your PC

## Permissions

Meong asks before the AI changes files or runs commands, unless you pick another mode. With Codex and opencode the default is read-only. "Allow everything" is never saved: a new chat asks again. "Allow" rules you saved in Claude Code itself still apply.

## Your data

Settings, chats and cat memories stay in `%LOCALAPPDATA%\Meong`. Messages and images you send go to the AI provider through its own CLI. What a cat remembers about you is sent along too. Meong has no account of its own and uses the login of the CLI.

## Build

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

It uses the C# compiler that comes with Windows and writes `Meong.exe` and `Meong-Setup.exe` to `app`. The version number is in `src\Version.cs`. Tests: build first, then `bash tests/jalan.sh` in Git Bash. They run one after another; some need a logged-in CLI and use a little quota.
