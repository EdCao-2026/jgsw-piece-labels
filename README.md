# Jgsw Piece Labels

A small BepInEx plugin for the Steam jigsaw game **Jgsw** (appid `1627610`, by Oose).
It draws a `column-row` label on every loose piece, and lets you jump to any piece by number.

> 一个给 Steam 拼图游戏 **Jgsw** 用的 BepInEx 插件：给每块没拼上的零件标上 `列-行` 编号，并且可以按编号搜到它。

## Features

| Feature | 说明 |
|---|---|
| Piece labels | 每个散落的零件上方显示 `列-行`（都从 0 起，左上角是 `0-0`）。拼上去之后标签自动消失。 |
| Group label | 已经拼成一组时，整组只留一个标签，内容是**最后拼进来那块**的编号。 |
| Search | 按 `回车` 呼出输入框，输入 `12-34` 回车：镜头移动到那块、闪一个青色四角框；高亮时长可配。 |
| Notices | 查不到 / 格式不对 / 那块已经拼上了，都会在中上方弹一条提示，6 秒后淡出。 |
| Pile hotkey switch | 游戏本身会把数字键当成“把这块送进对应料堆”，容易误触。`F9` 可以整体关掉这条逻辑（默认关着）。 |
| Remember last query | 搜索框记住上次输入，下次打开直接预填，光标在末尾。 |

## Install

1. Install **BepInEx 5.4.23.3 x64** into the game folder (`Steam\steamapps\common\Jgsw`):
   unzip `BepInEx_win_x64_5.4.23.3.zip` so that `winhttp.dll` and the `BepInEx\` folder sit next to `Jgsw.exe`.
2. Copy `JgswPieceLabels.dll` into `Jgsw\BepInEx\plugins\`.
3. Start the game normally from Steam — no injector, no launcher. BepInEx loads the plugin through `winhttp.dll`.
4. Log: `Jgsw\BepInEx\LogOutput.log`. Config: `Jgsw\BepInEx\config\com.xiaoqi.jgsw.piecelabels.cfg`.

To remove everything: delete `winhttp.dll` (and `BepInEx\`).

## Keys

| Key | Action |
|---|---|
| `F8` | Show / hide labels |
| `Enter` | Open the search box; type `col-row` and press `Enter` again to run |
| `F9` | Toggle the game's pile shortcuts (default: disabled) |
| `Esc` | Close the search box |

## Config (`BepInEx\config\com.xiaoqi.jgsw.piecelabels.cfg`)

```ini
[Display]
OffsetY = 0.55          # label height above the piece, world units
FontSize = 11
Color = yellow          # yellow/white/cyan/red/#RRGGBB
OnlyLoose = false

[General]
Enabled = true
ToggleKey = F8
Debug = false           # scans stats into LogOutput.log every 3 s

[Search]
Enabled = true
Key = Return
MoveCamera = true
HighlightSeconds = 10
HighlightColor = cyan
AutoCloseAfterSearch = true
AutoCloseDelay = 0
RememberLast = true
LastQuery = 12-34

[Notice]
Seconds = 6
FadeSeconds = 0.8

[Hotkeys]
PileKeys = F9
PileKeysDisabled = true
```

Values are hot-reloaded ~0.5 s after saving, except the ones the plugin only reads while it saves them (`LastQuery`).

## How the numbering works

`col-row`, both 0-based, origin at the top-left. A 2352-piece puzzle is 56 × 42, a 2400-piece one 60 × 40, a 600-piece one 30 × 20.
The grid coordinates come from the `Piece` component itself (`gridPos`), so nothing is recognised from pixels.

## Build

Requirements: .NET Framework 4.x `csc.exe` (ships with Windows), the game installed, BepInEx extracted into the game folder.

```powershell
.\build.ps1                      # auto-detects the Steam install
.\build.ps1 -GameDir "D:\Steam\steamapps\common\Jgsw" -Out "dist\JgswPieceLabels.dll"
```

The script references `Jgsw_Data\Managed\Assembly-CSharp*.dll` + `UnityEngine*.dll` and `BepInEx\core\BepInEx.dll` + `0Harmony.dll`.
Do not reference `mscorlib.dll` or `System*.dll` from `Managed\` — they collide with the framework's own (CS1703).

## Notes / gotchas found while writing it

- `Piece` carries rendering children (`top`, `bottom`, `edgeTops`, …), so `transform.childCount == 0` is never true — don't use it to detect "is this piece loose".
- A connected group's **root** has `attached == null`; membership is better tested with `GetComponentsInChildren<Piece>().Length`.
- The game reads the keyboard in `PlayerHand.Update` and `CameraMover.Update`, so a GUI text field must consume the keys or the puzzle will react while you type.
- Save files (`Jgsw\Jgsw\Save\slot*.puzz`) are a `BinaryWriter` layout: per piece `netId / prefab / owner / 4 components`, where the `Piece` component holds the image path, the grid coordinate, edge shapes and sizes. That layout is documented in the project's `solve.py`, which is a separate save-file tool and not part of this plugin.

## Bonus: the `.puzz` save tools (`tools/`)

Before the plugin existed we went at the save file directly. These are standalone Python scripts, **not** loaded by the game:

| File | What it does |
|---|---|
| `tools/puzz.py` | read / write `Save\slot*.puzz` (`netId / prefab / owner / 4 components` per piece) |
| `tools/solve.py` | write a 100 %-solved save for a slot |
| `tools/solve_almost.py` | write a save with exactly **one** piece left — the game only unlocks the achievement on the frame the progress crosses 1.0, so this lets a human drag the last piece |
| `tools/install.py` | copy a save in and back it up first (`backup-YYYYMMDD\installed\`) |
| `docs/puzz-format.md` | the binary layout, in one page |

Caveat: writing a solved save **does not** award the 100 % achievement by itself, and don't run these against someone else's save folder. Back up `Jgsw\Jgsw\Save\` first.

## License

MIT — see `LICENSE`.

Not affiliated with Oose. Use at your own risk.
