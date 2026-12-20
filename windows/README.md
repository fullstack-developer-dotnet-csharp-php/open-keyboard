# Open Tamil Keyboard for Windows (10 & 11)

A lightweight, 100% offline Windows system-tray typing app that reuses the exact `open-keyboard/keymaps/*.xml` layouts — with features plain desktop XML cannot support:

- **CapsLock ON vs OFF with Left Shift:**
  - Normal key (`CapsLock OFF`, no Shift) → **Tamil**
  - **`CapsLock OFF` + `Left Shift` + key** → **English small (`a–z`)**
  - **`CapsLock ON` + `Left Shift` + key** → **English CAPS (`A–Z`)**
  - Optional tray toggle: **`CapsLock ON alone = English CAPS`**
- **Independent Left Shift vs Right Shift:**
  - **`Right Shift` + `q..i` / `m`** → **Sanskrit / Grantha (`ThirdKey` layer)** (`ஸ்ரீ, க்ஷ, ஹ, ஷ, ஸ, ஜ, ஶ, ௐ, ஃ`), including full vowel/pulli chaining (e.g. `RShift+Y` → `ஜ`, then `l` → `ஜ்`, `z` → `ஜா` in `SimpleDT`).
- **Built-in Layouts (embedded directly in `.exe`):**
  - `Alt+0` Off (System English)
  - `Alt+1` Tamil 26
  - `Alt+2` Tamil 26DT (`hg/jg/kg/lg/yg/ng` → `அஃ..ஒஃ`, `mg` → `ஃ`)
  - `Alt+3` Simple
  - `Alt+4` SimpleDT (`zl/xl/cl/vl/bl/nl` → `அஃ..ஒஃ`, `ml` → `ஃ`)
  - `Alt+5` Tamil 99
  - `Alt+6` English
- **Privacy:** 100% offline. Zero internet access, zero permissions, zero license checks, zero telemetry.
- **Extras:** Custom XML import (strict validation), Start with Windows toggle, single-instance tray icon (`த` when Tamil is active, `EN` when Off).

## Build & Test (.NET 10 SDK)

```powershell
cd windows
dotnet test tests\OpenTamilKeyboardWindows.Tests\OpenTamilKeyboardWindows.Tests.csproj -c Release
dotnet publish OpenTamilKeyboardWindows.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\publish
```

## Notes
- Works on **Windows 10** and **Windows 11** (`x64`) — no `.NET` install required with the single-file `.exe`.
- First launch of an unsigned `.exe` shows Windows SmartScreen (*More info → Run anyway*).
- Like any non-admin hook-based typing app, Windows prevents intercepting keys inside Administrator-elevated windows.
