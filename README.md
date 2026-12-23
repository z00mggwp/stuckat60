> **Note:** This project is no longer actively developed. The code and releases stay available.

# stuckat60

You bought a 144 Hz monitor. Is it running at 60?

![60 of 165 pictures a second, and the reason](docs/stuck.png)

stuckat60 looks at every monitor on your Windows computer and tells you:

- how fast it runs, and how fast it could
- **why** it is slower: the setting, the cable, the input or the resolution
- what to do about it, in the order that is worth trying

If only the setting is wrong, one button fixes it. The old rate comes back after 15 seconds unless you say that you see the picture.

**[Download stuckat60.exe](https://github.com/z00mggwp/stuckat60/releases/latest)** (Windows 10 and 11, one small file, nothing to install)

Windows may warn you about an unknown publisher, because the file is not signed. You can [build it yourself](#build-it) with one command.

With [Scoop](https://scoop.sh):

```
scoop bucket add z00 https://github.com/z00mggwp/scoop-bucket
scoop install z00/stuckat60
```

## How it knows

Every monitor sends a description of itself through the cable, the EDID. It lists the resolutions and rates of the input in use. stuckat60 compares three things: that list, what Windows offers, and what is switched on.

| The monitor says | Windows offers | Runs at | So it is |
| --- | --- | --- | --- |
| 144 | 144 | 60 | the setting |
| 144 | 60 | 60 | the cable, an adapter, the port or the driver |
| 60, but gives 144 as its limit | 60 | 60 | the input. Often only the DisplayPort has the full rate |
| 60, and 120 with a smaller resolution | the same | 60 | the resolution |
| nothing | 60 | 60 | a switch, splitter or cable that loses the description |

![The monitor can do 165 Hz, Windows only offers 60](docs/cable.png)

It also works out how many Gbit/s the fastest mode needs and which HDMI or DisplayPort version carries that.

## How well it reads monitors

The reader is compared with `edid-decode`, the tool of the Linux kernel developers, for 94,330 real monitors of 12 makers from [linuxhw/EDID](https://github.com/linuxhw/EDID). In 99.94 % of them all modes, the name and the HDMI speed are the same. Most of the others have broken data. The comparison [runs for every change](.github/workflows/ci.yml).

## What it cannot see

- **The cable itself.** It says that something between the graphics card and the monitor is too slow. Which part it is, you find out by swapping them.
- **The version of the port on your graphics card.** Look it up for your card.
- **Games.** Many have their own refresh rate or frame limit.
- Compression (DSC) lets a connection carry more than the calculated speed. The number is for a picture without it.
- In a remote desktop session Windows does not show the real monitors.

It sends nothing anywhere. "Copy as text" makes a summary for a forum, without serial numbers.

## Build it

The compiler is part of Windows:

```
git clone https://github.com/z00mggwp/stuckat60
cd stuckat60
build.cmd
```

`build\stuckat60.exe --demo cable` shows an invented monitor (`stuck`, `cable`, `input` or `fine`).

## Help

Did it give the wrong reason? Please [open an issue](https://github.com/z00mggwp/stuckat60/issues) with the text of "Copy as text". See [CONTRIBUTING.md](CONTRIBUTING.md).

[MIT](LICENSE)
