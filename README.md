# Blot

A Windows desktop pet that eats your typos. It watches the text box you're typing in, underlines mistakes, and fixes them in place when you say so. The proofreading is done by Claude, through your own Claude subscription.

![The four pets in every mood](docs/pets.png)

## Install

Copy **[Blot-Setup.cmd](Blot-Setup.cmd)** to any Windows 10 or 11 PC and double-click it. That one file carries the source, builds it with the C# compiler already in Windows, adds Blot to the Start menu and Windows search, and starts it when you sign in. Turn that off with **Start with Windows** in the pet's right-click menu. If Claude Code is missing it offers to install it, then has you sign in.

Run the same file again to update. `Blot-Setup.cmd /uninstall` removes it.

## Use

- **Type anywhere.** Underlines appear about a second or two after you pause: red for mistakes, blue for clarity, violet for tone.
- **Hover** an underlined word and press **Fix**, **Ignore** or **Add to dictionary**.
- **Ctrl+Alt+B** fixes everything in the box. In code editors Blot only reads chat boxes, such as Claude Code in VS Code. For anything else there, select some text first and it corrects the selection.
- **Click the pet** for the full list and to rewrite: Improve, Shorten, Friendlier, More formal, or your own instruction.
- **Right-click the pet** to choose another pet, pause, stop watching an app, or start with Windows.

The pet mirrors the tone of what you write. Pick it up and throw it if you like.

| Pet | |
| --- | --- |
| Blot | A drop of ink. Chews the wrong word. |
| Click | A cursor. Flies tip first and drags the word away. |
| Folio | A sheet of paper. Folds into a plane to travel, crumples up to sleep. |
| Comma | A cat. Its tail curls while it thinks and stands up when it finds something. |

![Cards and panels](docs/ui.png)

## Privacy

- When you click into a text box, its text goes to Claude under your own account, including text that was already there.
- Password fields, fields labelled like secrets, password managers and terminals are never read. The pet covers its eyes.
- Your text is never written to disk. `%APPDATA%\Blot` holds settings, your dictionary and an error log without any text in it.
- API keys and custom endpoints are removed from Claude's environment, and Blot refuses to run unless Claude Code is signed in with a claude.ai subscription.

Checks count towards your plan's usage limits. The panel shows how much of the 5-hour limit is used.

## Known limits

- Google Docs draws its own text, so Blot can't read it.
- Apps running as administrator can't be read unless Blot is too.

## Build

```powershell
.\build.ps1        # compiles Blot.exe and runs the self-checks
.\pack.ps1         # regenerates Blot-Setup.cmd; run it after changing the source
.\test\run.ps1     # drives real text boxes, Edge and Notepad; needs an unlocked, idle PC
```

`Blot.exe --claude out.txt` checks the connection to Claude and prints timings.
