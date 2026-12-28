# MiniNes

[日本語](README.ja.md)

A small NES / Famicom emulator written in F#, and the finished code for the hands-on series **[Building an NES Emulator in F#](https://zecl.dev/en/projects/mini-nes/)**.

You start from an empty project, type the code in as you read, and end up with an emulator that draws, plays and makes sound, on the desktop and in the browser.

- **Read the series**: [English](https://zecl.dev/en/projects/mini-nes/) / [日本語](https://zecl.dev/projects/mini-nes/)
- **Try it in your browser**: [demo](https://zecl.dev/en/projects/mini-nes/play/)

[![build-and-test](https://github.com/zecl/mini-nes/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/zecl/mini-nes/actions/workflows/build-and-test.yml)

## What you need

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (only for the browser version; CI uses 24)
- [cc65](https://cc65.github.io/) (only if you want to build the demo ROMs yourself; built ones are included)

```bash
git clone https://github.com/zecl/mini-nes.git
cd mini-nes
```

## Check your work with tags

Every article in which you write code has a tag, from `ch1-1` to `ch8-2`. If you get stuck, jump to the finished state of that article.

```bash
git checkout ch6-3    # the code at the end of 6-3, "DMC and Real Grading"
git checkout main     # back to the latest
```

| Chapter | Tags | Articles |
| --- | --- | --- |
| 1 Hello, World! | `ch1-1` to `ch1-5` | CPU skeleton / minimal instructions / iNES and NROM / minimal PPU / wiring it up |
| 2 CPU | `ch2-1` to `ch2-8` | structure / addressing modes / load, store, transfer / arithmetic / shifts / branches / stack and interrupts / nestest |
| 3 PPU | `ch3-1` to `ch3-8` | skeleton and timing / NMI / loopy / background / palette and mirroring / OAM / sprite 0 hit / blargg |
| 4 Mapper | `ch4-1` to `ch4-4` | abstraction / UxROM / characterization tests / demo ROM |
| 5 Play | `ch5-1` to `ch5-4` | controller / input demo ROM / window / play |
| 6 Sound (APU) | `ch6-1` to `ch6-4` | frame counter and pulse / triangle and noise / DMC and apu_test / OpenAL |
| 7 Save states | `ch7-1` `ch7-2` | snapshots / frontend |
| 8 Browser (Fable) | `ch8-1` `ch8-2` | play in the browser / save in the browser |

## Print Hello, World! to a PNG

MiniNes itself is a library with no entry point, so a small script runs it.

```bash
dotnet build src/MiniNes
dotnet fsi run-minines.fsx
```

This writes `minines-hello.png` with "HELLO, WORLD!" on it.

## Play on the desktop

```bash
dotnet run -c Release --project src/MiniNes.Frontend -- <rom-file.nes>
```

No game at hand? Try `roms/input-demo.nes`, which shows the buttons you press.

| Key | Button |
| --- | --- |
| X | A |
| Z | B |
| Right Shift | Select |
| Enter | Start |
| Arrow keys | D-pad |
| F5 / F9 | Save / load state (on Windows, in `%LocalAppData%/minines/saves/`) |
| Esc | Quit |

## Play in the browser

```bash
dotnet tool restore                  # once, at the repository root (installs Fable)
cd src/MiniNes.Frontend.Fable
npm install
npm run dev                          # http://localhost:5173/
```

**Shift+S** saves and **Shift+L** loads (localStorage, one slot per ROM name). `npm run build` writes the static files to `dist/` (Japanese) and `dist-en/` (English).

## Run the tests

```bash
dotnet test
```

Third-party test ROMs (nestest, blargg) are not included. **Without them, the tests that need them show as passed without running**, so green does not mean everything was checked. [`roms/README.md`](roms/README.md) (Japanese) shows how to get them. CI fetches them every time.

## What it supports

- Mappers: **NROM (0) and UxROM (2) only**. Check the mapper number in the iNES header before you open a ROM.
- PPU: accurate enough to pass a chosen subset of blargg's tests. The articles explain what is left out and why.
- No commercial game ROMs are included. The ROMs in `roms/` are homemade.

Looking for a complete, fast and accurate core? See [FsNes.Core](https://github.com/zecl/FsNes.Core), which this tutorial started from.

## Layout

```
MiniNes.slnx                  solution
src/MiniNes/                  the emulator (library)
  Cpu/                        6502 CPU (instruction table, addressing, execution, interrupts)
  Ppu/                        PPU (registers, background, sprites, timing)
  Apu/                        APU (2 pulse, triangle, noise, DMC)
  Mapper/                     UxROM and the mapper dispatch
  Input/                      controller
  Cartridge.fs Bus.fs Machine.fs   cartridge / bus / wiring
  SaveState.fs SaveStateDto.fs     save states
src/MiniNes.Frontend/         desktop frontend (Silk.NET, OpenAL)
src/MiniNes.Frontend.Fable/   browser frontend (Fable, canvas, Web Audio)
tests/MiniNes.Tests/          xUnit + FsUnit
roms/                         homemade ROMs and their sources
run-minines.fsx               write Hello, World! to a PNG
run-input-demo.fsx            check the input demo ROM without a window
run-uxrom-demo.fsx            check the UxROM demo without a window
render-wav.fsx                write the APU output to a WAV
check-openal.fsx              check that OpenAL works
```

## License

[MIT](LICENSE)

MiniNes is an unofficial personal project and is not affiliated with Nintendo or any game rights holders. No commercial game ROMs are distributed.
